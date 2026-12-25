namespace Forth;

internal abstract class EntryStream(long length, Action check) : Stream {
    private long position;
    private long given;
    private bool finished;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length => length;

    protected Action Check => check;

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
        if (output.IsEmpty) {
            return 0;
        }

        if (position >= length) {
            if (given == length && !finished) {
                Finish();
                finished = true;
            }

            return 0;
        }

        if (position < given) {
            Restart();
            given = 0;
            finished = false;
        }

        if (given < position) {
            var scratch = new byte[(int)Math.Min(position - given, 1 << 16)];

            while (given < position) {
                check();
                given += Next(scratch.AsSpan(0, (int)Math.Min(position - given, scratch.Length)));
            }
        }

        var read = Next(output[..(int)Math.Min(output.Length, length - position)]);

        position += read;
        given += read;

        if (given == length) {
            Finish();
            finished = true;
        }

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

    protected abstract int Next(Span<byte> output);

    protected abstract void Restart();

    protected virtual void Finish() { }
}
