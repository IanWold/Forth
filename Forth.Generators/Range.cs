namespace System;

internal readonly struct Range(Index start, Index end) {
    public Index Start => start;
    public Index End => end;

    public static Range StartAt(Index start) =>
        new(start, new Index(0, fromEnd: true));

    public static Range EndAt(Index end) =>
        new(new Index(0), end);
}
