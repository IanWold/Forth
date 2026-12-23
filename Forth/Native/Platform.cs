using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Forth;

internal static class Platform {
    public static Abi Abi {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => RuntimeInformation.ProcessArchitecture switch {
            Architecture.X86 => Abi.X86,
            Architecture.Arm64 when OperatingSystem.IsWindows() => Abi.WindowsArm64,
            Architecture.Arm64 when OperatingSystem.IsMacOS() => Abi.Apple,
            Architecture.Arm64 => Abi.Arm64,
            _ when OperatingSystem.IsWindows() => Abi.Windows64,
            _ => Abi.SystemV,
        };
    }

    public static bool Is64Bit => IntPtr.Size == 8;

    public static string Rid {
        get {
            var system = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
            var architecture = RuntimeInformation.ProcessArchitecture switch {
                Architecture.X86 => "x86",
                Architecture.Arm64 => "arm64",
                Architecture.Arm => "arm",
                _ => "x64",
            };

            return $"{system}-{architecture}";
        }
    }

    public static string LibraryFile(string name) =>
        OperatingSystem.IsWindows()
        ? $"{name}.dll"
        : OperatingSystem.IsMacOS()
            ? $"lib{name}.dylib"
            : $"lib{name}.so";
}
