using System.Runtime.InteropServices;

namespace Forth;

internal static unsafe partial class Entropy {
    public static bool TryFill(Span<byte> bytes) {
        if (bytes.IsEmpty) {
            return true;
        }

        try {
            fixed (byte* start = bytes) {
                if (OperatingSystem.IsWindows()) {
                    return GenerateRandom(0, start, bytes.Length, 2) == 0;
                }

                for (var at = 0; at < bytes.Length; at += 256) {
                    if (GetEntropy(start + at, (nuint)Math.Min(256, bytes.Length - at)) != 0) {
                        return false;
                    }
                }

                return true;
            }
        }
        catch (DllNotFoundException) {
            return false;
        }
        catch (EntryPointNotFoundException) {
            return false;
        }
    }

    [LibraryImport("libc", EntryPoint = "getentropy")]
    private static partial int GetEntropy(byte* buffer, nuint length);

    [LibraryImport("bcrypt.dll", EntryPoint = "BCryptGenRandom")]
    private static partial int GenerateRandom(nint algorithm, byte* buffer, int length, int flags);
}
