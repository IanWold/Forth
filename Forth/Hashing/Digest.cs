using System.Buffers.Binary;

namespace Forth;

internal abstract class Digest(int blockSize, int size) {
    private readonly byte[] block = new byte[blockSize];
    private int filled;
    private long length;

    public int BlockSize => block.Length;
    public int Size { get; } = size;

    protected virtual bool LittleEndian => false;

    public byte[] Hash(ReadOnlySpan<byte> data) {
        Append(data);

        return Finish();
    }

    public void Append(ReadOnlySpan<byte> data) {
        length += data.Length;

        if (filled > 0) {
            var count = Math.Min(block.Length - filled, data.Length);

            data[..count].CopyTo(block.AsSpan(filled));

            filled += count;
            data = data[count..];

            if (filled < block.Length) {
                return;
            }

            Compress(block);
            filled = 0;
        }

        while (data.Length >= block.Length) {
            Compress(data[..block.Length]);
            data = data[block.Length..];
        }

        data.CopyTo(block);
        filled = data.Length;
    }

    public byte[] Finish() {
        var digest = new byte[Size];

        Finish(digest);

        return digest;
    }

    public void Finish(Span<byte> digest) {
        var bits = (ulong)length * 8;
        block[filled++] = 0x80;

        if (filled > block.Length - block.Length / 8) {
            block.AsSpan(filled).Clear();
            Compress(block);

            filled = 0;
        }

        block.AsSpan(filled).Clear();

        if (LittleEndian) {
            BinaryPrimitives.WriteUInt64LittleEndian(block.AsSpan(block.Length - 8), bits);
        }
        else {
            BinaryPrimitives.WriteUInt64BigEndian(block.AsSpan(block.Length - 8), bits);
        }

        Compress(block);
        Write(digest);
    }

    public void CopyFrom(Digest other) {
        other.block.CopyTo(block);
        filled = other.filled;
        length = other.length;

        CopyState(other);
    }

    protected abstract void Compress(ReadOnlySpan<byte> data);

    protected abstract void Write(Span<byte> digest);

    protected abstract void CopyState(Digest other);
}
