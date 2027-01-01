namespace Forth;

internal class FreedSystem : FileSystem {
    public static FreedSystem Instance { get; } = new();

    public override long Open(string path, bool binary) =>
        throw Freed();

    public override Stream Read(string path) =>
        throw Freed();

    public override IReadOnlyList<string> List(string folder) =>
        throw Freed();

    public override PathKind Status(string path) =>
        throw Freed();

    public override Stream Create(string path, FileMode mode, FileAccess access) =>
        throw Freed();

    public override void Delete(string path) =>
        throw Freed();

    public override void Rename(string from, string to) =>
        throw Freed();

    public override void Replace(string from, string to) =>
        throw Freed();

    public override (Stream Stream, string Temporary, string Target) Beside(string path, FileAccess access) =>
        throw Freed();

    public override void MakeFolder(string path) =>
        throw Freed();

    public override void DeleteFolder(string path, bool recursive) =>
        throw Freed();

    public override void Copy(string from, string to) =>
        throw Freed();

    public override long Modified(string path) =>
        throw Freed();

    public override long Mode(string path) =>
        throw Freed();

    public override void SetMode(string path, long mode) =>
        throw Freed();

    public override SortedSet<string> Glob(string pattern, Func<bool> stop) =>
        throw Freed();

    private static Refusal Freed() =>
        new(new Error(Errors.InvalidHandle, "Requires a file system that hasn't been given back with free."));
}
