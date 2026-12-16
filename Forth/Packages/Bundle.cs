using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;

namespace Forth;

public class Bundle(string main, Dictionary<string, byte[]> files) {
    private static ReadOnlySpan<byte> Marker => "IANSFORTHBUNDLE1"u8;

    public string Main => main;

    public string? Find(string path) {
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

        var name = string.Join('/', parts);
        return files.ContainsKey(name) ? name : null;
    }

    public Stream Open(string name) =>
        new MemoryStream(files[name], writable: false);

    public static string Folder(string name) =>
        name.LastIndexOf('/') is > 0 and var end ? name[..end] : "";

    public static Bundle? Read(string? executable) {
        if (executable is null) {
            return null;
        }

        try {
            using var stream = File.OpenRead(executable);
            Span<byte> tail = stackalloc byte[sizeof(long) + Marker.Length];

            if (stream.Length < tail.Length) {
                return null;
            }

            stream.Seek(-tail.Length, SeekOrigin.End);
            stream.ReadExactly(tail);

            var length = BinaryPrimitives.ReadInt64LittleEndian(tail);
            if (!tail[sizeof(long)..].SequenceEqual(Marker) || length < 0 || length > stream.Length - tail.Length) {
                return null;
            }

            stream.Seek(-tail.Length - length, SeekOrigin.End);

            using var reader = new BinaryReader(stream, Encoding.UTF8);
            var name = reader.ReadString();
            Dictionary<string, byte[]> files = [];

            for (var count = reader.ReadInt32(); count > 0; count--) {
                files[reader.ReadString()] = reader.ReadBytes(reader.ReadInt32());
            }

            return new(name, files);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    public static void Write(string executable, string program, string target, string? packages = null) {
        var name = Path.GetFileName(program);
        var folder = Path.GetDirectoryName(Path.GetFullPath(program))!;
        Dictionary<string, byte[]> files = [];

        Collect(folder, "");

        if (packages is not null && Directory.Exists(packages) && Path.GetRelativePath(folder, packages).StartsWith("..")) {
            Collect(packages, $"{Packages.Folder}/");
        }

        files[name] = File.ReadAllBytes(program);

        File.Delete(target);

        using (var output = File.Create(target)) {
            using (var input = File.OpenRead(executable)) {
                input.CopyTo(output);
            }

            var start = output.Position;

            using var writer = new BinaryWriter(output, Encoding.UTF8);
            
            writer.Write(name);
            writer.Write(files.Count);

            foreach (var (path, bytes) in files) {
                writer.Write(path);
                writer.Write(bytes.Length);
                writer.Write(bytes);
            }

            writer.Flush();
            writer.Write(output.Position - start);
            writer.Write(Marker);
        }

        if (!OperatingSystem.IsWindows()) {
            File.SetUnixFileMode(target, File.GetUnixFileMode(executable));
        }

        if (OperatingSystem.IsMacOS()) {
            using var codesign = Process.Start("codesign", ["--sign", "-", "--force", target]);
            codesign?.WaitForExit();
        }

        void Collect(string folder, string prefix) {
            foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos()) {
                if (entry.Name.StartsWith('.')) {
                    continue;
                }

                if (entry is DirectoryInfo { LinkTarget: null }) {
                    Collect(entry.FullName, $"{prefix}{entry.Name}/");
                }
                else if (entry is FileInfo && entry.Extension.Equals(".fth", StringComparison.OrdinalIgnoreCase)) {
                    files[$"{prefix}{entry.Name}"] = File.ReadAllBytes(entry.FullName);
                }
            }
        }
    }
}
