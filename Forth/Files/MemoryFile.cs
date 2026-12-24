namespace Forth;

internal class MemoryFile(Func<long> clock) {
    private byte[] data = [];

    public long Length { get; private set; }

    public long Modified { get; set; } = clock();

    public long Mode { get; set; } = 0x1A4;

    public Span<byte> Bytes => data.AsSpan(0, (int)Length);

    public int Read(long position, Span<byte> output) {
        if (position >= Length) {
            return 0;
        }

        var count = (int)Math.Min(output.Length, Length - position);
        data.AsSpan((int)position, count).CopyTo(output);

        return count;
    }

    public void Write(long position, ReadOnlySpan<byte> input) {
        var end = position + input.Length;

        if (end > Length) {
            Resize(end);
        }

        input.CopyTo(data.AsSpan((int)position));

        if (!input.IsEmpty) {
            Modified = clock();
        }
    }

    public void Resize(long length) {
        if (length > Array.MaxLength) {
            throw new IOException($"Requires a file of at most {Array.MaxLength} bytes in memory.");
        }

        if (length > data.Length) {
            Array.Resize(ref data, (int)Math.Min(Math.Max(length, data.Length * 2L), Array.MaxLength));
        }
        else if (length < Length) {
            data.AsSpan((int)length, (int)(Length - length)).Clear();
        }

        Length = length;
        Modified = clock();
    }
}
