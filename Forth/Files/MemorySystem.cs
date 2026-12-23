namespace Forth;

internal class MemorySystem(State state) : FileSystem {
    private readonly Dictionary<string, MemoryFile> files = [];
    private readonly HashSet<string> folders = [""];

    public override long Open(string path, bool binary) =>
        state.OpenFile(new StreamFid(new MemoryFileStream(Find(path), FileAccess.Read), binary));

    public override Stream Read(string path) =>
        new MemoryFileStream(Find(path), FileAccess.Read);

    public override IReadOnlyList<string> List(string folder) {
        var clean = Inside(folder);

        if (!folders.Contains(clean)) {
            throw files.ContainsKey(clean) ? new IOException($"Requires a folder, but {folder} is a file.") : new DirectoryNotFoundException();
        }

        return Children(files.Keys.Concat(folders), clean);
    }

    public override PathKind Status(string path) {
        var clean = Inside(path);

        return files.ContainsKey(clean) ? PathKind.File : folders.Contains(clean) ? PathKind.Folder : PathKind.None;
    }

    public override Stream Create(string path, FileMode mode, FileAccess access) {
        var clean = Inside(path);

        if (folders.Contains(clean)) {
            throw new UnauthorizedAccessException($"Requires a file, but {path} is a folder.");
        }

        if (!folders.Contains(Parent(clean))) {
            throw new DirectoryNotFoundException();
        }

        if (!files.TryGetValue(clean, out var file)) {
            if (mode == FileMode.Open) {
                throw new FileNotFoundException();
            }

            files[clean] = file = new MemoryFile();
        }

        if (mode == FileMode.Create) {
            file.Resize(0);
        }

        return new MemoryFileStream(file, access);
    }

    public override void Delete(string path) {
        if (!files.Remove(Inside(path))) {
            throw new FileNotFoundException();
        }
    }

    public override void Rename(string from, string to) {
        var source = Inside(from);
        var target = Inside(to);

        if (!files.TryGetValue(source, out var file)) {
            throw new FileNotFoundException();
        }

        if (files.ContainsKey(target) || folders.Contains(target)) {
            throw new IOException($"Requires a new name, but there's already {to}.");
        }

        if (!folders.Contains(Parent(target))) {
            throw new DirectoryNotFoundException();
        }

        files.Remove(source);
        files[target] = file;
    }

    public override void MakeFolder(string path) {
        var clean = Inside(path);
        List<string> made = [];

        for (var end = clean.IndexOf('/'); ; end = clean.IndexOf('/', end + 1)) {
            var folder = end < 0 ? clean : clean[..end];

            if (files.ContainsKey(folder)) {
                throw new IOException($"Requires a folder, but {folder} is a file.");
            }

            made.Add(folder);

            if (end < 0) {
                break;
            }
        }

        folders.UnionWith(made);
    }

    public override void DeleteFolder(string path, bool recursive) {
        var clean = Inside(path);

        if (clean.Length == 0) {
            throw new IOException("Requires a folder inside the file system, not its top.");
        }

        if (!folders.Contains(clean)) {
            throw new DirectoryNotFoundException();
        }

        var prefix = $"{clean}/";
        var inside = files.Keys.Concat(folders).Where(entry => entry.StartsWith(prefix, StringComparison.Ordinal)).ToList();

        if (inside.Count > 0 && !recursive) {
            throw new IOException($"Requires an empty folder, but {path} has files or folders in it.");
        }

        foreach (var entry in inside) {
            files.Remove(entry);
            folders.Remove(entry);
        }

        folders.Remove(clean);
    }

    private MemoryFile Find(string path) {
        var clean = Inside(path);

        return files.TryGetValue(clean, out var file)
            ? file
            : folders.Contains(clean)
                ? throw new UnauthorizedAccessException($"Requires a file, but {path} is a folder.")
                : throw new FileNotFoundException();
    }
}
