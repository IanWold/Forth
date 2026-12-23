using System.Runtime.InteropServices;

namespace Forth;

internal unsafe partial class UnixSerialStream : SerialStream {
    private static readonly bool Linux = OperatingSystem.IsLinux();
    private static readonly int WouldBlock = Linux ? 11 : 35;

    private readonly int port;
    private bool closed;

    public UnixSerialStream(string name, int baud, Scheduler scheduler) : base(scheduler) {
        port = Open(name, Linux ? 2 | 0x100 | 0x800 | 0x80000 : 2 | 4 | 0x20000 | 0x1000000);

        if (port < 0) {
            throw Failure($"Unable to open {name}", Marshal.GetLastPInvokeError());
        }

        var settings = stackalloc byte[256];

        if (GetAttributes(port, settings) != 0) {
            _ = Close(port);
            throw new IOException($"{name} isn't a serial port.");
        }

        MakeRaw(settings);

        var control = (uint*)settings + (Linux ? 2 : 4);
        *control = Linux ? (*control | 0x880) & ~0x80000040 : (*control | 0x8800) & ~0x30400u;

        if (SetSpeed(settings, (nuint)baud) != 0 || SetAttributes(port, 0, settings) != 0) {
            throw Abandon($"Unable to set {name} to {baud} baud");
        }

        _ = Control(port, Linux ? 0x540Cu : 0x2000740Du);
    }

    protected override int TryRead(Span<byte> buffer) {
        fixed (byte* bytes = buffer) {
            var read = Read(port, bytes, buffer.Length);

            if (read >= 0) {
                return (int)read;
            }

            return Marshal.GetLastPInvokeError() switch {
                4 => -1,
                5 => 0,
                var error when error == WouldBlock => -1,
                var error => throw Failure("Unable to read from the port", error),
            };
        }
    }

    protected override int TryWrite(ReadOnlySpan<byte> buffer) {
        fixed (byte* bytes = buffer) {
            var written = Write(port, bytes, buffer.Length);

            if (written >= 0) {
                return (int)written;
            }

            return Marshal.GetLastPInvokeError() switch {
                4 => 0,
                var error when error == WouldBlock => 0,
                var error => throw Failure("Unable to write to the port", error),
            };
        }
    }

    protected override bool Ready(bool writing) {
        var entry = new PollEntry { Port = port, Events = writing ? (short)4 : (short)1 };
        return Poll(&entry, 1, 50) > 0;
    }

    protected override void Dispose(bool disposing) {
        if (!closed) {
            closed = true;
            _ = Control(port, Linux ? 0x540Du : 0x2000740Eu);
            _ = Close(port);
        }

        base.Dispose(disposing);
    }

    private IOException Abandon(string message) {
        var failure = Failure(message, Marshal.GetLastPInvokeError());
        Close(port);

        return failure;
    }

    private struct PollEntry {
        public int Port;
        public short Events;
        public short Returned;
    }

    [LibraryImport("libc", EntryPoint = "open", StringMarshalling = StringMarshalling.Utf8, SetLastError = true)]
    private static partial int Open(string path, int flags);

    [LibraryImport("libc", EntryPoint = "close")]
    private static partial int Close(int port);

    [LibraryImport("libc", EntryPoint = "read", SetLastError = true)]
    private static partial nint Read(int port, byte* buffer, nint count);

    [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
    private static partial nint Write(int port, byte* buffer, nint count);

    [LibraryImport("libc", EntryPoint = "poll")]
    private static partial int Poll(PollEntry* entries, nuint count, int milliseconds);

    [LibraryImport("libc", EntryPoint = "ioctl")]
    private static partial int Control(int port, nuint request);

    [LibraryImport("libc", EntryPoint = "tcgetattr", SetLastError = true)]
    private static partial int GetAttributes(int port, byte* settings);

    [LibraryImport("libc", EntryPoint = "tcsetattr", SetLastError = true)]
    private static partial int SetAttributes(int port, int when, byte* settings);

    [LibraryImport("libc", EntryPoint = "cfmakeraw")]
    private static partial void MakeRaw(byte* settings);

    [LibraryImport("libc", EntryPoint = "cfsetspeed", SetLastError = true)]
    private static partial int SetSpeed(byte* settings, nuint speed);
}
