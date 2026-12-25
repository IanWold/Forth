using System.Security.Cryptography;

namespace Forth;

internal static class TemporaryFiles {
    public const string Prefix = "ians-forth-";

    public static string Name(string prefix, string suffix = "") =>
        $"{prefix}{RandomNumberGenerator.GetString("abcdefghijklmnopqrstuvwxyz0123456789", 6)}{suffix}";

    public static string MakeFile() {
        for (var tries = 0; ; tries++) {
            var path = Path.Combine(Path.GetTempPath(), Name(Prefix, ".tmp"));
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };

            if (!OperatingSystem.IsWindows()) {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            try {
                new FileStream(path, options).Dispose();

                return path;
            }
            catch (IOException) when (tries < 9 && Path.Exists(path)) { }
        }
    }

    public static FileStream Spill() {
        for (var tries = 0; ; tries++) {
            var path = Path.Combine(Path.GetTempPath(), Name(Prefix, ".tmp"));
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, BufferSize = 1 << 16 };

            if (OperatingSystem.IsWindows()) {
                options.Options = FileOptions.DeleteOnClose;
            }
            else {
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            FileStream stream;

            try {
                stream = new FileStream(path, options);
            }
            catch (IOException) when (tries < 9 && Path.Exists(path)) {
                continue;
            }

            if (!OperatingSystem.IsWindows()) {
                File.Delete(path);
            }

            return stream;
        }
    }

    public static string MakeFolder() =>
        Directory.CreateTempSubdirectory(Prefix).FullName;

    public static Error? Delete(FileSystem system, string path) {
        var kind = system.Kind(path);

        try {
            if (kind == PathKind.File) {
                system.Delete(path);
            }
            else if (kind == PathKind.Folder) {
                system.DeleteFolder(path, recursive: true);
            }

            return null;
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return new Error(kind == PathKind.Folder ? Errors.DeleteTreeFailed : -64, $"Unable to delete {path}: {exception.Message}");
        }
    }
}
