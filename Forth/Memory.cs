using System.Runtime.CompilerServices;

namespace Forth;

public class Memory(int reserved) {
    public const int Limit = 1 << 24;

    private long[] cells = new long[Math.Max(4096, reserved)];

    public int Reserved { get; } = reserved;
    public int Here { get; private set; } = reserved;

    public ref long this[long address] {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => ref cells[address];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(long address) =>
        (ulong)address < (ulong)Here;

    public bool Contains(long address, long length) =>
        length >= 0 && address >= 0 && address <= Here - length;

    public Span<long> Span(long address, int length) =>
        cells.AsSpan((int)address, length);

    public void Add(long value) {
        Grow(1);
        cells[Here++] = value;
    }

    public bool TryAllot(long count) {
        if (count < Reserved - Here || count > Limit - Here) {
            return false;
        }

        if (count > 0) {
            Grow(count);
            cells.AsSpan(Here, (int)count).Clear();
        }

        Here += (int)count;
        return true;
    }

    private void Grow(long count) {
        if (Here + count > cells.Length) {
            Array.Resize(ref cells, (int)Math.Max(cells.Length * 2L, Here + count));
        }
    }
}
