namespace Forth;

internal abstract class Hasher {
    public abstract int Size { get; }

    public abstract void Append(ReadOnlySpan<byte> data);

    public abstract void Finish(Span<byte> result);

    public abstract void CopyFrom(Hasher other);

    public byte[] Hash(ReadOnlySpan<byte> data) {
        Append(data);

        return Finish();
    }

    public byte[] Finish() {
        var result = new byte[Size];

        Finish(result);

        return result;
    }
}
