using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Forth;

internal class Bundle(string executable, string main, SafeFileHandle handle, Dictionary<string, int> files, long[] offsets, int[] lengths) {
    private const int Tail = sizeof(long) + 16;

    private HashSet<string>? folders;

    private static ReadOnlySpan<byte> Marker => "IANSFORTHBUNDLE1"u8;

    private static StringComparison Comparison =>
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    public string Executable => executable;

    public string Main => main;

    private HashSet<string> Folders {
        get {
            if (folders is null) {
                folders = [];

                foreach (var name in files.Keys) {
                    for (var end = name.IndexOf('/'); end > 0; end = name.IndexOf('/', end + 1)) {
                        folders.Add(name[..end]);
                    }
                }
            }

            return folders;
        }
    }

    public string? Find(string path) =>
        Normalize(path) is string name && files.ContainsKey(name) ? name : null;

    public string? EmbeddedFile(string path) =>
        Inside(path) is string name && files.ContainsKey(name) ? name : null;

    public string? EmbeddedFolder(string path) =>
        Inside(path) is string name && (name.Length == 0 || Folders.Contains(name)) ? name : null;

    public SortedSet<string> Entries(string folder) {
        var prefix = folder.Length == 0 ? "" : $"{folder}/";
        var found = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var path in files.Keys.Concat(Folders)) {
            if (path.StartsWith(prefix, StringComparison.Ordinal) && path.IndexOf('/', prefix.Length) < 0) {
                found.Add(path[prefix.Length..]);
            }
        }

        return found;
    }

    public SortedSet<string>? Glob(string pattern) {
        if (Inside(pattern) is not string inside) {
            return null;
        }

        var segments = inside.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var found = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var path in files.Keys.Concat(Folders)) {
            if (Forth.Glob.Matches(path.Split('/'), 0, segments, 0)) {
                found.Add($"{executable}/{path}");
            }
        }

        return found;
    }

    public Stream Open(string name) {
        var index = files[name];
        var bytes = new byte[lengths[index]];

        Fill(handle, bytes, offsets[index]);

        return new MemoryStream(bytes, writable: false);
    }

    public string? Library(string path) {
        if (Find(path) is not string name) {
            return null;
        }

        var bytes = new byte[lengths[files[name]]];
        
        Fill(handle, bytes, offsets[files[name]]);

        var folder = Path.Combine(Words.CacheFolder(), "ians-forth", "lib", Convert.ToHexStringLower(new Sha256().Hash(bytes))[..16]);
        var target = Path.Combine(folder, Path.GetFileName(name));

        if (!File.Exists(target)) {
            Directory.CreateDirectory(folder);

            var temporary = $"{target}.{Environment.ProcessId}.tmp";
            File.WriteAllBytes(temporary, bytes);

            try {
                File.Move(temporary, target, overwrite: !OperatingSystem.IsWindows());
            }
            catch (IOException) when (File.Exists(target)) {
                File.Delete(temporary);
            }
        }

        return target;
    }

    public static string Folder(string name) =>
        name.LastIndexOf('/') is > 0 and var end ? name[..end] : "";

    public static Bundle? Read(string? executable) {
        if (executable is null) {
            return null;
        }

        SafeFileHandle handle;

        try {
            handle = File.OpenHandle(executable, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return null;
        }

        try {
            var size = RandomAccess.GetLength(handle);
            Span<byte> tail = stackalloc byte[Tail];

            if (size >= Tail) {
                Fill(handle, tail, size - Tail);

                var length = BinaryPrimitives.ReadInt64LittleEndian(tail);

                if (tail[sizeof(long)..].SequenceEqual(Marker) && length >= 0 && length <= size - Tail) {
                    var index = new byte[length];
                    Fill(handle, index, size - Tail - length);

                    using var reader = new BinaryReader(new MemoryStream(index), Encoding.UTF8);
                    var name = reader.ReadString();
                    var count = Math.Max(reader.ReadInt32(), 0);
                    var names = new string[count];
                    var lengths = new int[count];
                    var offset = size - Tail - length;

                    for (var i = 0; i < count; i++) {
                        names[i] = reader.ReadString();
                        lengths[i] = reader.ReadInt32();
                        offset -= lengths[i];
                    }

                    if (offset >= 0) {
                        var files = new Dictionary<string, int>(count);
                        var offsets = new long[count];

                        for (var i = 0; i < count; i++) {
                            files[names[i]] = i;
                            offsets[i] = offset;
                            offset += lengths[i];
                        }

                        return new(executable, name, handle, files, offsets, lengths);
                    }
                }
            }
        }
        catch (IOException) {
        }

        handle.Dispose();
        return null;
    }

    public static string? Write(string executable, string program, string target, string? project, List<Locked> packages, IEnumerable<string> patterns) {
        var name = Path.GetFileName(program);
        var folder = Path.GetDirectoryName(Path.GetFullPath(program))!;
        var output = Path.GetFullPath(target);
        Dictionary<string, string> files = [];
        var embedded = 0;

        Collect(folder, "", code: true);

        if (project is not null && File.Exists(Path.Combine(project, Project.FileName))) {
            files[Project.FileName] = Path.Combine(project, Project.FileName);
        }

        foreach (var package in packages) {
            var key = Packages.Key(package.Url)!;
            Collect(Path.Combine(project!, Packages.Folder, key), $"{Packages.Folder}/{key}/", code: true);
        }

        foreach (var pattern in patterns) {
            if (Embed(folder, "", name, "", pattern) is string problem) {
                return problem;
            }
        }

        foreach (var package in packages) {
            var key = Packages.Key(package.Url)!;
            var root = Path.Combine(project!, Packages.Folder, key);
            var (described, unreadable) = Packages.Read(root);

            if (described is null) {
                return unreadable;
            }

            foreach (var pattern in described.Embeds) {
                if (Embed(root, $"{Packages.Folder}/{key}/", package.Name, $" in the package {package.Name}", pattern) is string problem) {
                    return problem;
                }
            }
        }

        files[name] = Path.GetFullPath(program);

        File.Delete(target);

        using (var stream = File.Create(target)) {
            using (var input = File.OpenRead(executable)) {
                input.CopyTo(stream);
            }

            var lengths = new int[files.Count];
            var at = 0;

            foreach (var (path, source) in files) {
                var start = stream.Position;

                using (var input = File.OpenRead(source)) {
                    input.CopyTo(stream);
                }

                if (stream.Position - start > Array.MaxLength) {
                    throw new IOException($"{path} is too big to embed.");
                }

                lengths[at++] = (int)(stream.Position - start);
            }

            var index = stream.Position;
            using var writer = new BinaryWriter(stream, Encoding.UTF8);

            writer.Write(name);
            writer.Write(files.Count);
            at = 0;

            foreach (var path in files.Keys) {
                writer.Write(path);
                writer.Write(lengths[at++]);
            }

            writer.Flush();
            writer.Write(stream.Position - index);
            writer.Write(Marker);
        }

        if (!OperatingSystem.IsWindows()) {
            File.SetUnixFileMode(target, File.GetUnixFileMode(executable));
        }

        if (OperatingSystem.IsMacOS()) {
            using var codesign = Process.Start(Words.FindProgram("codesign") ?? "codesign", ["--sign", "-", "--force", target]);
            codesign?.WaitForExit();
        }

        return null;

        string? Embed(string root, string prefix, string owner, string where, string pattern) {
            if (Path.IsPathRooted(pattern) || Forth.Glob.Split(pattern).Contains("..")) {
                return $"Unable to embed {pattern}{where}, because embedded files have to be in {owner}'s folder or a folder inside it.";
            }

            var before = embedded;

            foreach (var match in Forth.Glob.Find(pattern, root, () => false)) {
                var path = Path.Combine(root, match);

                if (Directory.Exists(path)) {
                    Collect(path, $"{prefix}{match}/", code: false);
                }
                else if (!path.Equals(output, Comparison)) {
                    files[$"{prefix}{match}"] = path;
                    embedded++;
                }
            }

            return embedded == before ? $"No files match {pattern}{where}." : null;
        }

        void Collect(string folder, string prefix, bool code) {
            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos()) {
                if (entry.Name.StartsWith('.')) {
                    continue;
                }

                if (entry is DirectoryInfo { LinkTarget: null }) {
                    Collect(entry.FullName, $"{prefix}{entry.Name}/", code);
                }
                else if (entry is FileInfo && (!code || entry.Extension.Equals(".fth", StringComparison.OrdinalIgnoreCase) || prefix.EndsWith($"lib/{Platform.Rid}/", StringComparison.Ordinal)) && !entry.FullName.Equals(output, Comparison)) {
                    files[$"{prefix}{entry.Name}"] = entry.FullName;

                    if (!code) {
                        embedded++;
                    }
                }
            }
        }
    }

    private string? Inside(string path) {
        if (path.Length == 0 || path.Contains('\0')) {
            return null;
        }

        if (!WorkingFolder.TryFull(path, out var full) || !full.StartsWith(executable, Comparison)) {
            return null;
        }

        if (full.Length == executable.Length) {
            return "";
        }

        return full[executable.Length] == Path.DirectorySeparatorChar || full[executable.Length] == Path.AltDirectorySeparatorChar
            ? Normalize(full[(executable.Length + 1)..])
            : null;
    }

    private static string? Normalize(string path) {
        List<string> parts = [];

        foreach (var part in path.Split(OperatingSystem.IsWindows() ? ['/', '\\'] : ['/'])) {
            switch (part) {
                case "" or ".":
                    break;
                case "..":
                    if (parts.Count == 0) {
                        return null;
                    }

                    parts.RemoveAt(parts.Count - 1);
                    break;
                default:
                    parts.Add(part);
                    break;
            }
        }

        return string.Join('/', parts);
    }

    private static void Fill(SafeFileHandle handle, Span<byte> buffer, long offset) {
        while (buffer.Length > 0) {
            var read = RandomAccess.Read(handle, buffer, offset);

            if (read == 0) {
                throw new EndOfStreamException();
            }

            buffer = buffer[read..];
            offset += read;
        }
    }
}
