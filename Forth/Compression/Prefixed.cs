namespace Forth;

internal class Prefixed(byte[] head, Stream rest) : ReadOnlyStream(rest.Dispose) {
    private int used;

    public override int Read(Span<byte> output) {
        if (used == head.Length || output.IsEmpty) {
            return rest.Read(output);
        }

        var count = Math.Min(head.Length - used, output.Length);

        head.AsSpan(used, count).CopyTo(output);
        used += count;

        return count;
    }
}
