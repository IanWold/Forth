using System.Buffers;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace Forth;

public abstract class Channel {
    public virtual long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public virtual long Length =>
        throw new NotSupportedException();

    public virtual bool CanWrite => false;

    public virtual long Read() =>
        throw new NotSupportedException();

    public virtual long Peek() =>
        throw new NotSupportedException();

    public virtual int ReadBytes(Span<byte> output) =>
        throw new NotSupportedException();

    public virtual void Write(ReadOnlySpan<long> text) =>
        throw new NotSupportedException();

    public virtual void Resize(long length) =>
        throw new NotSupportedException();

    public virtual void Flush() { }

    public virtual void Close() { }

    protected static Rune ToRune(long code) =>
        code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code)
        ? new Rune((int)code)
        : Rune.ReplacementChar;
}

public class StreamChannel(Stream stream, bool binary, string? path = null) : Channel {
    private readonly byte[] buffer = new byte[4096];
    private int start;
    private int end;

    public string? Path => path;

    public bool Binary => binary;

    public bool Buffered => start < end;

    public override long Position {
        get => stream.Position - (end - start);
        set {
            stream.Position = value;
            start = end = 0;
        }
    }

    public override long Length =>
        stream.Length;

    public override bool CanWrite =>
        stream.CanWrite;

    public override long Read() {
        if (start < end && (binary || buffer[start] < 0x80)) {
            return buffer[start++];
        }

        var code = Decode(out var size);
        start += size;

        return code;
    }

    public override long Peek() =>
        start < end && (binary || buffer[start] < 0x80) ? buffer[start] : Decode(out _);

    public override void Write(ReadOnlySpan<long> text) {
        Settle();

        var bytes = ArrayPool<byte>.Shared.Rent(binary ? text.Length : text.Length * 4);
        var count = 0;

        if (binary) {
            foreach (var code in text) {
                bytes[count++] = (byte)code;
            }
        }
        else {
            foreach (var code in text) {
                if (code is >= 0 and < 0x80) {
                    bytes[count++] = (byte)code;
                }
                else {
                    count += ToRune(code).EncodeToUtf8(bytes.AsSpan(count));
                }
            }
        }

        try {
            stream.Write(bytes, 0, count);
        }
        finally {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }

    public override void Resize(long length) {
        Settle();
        stream.SetLength(length);
    }

    public override void Flush() =>
        stream.Flush();

    public override void Close() =>
        stream.Dispose();

    public override int ReadBytes(Span<byte> output) {
        if (start == end) {
            return stream.Read(output);
        }

        var count = Math.Min(output.Length, end - start);

        buffer.AsSpan(start, count).CopyTo(output);
        start += count;

        return count;
    }

    public void WriteBytes(ReadOnlySpan<byte> bytes) =>
        Settle().Write(bytes);

    public Stream Settle() {
        if (start < end && stream.CanSeek) {
            stream.Position -= end - start;
            start = end = 0;
        }

        return stream;
    }

    private long Decode(out int size) {
        size = 0;
        if (!Fill(1)) {
            return -1;
        }

        int first = buffer[start];
        size = 1;

        if (binary || first < 0x80) {
            return first;
        }

        var extra = first >= 0xF0 ? 3 : first >= 0xE0 ? 2 : first >= 0xC0 ? 1 : 0;
        if (extra == 0 || !Fill(1 + extra)) {
            return first;
        }

        var value = first & (0x3F >> extra);

        for (var i = 1; i <= extra; i++) {
            var next = buffer[start + i];
            if ((next & 0xC0) != 0x80) {
                return first;
            }

            value = (value << 6) | (next & 0x3F);
        }

        size = 1 + extra;

        return value;
    }

    private bool Fill(int count) {
        if (end - start >= count) {
            return true;
        }

        if (start > 0) {
            buffer.AsSpan(start, end - start).CopyTo(buffer);
            end -= start;
            start = 0;
        }

        while (end < count) {
            var read = stream.Read(buffer, end, buffer.Length - end);
            if (read == 0) {
                return false;
            }

            end += read;
        }

        return true;
    }
}

public class SocketStream(Socket socket, Scheduler scheduler) : NetworkStream(socket, ownsSocket: true) {
    public override int Read(byte[] buffer, int offset, int count) {
        using var cancel = new CancellationTokenSource();
        var read = ReadAsync(buffer, offset, count, cancel.Token);

        Await(read, cancel);

        return read.GetAwaiter().GetResult();
    }

    public override void Write(byte[] buffer, int offset, int count) {
        using var cancel = new CancellationTokenSource();
        var write = WriteAsync(buffer, offset, count, cancel.Token);

        Await(write, cancel);
        write.GetAwaiter().GetResult();
    }

    private void Await(Task task, CancellationTokenSource cancel) {
        if (scheduler.Await(task) is not Ok) {
            cancel.Cancel();
            throw new Interruption();
        }
    }
}

public class ServerChannel(Socket socket) : Channel {
    public Socket Socket => socket;

    public override void Close() =>
        socket.Dispose();
}

public class Interruption() : IOException("Interrupted.");

public class StringChannel(long[] text) : Channel {
    private long position;

    public override long Position {
        get => position;
        set => position = value;
    }

    public override long Length =>
        text.Length;

    public override long Read() =>
        position < text.Length ? text[position++] : -1;

    public override long Peek() =>
        position < text.Length ? text[position] : -1;

    public override int ReadBytes(Span<byte> output) {
        var count = (int)Math.Clamp(text.Length - position, 0, output.Length);

        for (var i = 0; i < count; i++) {
            var code = text[position + i];

            if (code is < 0 or > 255) {
                throw new Corrupt($"Requires bytes from 0 to 255, not {code}.");
            }

            output[i] = (byte)code;
        }

        position += count;

        return count;
    }
}

public class AppendChannel(Func<ReadOnlySpan<long>, Result> append) : Channel {
    public override bool CanWrite => true;

    public override void Write(ReadOnlySpan<long> text) {
        if (append(text) is Error error) {
            throw new IOException(error.Message);
        }
    }
}

public class ChannelStream(Channel channel) : ReadOnlyStream(channel.Close) {
    public override int Read(Span<byte> output) =>
        channel.ReadBytes(output);
}

public class PipeChannel : StreamChannel {
    private readonly Process process;
    private readonly Output output;
    private readonly Thread? collector;
    private string printed = "";

    public PipeChannel(Process process, bool writing, bool binary, Output output)
        : base(writing ? process.StandardInput.BaseStream : process.StandardOutput.BaseStream, binary) {
        this.process = process;
        this.output = output;

        if (writing && process.StartInfo.RedirectStandardOutput) {
            collector = new Thread(() => printed = process.StandardOutput.ReadToEnd()) { IsBackground = true };
            collector.Start();
        }
    }

    public int Status { get; private set; }

    public override void Close() {
        try {
            base.Close();
        }
        finally {
            process.WaitForExit();
            collector?.Join();
            Status = process.ExitCode;
            output.Write(printed);
            process.Dispose();
        }
    }
}

public class InputChannel(Input input) : Channel {
    public override long Read() =>
        input.ReadCode();

    public override long Peek() =>
        input.PeekCode();
}

public class OutputChannel(Output output, TextWriter? target = null) : Channel {
    public override bool CanWrite => true;

    public override void Write(ReadOnlySpan<long> text) {
        Span<char> chars = stackalloc char[256];
        var count = 0;

        if (target is not null) {
            output.Flush();
        }

        foreach (var code in text) {
            if (count > chars.Length - 2) {
                Send(chars[..count]);
                count = 0;
            }

            count += ToRune(code).EncodeToUtf16(chars[count..]);
        }

        Send(chars[..count]);
    }

    public override void Flush() {
        output.Flush();
        target?.Flush();
    }

    private void Send(ReadOnlySpan<char> text) {
        if (target is null) {
            output.WriteStandard(text);
        }
        else {
            target.Write(text);
        }
    }
}
