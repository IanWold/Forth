using System.Diagnostics.CodeAnalysis;

namespace Forth;

internal static class WorkingFolder {
    public const string Deleted = "The current folder has been deleted.";

    private static string? remembered;

    public static string? Current => Remember() ?? remembered;

    public static string? Remember() {
        try {
            return remembered = Environment.CurrentDirectory;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    public static bool TryFull(string path, [NotNullWhen(true)] out string? full) {
        full = Path.IsPathRooted(path) ? Path.GetFullPath(path) : Remember() is { } folder ? Path.GetFullPath(path, folder) : null;
        return full is not null;
    }

    public static Error Gone() =>
        new(Errors.OpenDirFailed, Deleted);

    public static void Set(string path) {
        Directory.SetCurrentDirectory(path);
        Remember();
    }
}
