namespace Forth;

internal class FidStream(Fid file, Action closing) : ReadOnlyStream(closing) {
    public override bool CanSeek => file.CanSeek;

    public override long Length => file.Length;

    public override long Position {
        get => file.Position;
        set => file.Position = value;
    }

    public override int Read(Span<byte> output) {
        try {
            return file.ReadBytes(output);
        }
        catch (ObjectDisposedException) {
            throw new IOException("Requires the file it reads to stay open.");
        }
    }

    public override long Seek(long offset, SeekOrigin origin) =>
        Position = origin switch {
            SeekOrigin.Current => Position + offset,
            SeekOrigin.End => Length + offset,
            _ => offset,
        };
}
