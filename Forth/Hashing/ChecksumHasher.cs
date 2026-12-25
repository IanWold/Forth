using System.Buffers.Binary;

namespace Forth;

internal class ChecksumHasher(Func<ReadOnlySpan<byte>, uint, uint> chain, uint start) : Hasher {
    private uint value = start;

    public override int Size => 4;

    public uint Value => value;

    public override void Append(ReadOnlySpan<byte> data) =>
        value = chain(data, value);

    public override void Finish(Span<byte> result) =>
        BinaryPrimitives.WriteUInt32BigEndian(result, value);

    public override void CopyFrom(Hasher other) =>
        value = ((ChecksumHasher)other).value;
}
