using System.Buffers;

namespace Forth;

public class StreamFid(Stream stream, bool binary, string? path = null) : Fid {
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
