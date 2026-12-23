using System.Runtime.InteropServices;

namespace Forth;

internal static unsafe partial class Thunks {
    private const int Page = 4096;
    private const int X86Size = 16;

    private static readonly Lock Gate = new();
    private static nint variadic;
    private static nint x86;
    private static int* x86Counts;

    public static nint Variadic(int bucket) {
        lock (Gate) {
            if (variadic == 0) {
                var page = Allocate(32);
                var code = (byte*)page;

                for (var b = 1; b <= 2; b++) {
                    var at = code + (b - 1) * 16;
                    var size = b == 1 ? 8 : Signature.MostSlots;

                    at[0] = 0xB0;
                    at[1] = 8;
                    at[2] = 0xFF;
                    at[3] = 0xA4;
                    at[4] = 0x24;
                    *(int*)(at + 5) = 8 * size;
                }

                Protect(page, 32);
                variadic = page;
            }

            return variadic + (bucket - 1) * 16;
        }
    }

    public static nint X86(int shape, int index, int pop) {
        lock (Gate) {
            if (x86 == 0) {
                var count = 3 * Callbacks.Pool;
                var page = Allocate(count * X86Size);

                x86Counts = (int*)NativeMemory.AllocZeroed((nuint)(count * sizeof(int)));

                for (var i = 0; i < count; i++) {
                    var at = (byte*)page + i * X86Size;
                    var entry = Callbacks.X86Entry(i / Callbacks.Pool, i % Callbacks.Pool);

                    at[0] = 0xE8;
                    *(int*)(at + 1) = (int)(entry - ((nint)at + 5));
                    at[5] = 0x59;
                    at[6] = 0x03;
                    at[7] = 0x25;
                    *(int*)(at + 8) = (int)(nint)(x86Counts + i);
                    at[12] = 0xFF;
                    at[13] = 0xE1;
                    at[14] = 0x90;
                    at[15] = 0x90;
                }

                Protect(page, count * X86Size);
                x86 = page;
            }

            var slot = shape * Callbacks.Pool + index;
            x86Counts[slot] = pop;

            return x86 + slot * X86Size;
        }
    }

    private static nint Allocate(int length) {
        var size = (nuint)((length + Page - 1) / Page * Page);
        var page = OperatingSystem.IsWindows()
            ? VirtualAlloc(0, size, 0x3000, 0x04)
            : MapMemory(0, size, 3, OperatingSystem.IsMacOS() ? 0x1002 : 0x22, -1, 0);

        return page is 0 or -1 ? throw Failure() : page;
    }

    private static void Protect(nint page, int length) {
        var size = (nuint)((length + Page - 1) / Page * Page);
        var done = OperatingSystem.IsWindows()
            ? VirtualProtect(page, size, 0x20, out _) != 0
            : ProtectMemory(page, size, 5) == 0;

        if (!done) {
            throw Failure();
        }
    }

    private static Interruption Failure() =>
        new(new Error(Errors.Unsupported, "Unable to make the code that calls C."));

    [LibraryImport("libc", EntryPoint = "mmap")]
    private static partial nint MapMemory(nint address, nuint length, int protection, int flags, int file, long offset);

    [LibraryImport("libc", EntryPoint = "mprotect")]
    private static partial int ProtectMemory(nint address, nuint length, int protection);

    [LibraryImport("kernel32.dll")]
    private static partial nint VirtualAlloc(nint address, nuint size, uint type, uint protection);

    [LibraryImport("kernel32.dll")]
    private static partial int VirtualProtect(nint address, nuint size, uint protection, out uint previous);
}
