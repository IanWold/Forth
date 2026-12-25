namespace Forth;

internal class MemorySystem(State state) : FileSystem {
    private readonly Dictionary<string, MemoryFile> files = [];
    private readonly Dictionary<string, MemoryFolder> folders = new() { [""] = new(Clock.Seconds(state.Job.Clock)) };

    public override long Open(string path, bool binary) =>
        state.OpenFile(Fid.Of(new MemoryFileStream(Find(path), FileAccess.Read), binary));

    public override Stream Read(string path) =>
        new MemoryFileStream(Find(path), FileAccess.Read);

    public override IReadOnlyList<string> List(string folder) {
        var clean = Inside(folder);

        if (!folders.ContainsKey(clean)) {
            throw files.ContainsKey(clean) ? new IOException($"Requires a folder, but {folder} is a file.") : new DirectoryNotFoundException();
        }

        return Children(files.Keys.Concat(folders.Keys), clean);
    }

    public override PathKind Status(string path) {
        var clean = Inside(path);

        return files.ContainsKey(clean) ? PathKind.File : folders.ContainsKey(clean) ? PathKind.Folder : PathKind.None;
    }

    public override Stream Create(string path, FileMode mode, FileAccess access) {
        var clean = Inside(path);

        if (folders.ContainsKey(clean)) {
            throw new UnauthorizedAccessException($"Requires a file, but {path} is a folder.");
        }

        if (!folders.ContainsKey(Parent(clean))) {
            throw new DirectoryNotFoundException();
        }

        if (!files.TryGetValue(clean, out var file)) {
            if (mode == FileMode.Open) {
                throw new FileNotFoundException();
            }

            files[clean] = file = new MemoryFile(Now);
            Touch(Parent(clean));
        }

        if (mode == FileMode.Create) {
            file.Resize(0);
        }

        return new MemoryFileStream(file, access);
    }

    public override void Delete(string path) {
        var clean = Inside(path);

        if (!files.Remove(clean)) {
            throw new FileNotFoundException();
        }

        Touch(Parent(clean));
    }

    public override void Rename(string from, string to) {
        var source = Inside(from);
        var target = Inside(to);

        if (!files.TryGetValue(source, out var file)) {
            throw new FileNotFoundException();
        }

        if (files.ContainsKey(target) || folders.ContainsKey(target)) {
            throw new IOException($"Requires a new name, but there's already {to}.");
        }

        if (!folders.ContainsKey(Parent(target))) {
            throw new DirectoryNotFoundException();
        }

        files.Remove(source);
        files[target] = file;
        Touch(Parent(source));
        Touch(Parent(target));
    }

    public override void Replace(string from, string to) {
        var source = Inside(from);
        var target = Inside(to);

        if (Status(source) != PathKind.File) {
            throw new FileNotFoundException();
        }

        if (source == target) {
            return;
        }

        if (Status(target) == PathKind.Folder) {
            throw new IOException($"Requires a file, but {to} is a folder.");
        }

        if (Status(target) == PathKind.File) {
            Delete(target);
        }

        Rename(source, target);
    }

    public override void MakeFolder(string path) {
        var clean = Inside(path);
        List<string> made = [];

        for (var end = clean.IndexOf('/'); ; end = clean.IndexOf('/', end + 1)) {
            var folder = end < 0 ? clean : clean[..end];

            if (files.ContainsKey(folder)) {
                throw new IOException($"Requires a folder, but {folder} is a file.");
            }

            if (!folders.ContainsKey(folder)) {
                made.Add(folder);
            }

            if (end < 0) {
                break;
            }
        }

        foreach (var folder in made) {
            folders[folder] = new MemoryFolder(Now());
            Touch(Parent(folder));
        }
    }

    public override void DeleteFolder(string path, bool recursive) {
        var clean = Inside(path);

        if (clean.Length == 0) {
            throw new IOException("Requires a folder inside the file system, not its top.");
        }

        if (!folders.ContainsKey(clean)) {
            throw new DirectoryNotFoundException();
        }

        var prefix = $"{clean}/";
        var inside = files.Keys.Concat(folders.Keys).Where(entry => entry.StartsWith(prefix, StringComparison.Ordinal)).ToList();

        if (inside.Count > 0 && !recursive) {
            throw new IOException($"Requires an empty folder, but {path} has files or folders in it.");
        }

        foreach (var entry in inside) {
            files.Remove(entry);
            folders.Remove(entry);
        }

        folders.Remove(clean);
        Touch(Parent(clean));
    }

    public override void Copy(string from, string to) {
        var source = Find(from);
        var target = Inside(to);

        if (folders.ContainsKey(target)) {
            throw new UnauthorizedAccessException($"Requires a file, but {to} is a folder.");
        }

        if (!folders.ContainsKey(Parent(target))) {
            throw new DirectoryNotFoundException();
        }

        if (!files.TryGetValue(target, out var copy)) {
            files[target] = copy = new MemoryFile(Now);
            Touch(Parent(target));
        }
        else if (ReferenceEquals(copy, source)) {
            throw new IOException($"Requires two different files, but {from} and {to} are the same.");
        }

        copy.Resize(0);
        copy.Write(0, source.Bytes);
        
        copy.Modified = source.Modified;
        copy.Mode = source.Mode;
    }

    public override long Modified(string path) {
        var clean = Inside(path);

        return files.TryGetValue(clean, out var file)
            ? file.Modified
            : folders.TryGetValue(clean, out var folder)
                ? folder.Modified
                : throw new FileNotFoundException();
    }

    public override long Mode(string path) {
        var clean = Inside(path);

        return files.TryGetValue(clean, out var file)
            ? file.Mode
            : folders.TryGetValue(clean, out var folder)
                ? folder.Mode
                : throw new FileNotFoundException();
    }

    public override void SetMode(string path, long mode) {
        var clean = Inside(path);

        if (mode is < 0 or > 0xFFF) {
            throw new IOException($"Requires permissions from 0 to 7777 in octal, not {mode}.");
        }

        if (files.TryGetValue(clean, out var file)) {
            file.Mode = mode;
        }
        else if (folders.TryGetValue(clean, out var folder)) {
            folder.Mode = mode;
        }
        else {
            throw new FileNotFoundException();
        }
    }

    private long Now() =>
        Clock.Seconds(state.Job.Clock);

    private void Touch(string folder) {
        if (folders.TryGetValue(folder, out var entry)) {
            entry.Modified = Now();
        }
    }

    private MemoryFile Find(string path) {
        var clean = Inside(path);

        return files.TryGetValue(clean, out var file)
            ? file
            : folders.ContainsKey(clean)
                ? throw new UnauthorizedAccessException($"Requires a file, but {path} is a folder.")
                : throw new FileNotFoundException();
    }
}
