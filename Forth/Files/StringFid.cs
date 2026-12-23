namespace Forth;

internal class StringFid(long[] text) : Fid {
    private long position;

    public override long Position {
        get => position;
        set => position = value;
    }

    public override long Length =>
        text.Length;

    public override bool CanRead => true;

    public override bool CanSeek => true;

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
