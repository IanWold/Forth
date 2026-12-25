using System.Runtime.InteropServices;

namespace Forth;

internal static partial class Renaming {
    private const uint ReplaceExisting = 1;

    public static void Replace(string from, string to) {
        var replaced = OperatingSystem.IsWindows() ? MoveFile(from, to, ReplaceExisting) != 0 : Rename(from, to) == 0;

        if (!replaced) {
            throw new IOException(Marshal.GetLastPInvokeErrorMessage());
        }
    }

    [LibraryImport("libc", EntryPoint = "rename", StringMarshalling = StringMarshalling.Utf8, SetLastError = true)]
    private static partial int Rename(string from, string to);

    [LibraryImport("kernel32.dll", EntryPoint = "MoveFileExW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial int MoveFile(string from, string to, uint flags);
}
