namespace Forth;

public readonly record struct Location(string Path, bool Bundled, string? Package = null, FileSystem? FileSystem = null);
