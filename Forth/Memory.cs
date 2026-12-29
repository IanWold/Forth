using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Forth;

internal class Memory(int reserved) {
    public const int Limit = 1 << 24;
    private const int SlotShift = 39;
    private const int Slots = 1 << 24;
    private const long Room = (1L << SlotShift) - 1 - Limit;

    private readonly (int Slots, long Room) bounds =
        Environment.GetEnvironmentVariable("IANS_FORTH_TEST_ADDRESSES")?.Split(',') is [var slots, var room] && int.TryParse(slots, out var most) && long.TryParse(room, out var last)
            ? (Math.Clamp(most, 2, Slots), Math.Clamp(last, 0, Room))
            : (Slots, Room);

    private long[] cells = new long[Math.Max(4096, reserved)];
    private Place[] places = new Place[64];
    private int used = 1;
    private readonly List<bool> handed = [false];
    private readonly Stack<int> released = new();
    private readonly Dictionary<long, object> handles = [];

    public int Floor { get; private set; } = reserved;
    public Leaks? Leaks { get; set; }
    public long[] Cells => cells;
    public int Here { get; private set; } = reserved;
    public long Moves { get; private set; }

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

        var places = this.places;
        var slot = Slot(address);

        if ((uint)slot >= (uint)places.Length || places[slot].Segment is not { } segment) {
            return false;
        }

        var offset = address - places[slot].Start;

        return offset >= 0 && offset <= segment.Length - length;
    }

    public Span<long> Span(long address, int length) =>
        (ulong)address < (ulong)cells.Length
            ? cells.AsSpan((int)address, length)
            : places[Slot(address)].Segment.AsSpan(checked((int)(address - places[Slot(address)].Start)), length);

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

        var segment = new long[size];
        int slot;

        if (released.Count > 0) {
            slot = released.Pop();
        }
        else if (used < bounds.Slots) {
            slot = used++;

            if (slot == places.Length) {
                Array.Resize(ref places, Math.Min(places.Length * 2, Slots));
            }

            places[slot].Start = places[slot].End = (long)slot << SlotShift;
            handed.Add(false);
        }
        else {
            return false;
        }

        ref var place = ref places[slot];
        place.Segment = segment;
        address = place.Start;
        place.End = address + size + 1;
        return true;
    }

    public long Allocate(long size) =>
        TryAllocate(size, out var address) ? address : throw new OutOfMemoryException();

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
        TryGetBlock(address, out _) && handed[Slot(address)];

    public bool IsBlock(long address) =>
        TryGetBlock(address, out _);

    public bool WasFreed(long address) {
        var slot = Slot(address);

        return slot > 0 && slot < used && address < places[slot].Start;
    }

    public bool IsInside(long address) {
        var slot = Slot(address);

        return slot > 0 && slot < used && places[slot].Segment is not null && address > places[slot].Start && address < places[slot].End;
    }

    public bool IsInsideHanded(long address) =>
        IsInside(address) && handed[Slot(address)];

    public bool IsHandle(long address) =>
        handles.ContainsKey(address);

    public long Attach(object handle) {
        var address = Allocate(0);
        handles[address] = handle;

        return address;
    }

    public long Hand(object handle) {
        var address = Attach(handle);
        Hand(address);

        return address;
    }

    public void Attach(long address, object handle) =>
        handles[address] = handle;

    public void Detach(long address) =>
        handles.Remove(address);

    public bool TryGetHandle<T>(long address, [NotNullWhen(true)] out T? handle) where T : class =>
        (handle = handles.GetValueOrDefault(address) as T) is not null;

    public IEnumerable<(long Address, T Handle)> Handles<T>() where T : class {
        foreach (var (address, handle) in handles) {
            if (handle is T found) {
                yield return (address, found);
            }
        }
    }

    public bool TryFree(long address) {
        if (!TryGetBlock(address, out _)) {
            return false;
        }

        var slot = Slot(address);
        ref var place = ref places[slot];
        place.Segment = null;
        place.Start = place.End;
        Moves++;

        if (place.End - ((long)slot << SlotShift) <= bounds.Room) {
            released.Push(slot);
        }

        if (handed[slot]) {
            handed[slot] = false;
            Leaks?.Freed(address);
        }

        handles.Remove(address);

        return true;
    }

    public bool TryFreeHanded(long address) =>
        IsHanded(address) && TryFree(address);

    public bool TryResizeHanded(long address, long size) =>
        IsHanded(address) && !handles.ContainsKey(address) && TryResize(address, size);

    public bool TryResize(long address, long size) {
        if (size is < 0 or > Limit || !TryGetBlock(address, out var segment)) {
            return false;
        }

        ref var place = ref places[Slot(address)];
        Array.Resize(ref segment, (int)size);
        
        place.Segment = segment;
        place.End = Math.Max(place.End, address + size + 1);
        Moves++;

        return true;
    }

    public bool TryGetSize(long address, out long size) {
        size = 0;

        if (!TryGetBlock(address, out var segment)) {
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

        if (TryGetSize(address, out var size) && size < length) {
            TryResize(address, Math.Max(length, Math.Min(size * 2, Limit)));
        }

        var index = address;
        foreach (var rune in text.EnumerateRunes()) {
            this[index++] = rune.Value;
        }

        return length;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private ref long Segment(long address) {
        ref var place = ref places[Slot(address)];
        return ref place.Segment![address - place.Start];
    }

    public long Block(long address) =>
        Spans(address, 0) && Slot(address) is not 0 and var slot ? places[slot].Start : 0;

    public long[]? SegmentOf(long address, out long offset) {
        offset = address;

        if ((ulong)address < (ulong)Here) {
            return null;
        }

        ref var place = ref places[Slot(address)];
        offset = address - place.Start;

        return place.Segment;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Holds(long address, long[] segment) {
        var slot = Slot(address);
        var places = this.places;

        return (uint)slot < (uint)places.Length && ReferenceEquals(places[slot].Segment, segment);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Slot(long address) =>
        (int)((ulong)address >> SlotShift);

    private bool TryGetBlock(long address, out long[] segment) {
        var slot = Slot(address);
        segment = slot > 0 && slot < used && places[slot].Start == address ? places[slot].Segment! : null!;
        return segment is not null;
    }

    private void Grow(long count) {
        if (Here + count > cells.Length) {
            Array.Resize(ref cells, (int)Math.Max(cells.Length * 2L, Here + count));
        }
    }

    private struct Place {
        public long[]? Segment;
        public long Start;
        public long End;
    }
}
