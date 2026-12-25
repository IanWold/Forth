namespace Forth;

internal class Window(Stream archive, long start, long length, string cut) : Stream {
    private long position;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => length;

    public override long Position {
        get => position;
        set {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            position = value;
        }
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> output) {
        var left = length - position;

        if (left <= 0 || output.IsEmpty) {
            return 0;
        }

        int read;

        try {
            archive.Position = start + position;
            read = archive.Read(output[..(int)Math.Min(output.Length, left)]);
        }
        catch (ObjectDisposedException) {
            throw new IOException("Requires the archive to stay open while its files are read.");
        }

        if (read == 0) {
            throw new CutOff(cut);
        }

        position += read;

        return read;
    }

    public override long Seek(long offset, SeekOrigin origin) =>
        Position = origin switch {
            SeekOrigin.Current => position + offset,
            SeekOrigin.End => length + offset,
            _ => offset,
        };

    public override void Flush() { }

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();
}
