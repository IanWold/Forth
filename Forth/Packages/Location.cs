namespace Forth;

internal readonly record struct Location(string Path, bool Bundled, string? Package = null, FileSystem? FileSystem = null);
