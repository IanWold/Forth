using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Forth;

internal unsafe partial class WindowsSerialStream : SerialStream {
    private readonly SafeFileHandle port;

    public WindowsSerialStream(string name, int baud, Scheduler scheduler) : base(scheduler) {
        port = CreateFile(name.StartsWith(@"\\", StringComparison.Ordinal) ? name : @"\\.\" + name, 0xC0000000, 0, 0, 3, 0, 0);

        if (port.IsInvalid) {
            throw Failure($"Unable to open {name}", Marshal.GetLastPInvokeError());
        }

        var settings = stackalloc byte[28];
        *(uint*)settings = 28;

        if (GetCommState(port, settings) == 0) {
            port.Dispose();
            throw new IOException($"{name} isn't a serial port.");
        }

        *(uint*)(settings + 4) = (uint)baud;
        *(uint*)(settings + 8) = 0x1011;
        settings[18] = 8;
        settings[19] = 0;
        settings[20] = 0;

        if (SetCommState(port, settings) == 0) {
            throw Abandon($"Unable to set {name} to {baud} baud");
        }

        var timeouts = stackalloc uint[] { uint.MaxValue, 0, 0, 0, 0 };

        if (SetCommTimeouts(port, timeouts) == 0) {
            throw Abandon($"Unable to set up {name}");
        }
    }

    protected override int TryRead(Span<byte> buffer) {
        fixed (byte* bytes = buffer) {
            if (ReadFile(port, bytes, buffer.Length, out var read, 0) == 0) {
                throw Failure("Unable to read from the port", Marshal.GetLastPInvokeError());
            }

            return read > 0 ? read : -1;
        }
    }

    protected override int TryWrite(ReadOnlySpan<byte> buffer) {
        fixed (byte* bytes = buffer) {
            if (WriteFile(port, bytes, buffer.Length, out var written, 0) == 0) {
                throw Failure("Unable to write to the port", Marshal.GetLastPInvokeError());
            }

            return written;
        }
    }

    protected override bool Ready(bool writing) {
        var status = stackalloc uint[3];

        if (writing || ClearCommError(port, out _, status) == 0 || status[1] > 0) {
            return true;
        }

        Thread.Sleep(10);

        return false;
    }

    protected override void Dispose(bool disposing) {
        port.Dispose();
        base.Dispose(disposing);
    }

    private IOException Abandon(string message) {
        var failure = Failure(message, Marshal.GetLastPInvokeError());
        port.Dispose();

        return failure;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial SafeFileHandle CreateFile(string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int GetCommState(SafeFileHandle port, byte* settings);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int SetCommState(SafeFileHandle port, byte* settings);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int SetCommTimeouts(SafeFileHandle port, uint* timeouts);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int ClearCommError(SafeFileHandle port, out uint errors, uint* status);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int ReadFile(SafeFileHandle port, byte* buffer, int count, out int read, nint overlapped);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial int WriteFile(SafeFileHandle port, byte* buffer, int count, out int written, nint overlapped);
}
