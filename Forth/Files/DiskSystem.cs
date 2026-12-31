using System.IO.Enumeration;

namespace Forth;

internal class DiskSystem(State state) : FileSystem {
    public static readonly long Address = -16L << 32;

    public Bundle? Bundle { get; set; }

    public override long Open(string path, bool binary) {
        if (Bundle?.EmbeddedFile(path) is string embedded) {
            return state.OpenFile(Fid.Of(Bundle.Open(embedded), binary, Path.GetFullPath(path)));
        }

        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        return state.OpenFile(Fid.Of(stream, binary, stream.Name));
    }

    public override Stream Read(string path) =>
        Bundle?.EmbeddedFile(path) is string embedded
            ? Bundle.Open(embedded)
            : new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

    public override IReadOnlyList<string> List(string folder) =>
        Bundle?.EmbeddedFolder(folder) is string embedded
            ? [.. Bundle.Entries(embedded)]
            : [.. new DirectoryInfo(folder).GetFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false })
                .Select(entry => entry.Name)
                .Order(StringComparer.Ordinal)
            ];

    public override IReadOnlyList<PathEntry> Entries(string folder) {
        if (Bundle?.EmbeddedFolder(folder) is not null) {
            return base.Entries(folder);
        }

        var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
        var entries = new FileSystemEnumerable<PathEntry>(folder, (ref entry) => new(entry.FileName.ToString(), Kind(ref entry)), options).ToList();

        entries.Sort((first, second) => string.CompareOrdinal(first.Name, second.Name));

        return entries;

        static PathKind Kind(ref FileSystemEntry entry) =>
            (OperatingSystem.IsWindows() ? (entry.Attributes & FileAttributes.ReparsePoint) != 0 && entry.ToFileSystemInfo().LinkTarget is not null : new FileInfo(entry.ToFullPath()).LinkTarget is not null)
                ? PathKind.Link
                : entry.IsDirectory
                    ? PathKind.Folder
                    : PathKind.File;
    }

    public override PathKind Status(string path) {
        if (Bundle?.EmbeddedFile(path) is not null) {
            return PathKind.File;
        }

        if (Bundle?.EmbeddedFolder(path) is not null) {
            return PathKind.Folder;
        }

        var file = new FileInfo(path);

        if (!file.Exists) {
            return Directory.Exists(path) ? PathKind.Folder : PathKind.None;
        }

        if ((file.Attributes & FileAttributes.ReparsePoint) == 0) {
            return PathKind.File;
        }

        try {
            return file.ResolveLinkTarget(returnFinalTarget: true) is { Exists: false } ? PathKind.None : PathKind.File;
        }
        catch (IOException) {
            return PathKind.None;
        }
    }

    public override SortedSet<string> Glob(string pattern, Func<bool> stop) =>
        Bundle?.Glob(pattern) ?? Forth.Glob.Find(pattern, ".", stop);

    public override Stream Create(string path, FileMode mode, FileAccess access) {
        Refuse();

        return Bundle?.EmbeddedFile(path) is not null
            ? throw new UnauthorizedAccessException($"Requires a file outside the program, since files inside it can't be changed, not {path}.")
            : new FileStream(path, mode, access, FileShare.ReadWrite | FileShare.Delete);
    }

    public override void Delete(string path) {
        Refuse();

        if (File.Exists(path)) {
            File.Delete(path);
        }
        else if (FolderLink(path)) {
            Directory.Delete(path);
        }
        else {
            throw new FileNotFoundException();
        }
    }

    public override void Rename(string from, string to) {
        Refuse();

        if (!FolderLink(from)) {
            File.Move(from, to);
            return;
        }

        try {
            Directory.Move(from, to);
        }
        catch (DirectoryNotFoundException missing) {
            throw new IOException($"Could not find a part of the path '{Path.GetFullPath(to)}'.", missing);
        }
    }

    public override void Replace(string from, string to) {
        Refuse();

        if (Bundle?.EmbeddedFile(from) is not null || Bundle?.EmbeddedFile(to) is not null) {
            throw new UnauthorizedAccessException("Requires files outside the program, since files inside it can't be changed.");
        }

        if (Directory.Exists(from) && !FolderLink(from)) {
            throw new IOException($"Requires a file, but {from} is a folder.");
        }

        Renaming.Replace(Path.GetFullPath(from), Path.GetFullPath(to));
    }

    public override (Stream Stream, string Temporary, string Target) Beside(string path, FileAccess access) {
        Refuse();

        if (Bundle?.EmbeddedFile(path) is not null) {
            throw new UnauthorizedAccessException($"Requires a file outside the program, since files inside it can't be changed, not {path}.");
        }

        var full = new FileInfo(Path.GetFullPath(path));
        var target = full.LinkTarget is null ? full.FullName : full.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? full.FullName;

        if (Directory.Exists(target)) {
            throw new UnauthorizedAccessException($"Requires a file, but {path} is a folder.");
        }

        var folder = Path.GetDirectoryName(target)!;
        var mode = !OperatingSystem.IsWindows() && File.Exists(target) ? File.GetUnixFileMode(target) : (UnixFileMode?)null;

        for (var tries = 0; ; tries++) {
            var temporary = Path.Combine(folder, Hidden(Path.GetFileName(target)));
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = access, Share = FileShare.ReadWrite | FileShare.Delete };

            if (!OperatingSystem.IsWindows() && mode is { } kept) {
                options.UnixCreateMode = kept & (UnixFileMode)0x1FF;
            }

            FileStream stream;

            try {
                stream = new FileStream(temporary, options);
            }
            catch (IOException) when (tries < 9 && Path.Exists(temporary)) {
                continue;
            }

            try {
                if (!OperatingSystem.IsWindows() && mode is { } exact) {
                    File.SetUnixFileMode(stream.SafeFileHandle, exact);
                }
            }
            catch {
                stream.Dispose();
                File.Delete(temporary);
                throw;
            }

            return (stream, temporary, target);
        }
    }

    public override void MakeFolder(string path) {
        Refuse();
        Directory.CreateDirectory(path);
    }

    public override void DeleteFolder(string path, bool recursive) {
        Refuse();

        if (!Directory.Exists(path)) {
            throw new DirectoryNotFoundException();
        }

        Directory.Delete(path, recursive);
    }

    public override void Copy(string from, string to) {
        Refuse();

        if (Bundle?.EmbeddedFile(from) is string embedded) {
            using var input = Bundle.Open(embedded);
            using var output = new FileStream(to, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);

            input.CopyTo(output);
        }
        else {
            File.Copy(from, to, overwrite: true);
        }
    }

    public override long Modified(string path) =>
        Path.Exists(path)
            ? new DateTimeOffset(File.GetLastWriteTimeUtc(path)).ToUnixTimeSeconds()
            : throw new FileNotFoundException();

    public override long Mode(string path) =>
        !Path.Exists(path)
        ? throw new FileNotFoundException()
        : OperatingSystem.IsWindows()
            ? (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0 ? 0x124 : 0x1B6
            : (long)File.GetUnixFileMode(path);

    public override void SetMode(string path, long mode) {
        Refuse();

        if (mode is < 0 or > 0xFFF) {
            throw new IOException($"Requires permissions from 0 to 7777 in octal, not {mode}.");
        }

        if (!Path.Exists(path)) {
            throw new FileNotFoundException();
        }

        if (OperatingSystem.IsWindows()) {
            var attributes = File.GetAttributes(path);
            File.SetAttributes(path, (mode & 0x80) == 0 ? attributes | FileAttributes.ReadOnly : attributes & ~FileAttributes.ReadOnly);
        }
        else {
            File.SetUnixFileMode(path, (UnixFileMode)mode);
        }
    }

    private void Refuse() {
        if (state.Inspecting) {
            throw new Refusal(Errors.Inspecting());
        }
    }

    private static bool FolderLink(string path) =>
        new DirectoryInfo(path) is { Exists: true } folder && folder.LinkTarget is not null;
}
