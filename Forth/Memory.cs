using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Forth;

internal class Memory(int reserved) {
    public const int Limit = 1 << 24;
    private const int SegmentShift = 26;
    private const long OffsetMask = (1L << SegmentShift) - 1;
    private const int SlotBits = 24;
    private const long SlotMask = (1L << SlotBits) - 1;
    private const int GenerationShift = SegmentShift + SlotBits;
    private const int GenerationMask = (1 << (63 - GenerationShift)) - 1;

    private long[] cells = new long[Math.Max(4096, reserved)];
    private readonly List<long[]?> segments = [null];
    private readonly List<int> generations = [0];
    private readonly List<bool> handed = [false];
    private readonly Stack<int> released = new();
    private readonly Dictionary<long, object> handles = [];

    public int Floor { get; private set; } = reserved;
    public Leaks? Leaks { get; set; }
    public long[] Cells => cells;
    public int Here { get; private set; } = reserved;

    public ref long this[long address] {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get {
            var cells = this.cells;
            if ((ulong)address < (ulong)cells.Length) {
                return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(cells), (nint)address);
            }

            return ref Segment(address);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(long address) =>
        (ulong)address < (ulong)Here || Spans(address, 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(long address, long length) =>
        (ulong)length <= (ulong)Here && (ulong)address <= (ulong)(Here - length) || Spans(address, length);

    private bool Spans(long address, long length) {
        if (length < 0) {
            return false;
        }

        if (address >= 0 && address <= Here - length) {
            return true;
        }

        return TryGetSegment(address, out var segment) && (address & OffsetMask) <= segment.Length - length;
    }

    public Span<long> Span(long address, int length) =>
        (ulong)address < (ulong)cells.Length
            ? cells.AsSpan((int)address, length)
            : segments[Slot(address)].AsSpan((int)(address & OffsetMask), length);

    public void Add(long value) {
        Grow(1);
        cells[Here++] = value;
    }

    public bool TryAllot(long count) {
        if (count < Floor - Here || count > Limit - Here) {
            return false;
        }

        if (count > 0) {
            Grow(count);
            cells.AsSpan(Here, (int)count).Clear();
        }

        Here += (int)count;
        return true;
    }

    public void Protect() =>
        Floor = Here;

    public void Restore(int here) {
        here = Math.Max(here, Floor);

        if (here < Here) {
            cells.AsSpan(here, Here - here).Clear();
        }

        Here = here;
    }

    public bool TryAllocate(long size, out long address) {
        address = 0;
        if (size is < 0 or > Limit) {
            return false;
        }

        int slot;

        if (released.Count > 0) {
            slot = released.Pop();
        }
        else if (segments.Count <= SlotMask) {
            slot = segments.Count;
            segments.Add(null);
            generations.Add(0);
            handed.Add(false);
        }
        else {
            return false;
        }

        segments[slot] = new long[size];
        address = (long)generations[slot] << GenerationShift | (long)slot << SegmentShift;
        return true;
    }

    public bool TryHand(long size, out long address) {
        if (!TryAllocate(size, out address)) {
            return false;
        }

        Hand(address);
        return true;
    }

    public void Hand(long address) {
        handed[Slot(address)] = true;
        Leaks?.Made(address);
    }

    public bool IsHanded(long address) =>
        (address & OffsetMask) == 0 && TryGetSegment(address, out _) && handed[Slot(address)];

    public long Attach(object handle) {
        if (!TryAllocate(0, out var address)) {
            return 0;
        }

        handles[address] = handle;

        return address;
    }

    public long Hand(object handle) {
        var address = Attach(handle);

        if (address != 0) {
            Hand(address);
        }

        return address;
    }

    public void Attach(long address, object handle) =>
        handles[address] = handle;

    public void Detach(long address) =>
        handles.Remove(address);

    public bool TryGetHandle<T>(long address, [NotNullWhen(true)] out T? handle) where T : class =>
        (handle = handles.GetValueOrDefault(address) as T) is not null;

    public bool TryFree(long address) {
        if ((address & OffsetMask) != 0 || !TryGetSegment(address, out _)) {
            return false;
        }

        var slot = Slot(address);
        segments[slot] = null;
        generations[slot] = (generations[slot] + 1) & GenerationMask;

        if (handed[slot]) {
            handed[slot] = false;
            Leaks?.Freed(address);
        }

        released.Push(slot);
        handles.Remove(address);

        return true;
    }

    public bool TryFreeHanded(long address) =>
        IsHanded(address) && TryFree(address);

    public bool TryResizeHanded(long address, long size) =>
        IsHanded(address) && !handles.ContainsKey(address) && TryResize(address, size);

    public bool TryResize(long address, long size) {
        if (size is < 0 or > Limit || (address & OffsetMask) != 0 || !TryGetSegment(address, out var segment)) {
            return false;
        }

        Array.Resize(ref segment, (int)size);
        
        segments[Slot(address)] = segment;

        return true;
    }

    public bool TryGetSize(long address, out long size) {
        size = 0;

        if ((address & OffsetMask) != 0 || !TryGetSegment(address, out var segment)) {
            return false;
        }

        size = segment.Length;
        
        return true;
    }

    public long Store(long address, ReadOnlySpan<char> text) {
        var length = 0;
        foreach (var rune in text.EnumerateRunes()) {
            length++;
        }

        if (TryGetSegment(address, out var segment) && segment.Length < length) {
            TryResize(address, Math.Max(length, Math.Min(segment.Length * 2L, Limit)));
        }

        var index = address;
        foreach (var rune in text.EnumerateRunes()) {
            this[index++] = rune.Value;
        }

        return length;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private ref long Segment(long address) =>
        ref segments[Slot(address)]![address & OffsetMask];

    public static long Block(long address) =>
        Slot(address) == 0 ? 0 : address & ~OffsetMask;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Slot(long address) =>
        (int)((address >> SegmentShift) & SlotMask);

    private bool TryGetSegment(long address, out long[] segment) {
        var slot = Slot(address);
        segment = slot > 0 && slot < segments.Count && generations[slot] == address >> GenerationShift ? segments[slot]! : null!;
        return segment is not null;
    }

    private void Grow(long count) {
        if (Here + count > cells.Length) {
            Array.Resize(ref cells, (int)Math.Max(cells.Length * 2L, Here + count));
        }
    }
}
