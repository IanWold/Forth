namespace Forth;

internal abstract class FileSystem {
    private static long made;

    public long Number { get; } = Interlocked.Increment(ref made);

    public abstract long Open(string path, bool binary);

    public abstract Stream Read(string path);

    public abstract IReadOnlyList<string> List(string folder);

    public abstract PathKind Status(string path);

    public virtual IReadOnlyList<PathEntry> Entries(string folder) {
        var names = List(folder);
        var entries = new PathEntry[names.Count];

        for (var i = 0; i < names.Count; i++) {
            var path = Join(folder, names[i]);

            try {
                var kind = Status(path);
                entries[i] = kind == PathKind.None ? new(names[i], PathKind.File, -67) : new(names[i], kind);
            }
            catch (Refusal refusal) {
                entries[i] = new(names[i], PathKind.File, refusal.Error.Code);
            }
            catch (Exception exception) when (exception is (IOException and not Interruption) or UnauthorizedAccessException or ArgumentException) {
                entries[i] = new(names[i], PathKind.File, -67);
            }
        }

        return entries;
    }

    public Error Unlisted(string folder, Exception exception) =>
        Kind(folder) switch {
            PathKind.Folder => Errors.Unable(Errors.UnreadableFolder, $"read the folder {folder}", exception),
            PathKind.File => new Error(Errors.OpenDirFailed, $"Requires a folder, but {folder} is a file."),
            _ => Errors.NotFound(Errors.OpenDirFailed, "Folder", folder),
        };

    public virtual Stream Create(string path, FileMode mode, FileAccess access) =>
        throw Unwritable();

    public virtual void Delete(string path) =>
        throw ReadOnly();

    public virtual void Rename(string from, string to) =>
        throw ReadOnly();

    public virtual void Replace(string from, string to) =>
        throw ReadOnly();

    public virtual (Stream Stream, string Temporary, string Target) Beside(string path, FileAccess access) {
        if (Kind(path) == PathKind.Folder) {
            throw new UnauthorizedAccessException($"Requires a file, but {path} is a folder.");
        }

        var target = Inside(path);

        for (var tries = 0; ; tries++) {
            var temporary = Join(Parent(target), Hidden(target[(target.LastIndexOf('/') + 1)..]));

            if (Kind(temporary) != PathKind.None) {
                if (tries < 9) {
                    continue;
                }

                throw new IOException($"Unable to find a free name beside {path}.");
            }

            var stream = Create(temporary, FileMode.CreateNew, access);

            try {
                if (Kind(target) == PathKind.File) {
                    SetMode(temporary, Mode(target));
                }
            }
            catch (NotSupportedException) { }
            catch {
                stream.Dispose();
                Delete(temporary);
                
                throw;
            }

            return (stream, temporary, target);
        }
    }

    public static string Hidden(string name) =>
        $".{name}.{TemporaryFiles.Name(TemporaryFiles.Prefix)}";

    public virtual void MakeFolder(string path) =>
        throw Unwritable();

    public virtual void DeleteFolder(string path, bool recursive) =>
        throw ReadOnly();

    public virtual void Copy(string from, string to) {
        using var input = Read(from);
        using var output = Create(to, FileMode.Create, FileAccess.Write);

        input.CopyTo(output);
    }

    public virtual long Modified(string path) =>
        throw new NotSupportedException("Requires a file system that keeps times, such as disk or a memory-system.");

    public virtual long Mode(string path) =>
        throw new NotSupportedException("Requires a file system that keeps permissions, such as disk or a memory-system.");

    public virtual void SetMode(string path, long mode) =>
        throw new NotSupportedException("Requires a file system that keeps permissions, such as disk or a memory-system.");

    public PathKind Kind(string path) {
        try {
            return Status(path);
        }
        catch (Exception exception) when (exception is Refusal or (IOException and not Interruption) or UnauthorizedAccessException or ArgumentException) {
            return PathKind.None;
        }
    }

    public virtual SortedSet<string> Glob(string pattern, Func<bool> stop) {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        var stopped = false;

        if (Clean(pattern) is not { Length: > 0 } clean) {
            return found;
        }

        var segments = clean.Split('/');

        Walk("", 0);

        return found;

        void Walk(string folder, int index) {
            if (stopped || (stopped = stop())) {
                return;
            }

            var segment = segments[index];
            var last = index == segments.Length - 1;

            if (segment == "**") {
                if (!last) {
                    Walk(folder, index + 1);
                }

                foreach (var name in Names(folder)) {
                    if (name.StartsWith('.')) {
                        continue;
                    }

                    var path = Join(folder, name);

                    if (last) {
                        found.Add(path);
                    }

                    if (Kind(path) == PathKind.Folder) {
                        Walk(path, index);
                    }
                }
            }
            else if (segment.AsSpan().IndexOfAny('*', '?') < 0) {
                var path = Join(folder, segment);
                var kind = Kind(path);

                if (last && kind != PathKind.None) {
                    found.Add(path);
                }
                else if (!last && kind == PathKind.Folder) {
                    Walk(path, index + 1);
                }
            }
            else {
                foreach (var name in Names(folder)) {
                    if ((name.StartsWith('.') && !segment.StartsWith('.')) || !Forth.Glob.Matches(name, segment)) {
                        continue;
                    }

                    var path = Join(folder, name);

                    if (last) {
                        found.Add(path);
                    }
                    else if (Kind(path) == PathKind.Folder) {
                        Walk(path, index + 1);
                    }
                }
            }
        }

        IReadOnlyList<string> Names(string folder) {
            try {
                return List(folder);
            }
            catch (Exception exception) when (exception is Refusal or (IOException and not Interruption) or UnauthorizedAccessException or ArgumentException) {
                return [];
            }
        }
    }

    public static string? Clean(string path) {
        if (path.StartsWith('/') || path.Contains('\0')) {
            return null;
        }

        List<string> parts = [];

        foreach (var part in path.Split('/')) {
            switch (part) {
                case "" or ".":
                    break;
                case "..":
                    return null;
                default:
                    parts.Add(part);
                    break;
            }
        }

        return string.Join('/', parts);
    }

    public static string Inside(string path) =>
        Clean(path) ?? throw new ArgumentException($"Requires a path inside the file system, which doesn't start with / or have .. in it, not {path}.");

    public static string Join(string folder, string name) =>
        folder.Length == 0 ? name : $"{folder}/{name}";

    public static string Parent(string path) =>
        path.LastIndexOf('/') is > 0 and var end ? path[..end] : "";

    protected static IReadOnlyList<string> Children(IEnumerable<string> paths, string folder) {
        var names = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var path in paths) {
            if (path.Length > 0 && Parent(path) == folder) {
                names.Add(path[(path.LastIndexOf('/') + 1)..]);
            }
        }

        return [.. names];
    }

    protected static long AddFolders(HashSet<string> folders, string folder, long room = long.MaxValue) {
        var added = 0L;

        for (var end = folder.Length; end > 0 && added <= room && folders.Add(folder[..end]); end = folder.LastIndexOf('/', end - 1)) {
            added += end;
        }

        return added;
    }

    private static UnauthorizedAccessException ReadOnly() =>
        new("Requires disk or memory-system, since other file systems only read.");

    private static UnauthorizedAccessException Unwritable() =>
        new("Requires disk, memory-system, create-zip-system or create-tar-system, since other file systems only read.");
}
