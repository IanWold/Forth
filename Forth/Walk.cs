using System.Runtime.CompilerServices;

namespace Forth;

internal struct Walk {
    private readonly long vector;
    private readonly long[]? segment;
    private readonly long offset;
    private long moves;

    private Walk(long vector, long length, long[]? segment, long offset, long moves) {
        this.vector = vector;
        this.segment = segment;
        this.offset = offset;
        this.moves = moves;
        Length = length;
    }

    public long Length { get; }

    public static bool TryStart(Memory memory, long vector, out Walk walk) {
        walk = default;
        var length = memory.Contains(vector) ? memory[vector] : -1;

        if (length < 0 || !memory.Contains(vector + 1, length)) {
            return false;
        }

        var segment = memory.SegmentOf(vector, out var offset);
        walk = new Walk(vector, length, segment, offset, memory.Moves);

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly long Item(Memory memory, long index) =>
        (segment ?? memory.Cells)[offset + 1 + index];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Unchanged(Memory memory) {
        if (segment is null) {
            return memory.Cells[offset] == Length;
        }

        if (memory.Moves != moves) {
            if (!memory.Holds(vector, segment)) {
                return false;
            }

            moves = memory.Moves;
        }

        return segment[offset] == Length;
    }
}
