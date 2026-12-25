namespace Forth;

internal class BitWriter(int capacity) {
    private byte[] bytes = new byte[Math.Max(capacity, 16)];
    private int count;
    private ulong bits;
    private int pending;

    public int Count => count;

    public void Write(uint value, int length) {
        bits |= (ulong)value << pending;
        pending += length;

        while (pending >= 8) {
            Put((byte)bits);

            bits >>= 8;
            pending -= 8;
        }
    }

    public void Align() {
        if (pending > 0) {
            Put((byte)bits);

            bits = 0;
            pending = 0;
        }
    }

    public void WriteBytes(ReadOnlySpan<byte> data) {
        if (count + data.Length > bytes.Length) {
            Array.Resize(ref bytes, Math.Max(bytes.Length * 2, count + data.Length));
        }

        data.CopyTo(bytes.AsSpan(count));
        
        count += data.Length;
    }

    public ReadOnlySpan<byte> Take() {
        var taken = bytes.AsSpan(0, count);

        count = 0;

        return taken;
    }

    private void Put(byte value) {
        if (count == bytes.Length) {
            Array.Resize(ref bytes, bytes.Length * 2);
        }

        bytes[count++] = value;
    }
}
