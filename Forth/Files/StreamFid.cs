using System.Buffers;
using System.Text;

namespace Forth;

internal class StreamFid(Stream stream, bool binary, string? path = null) : Fid {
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

    public override bool CanRead =>
        stream.CanRead;

    public override bool CanWrite =>
        stream.CanWrite;

    public override bool CanSeek =>
        stream.CanSeek;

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
        if (binary) {
            for (var i = 0; i < text.Length; i++) {
                if ((ulong)text[i] > 255) {
                    throw new Interruption(new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255 in a file opened with BIN, not {text[i]} at index {i}, so use >UTF8 first for text."));
                }
            }
        }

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

        var needed = first switch {
            < 0xC2 => 1,
            < 0xE0 => 2,
            < 0xF0 => 3,
            < 0xF5 => 4,
            _ => 1,
        };

        for (var count = Math.Min(needed, end - start); ; count++) {
            var status = Rune.DecodeFromUtf8(buffer.AsSpan(start, count), out var rune, out size);

            if (status == OperationStatus.Done) {
                return rune.Value;
            }

            if (status == OperationStatus.InvalidData || count == needed || !Fill(count + 1)) {
                return 0xFFFD;
            }
        }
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
