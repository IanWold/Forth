namespace Forth;

internal class MemoryFileStream(MemoryFile file, FileAccess access) : Stream {
    private long position;

    public override bool CanRead => (access & FileAccess.Read) != 0;
    public override bool CanSeek => true;
    public override bool CanWrite => (access & FileAccess.Write) != 0;
    public override long Length => file.Length;

    public override long Position {
        get => position;
        set => position = value >= 0 ? value : throw new IOException("Requires a position that isn't negative.");
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> output) {
        if (!CanRead) {
            throw new NotSupportedException();
        }

        var count = file.Read(position, output);
        position += count;

        return count;
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> input) {
        if (!CanWrite) {
            throw new NotSupportedException();
        }

        file.Write(position, input);
        position += input.Length;
    }

    public override long Seek(long offset, SeekOrigin origin) =>
        Position = origin switch {
            SeekOrigin.Current => position + offset,
            SeekOrigin.End => file.Length + offset,
            _ => offset,
        };

    public override void SetLength(long value) {
        if (!CanWrite) {
            throw new NotSupportedException();
        }

        file.Resize(value);
    }

    public override void Flush() { }
}
