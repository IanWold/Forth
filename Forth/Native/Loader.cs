using System.Runtime.InteropServices;

namespace Forth;

internal static class Loader {
    private static readonly Lock Gate = new();
    private static nint standard;
    private static readonly Dictionary<string, (string Path, nint Handle)> Loaded = new(OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);

    public static nint Standard {
        get {
            if (standard == 0) {
                standard = OperatingSystem.IsWindows() ? NativeLibrary.Load("ucrtbase.dll") : NativeLibrary.GetMainProgramHandle();
            }

            return standard;
        }
    }

    public static bool IsPath(string name) =>
        name.Contains('.') || name.Contains('/') || name.Contains('\\');

    private static bool IsSystemPath(string path) =>
        OperatingSystem.IsMacOS()
        && (path.StartsWith("/usr/lib/", StringComparison.Ordinal) || path.StartsWith("/System/Library/", StringComparison.Ordinal));

    public static IEnumerable<string> Candidates(string name, string folder) {
        if (IsPath(name)) {
            yield return name;
            yield break;
        }

        var file = Platform.LibraryFile(name);

        yield return Path.Combine(folder, "lib", Platform.Rid, file);
        yield return file;

        if (OperatingSystem.IsMacOS()) {
            yield return Path.Combine("/opt/homebrew/lib", file);
        }
    }

    public static nint Load(string name, string folder, Func<string, string?> extract, out string error) {
        var reasons = new List<string>();

        foreach (var candidate in Candidates(name, folder)) {
            var full = Path.IsPathRooted(candidate) || candidate.Contains('/') || candidate.Contains('\\');
            var path = candidate;

            if (full) {
                path = extract(candidate) ?? candidate;

                if (!File.Exists(path) && !IsSystemPath(path)) {
                    reasons.Add($"{candidate} doesn't exist");
                    continue;
                }

                path = Path.GetFullPath(path);
            }

            var handle = Open(path, full, out var reason);

            if (handle != 0) {
                error = "";
                return handle;
            }

            reasons.Add(reason);
        }

        error = string.Join("; ", reasons);
        return 0;
    }

    public static nint Open(string path, bool full, out string error) {
        var key = full ? Path.GetFileName(path) : path;

        lock (Gate) {
            if (Loaded.TryGetValue(key, out var earlier)) {
                if (!full || earlier.Path == path) {
                    error = "";
                    return earlier.Handle;
                }

                throw new Interruption(new Error(Errors.LibraryTwice, $"Library loaded twice: {earlier.Path} and {path}."));
            }

            try {
                var handle = full && OperatingSystem.IsWindows()
                    ? NativeLibrary.Load(path, typeof(Loader).Assembly, DllImportSearchPath.UseDllDirectoryForDependencies | DllImportSearchPath.SafeDirectories)
                    : NativeLibrary.Load(path);

                Loaded[key] = (path, handle);
                error = "";

                return handle;
            }
            catch (Exception exception) when (exception is DllNotFoundException or BadImageFormatException or ArgumentException) {
                var reason = exception.Message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is [.., var last] ? last : "";
                error = reason.StartsWith("Unable to load", StringComparison.Ordinal) || reason.Length == 0 ? $"{path} can't be loaded" : reason;
                
                return 0;
            }
        }
    }

    public static nint Symbol(nint library, string name) =>
        NativeLibrary.TryGetExport(library, name, out var address) ? address : 0;
}
