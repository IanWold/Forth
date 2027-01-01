using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;

namespace Forth;

internal class StreamFid(Stream stream, string? path = null) : Fid {
    private byte[] buffer = new byte[4096];
    private int start;
    private int end;
    private int mark = -1;
    private bool returned;
    private bool marked;

    public string? Path => path;

    public FileStream? Disk => stream as FileStream;

    public SocketStream? Connection => stream as SocketStream;

    public override bool CanWait => Connection is not null;

    public override long Position {
        get => stream.Position - (end - start);
        set {
            stream.Position = value;
            start = end = 0;
            mark = mark < 0 ? -1 : 0;
            returned = false;
        }
    }

    public override long Length =>
        stream.Length;

    public override bool CanRead =>
        stream.CanRead;

    public override bool CanWrite =>
        stream.CanWrite;

    public override bool CanSeek =>
        stream.CanSeek;

    public override bool Fills =>
        stream.CanSeek;

    public override bool Ready =>
        start < end && !(returned && end - start == 1 && buffer[start] == '\n');

    public override bool Returned {
        get => returned;
        set => returned = value;
    }

    public override ReadOnlySpan<byte> Held =>
        buffer.AsSpan(start, end - start);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Ascii(out long code) {
        if (start < end && buffer[start] < 0x80 && !returned) {
            code = buffer[start++];
            return true;
        }

        code = 0;
        return false;
    }

    public bool Character(out long code) {
        if (!returned && Rune.DecodeFromUtf8(buffer.AsSpan(start, end - start), out var rune, out var size) == OperationStatus.Done) {
            code = rune.Value;
            start += size;
            return true;
        }

        code = 0;
        return false;
    }

    public override long Read() {
        if (start < end && !returned) {
            return buffer[start++];
        }

        Resume();

        return start < end || Fill(1) ? buffer[start++] : -1;
    }

    public override long Peek() {
        if (start < end && !returned) {
            return buffer[start];
        }

        Resume();

        return start < end || Fill(1) ? buffer[start] : -1;
    }

    public override int Read(Span<long> output) {
        Resume();

        if (output.IsEmpty || (start == end && !Fill(1))) {
            return 0;
        }

        var count = Math.Min(output.Length, end - start);

        for (var i = 0; i < count; i++) {
            output[i] = buffer[start + i];
        }

        start += count;

        return count;
    }

    public override int ReadBytes(Span<byte> output) {
        Resume();

        if (start == end) {
            if (mark < 0 && output.Length >= buffer.Length) {
                return stream.Read(output);
            }

            if (!Fill(1)) {
                return 0;
            }
        }

        var count = Math.Min(output.Length, end - start);

        buffer.AsSpan(start, count).CopyTo(output);
        start += count;

        return count;
    }

    public override ReadOnlySpan<byte> Ahead(int count) {
        Resume();
        Fill(count);

        return Held;
    }

    public override void Skip(int count) =>
        start += count;

    public override void Write(ReadOnlySpan<long> text) {
        for (var i = 0; i < text.Length; i++) {
            if ((ulong)text[i] > 255) {
                throw new Interruption(new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {text[i]} at index {i}, so use >utf8 first, or open-text, for text."));
            }
        }

        var bytes = ArrayPool<byte>.Shared.Rent(text.Length);

        try {
            for (var i = 0; i < text.Length; i++) {
                bytes[i] = (byte)text[i];
            }

            Settle().Write(bytes, 0, text.Length);
        }
        finally {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }

    public override void WriteBytes(ReadOnlySpan<byte> bytes) =>
        Settle().Write(bytes);

    public override void Resize(long length) {
        Settle();
        stream.SetLength(length);
    }

    public override void Mark() {
        if (mark < 0) {
            mark = start;
            marked = returned;
        }
    }

    public override void Rewind() {
        if (mark >= 0) {
            start = mark;
            returned = marked;
        }
    }

    public override void Unmark() =>
        mark = -1;

    public override void Flush() =>
        stream.Flush();

    public override void Close() =>
        stream.Dispose();

    public Stream Settle() {
        if (start < end && stream.CanSeek) {
            stream.Position -= end - start;
            start = end = 0;
        }

        return stream;
    }

    private void Resume() {
        if (returned) {
            returned = false;

            if ((start < end || Fill(1)) && buffer[start] == '\n') {
                start++;
            }
        }
    }

    private bool Fill(int count) {
        if (end - start >= count) {
            return true;
        }

        var keep = mark >= 0 ? mark : start;

        if (keep > 0) {
            buffer.AsSpan(keep, end - keep).CopyTo(buffer);
            
            end -= keep;
            start -= keep;
            mark = mark >= 0 ? 0 : -1;
        }

        if (start + count > buffer.Length || end == buffer.Length) {
            Array.Resize(ref buffer, Math.Max(buffer.Length * 2, start + count));
        }

        while (end - start < count) {
            var read = stream.Read(buffer, end, buffer.Length - end);

            if (read == 0) {
                return false;
            }

            end += read;
        }

        return true;
    }
}
