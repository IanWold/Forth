namespace Forth;

internal readonly record struct PathEntry(string Name, PathKind Kind, long Error = 0);
