using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Forth;

public abstract class SerialStream(Scheduler scheduler) : Stream {
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => true;

    public override long Length =>
        throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public static SerialStream Open(string name, int baud, Scheduler scheduler) =>
        OperatingSystem.IsWindows() ? new WindowsSerialStream(name, baud, scheduler) : new UnixSerialStream(name, baud, scheduler);

    public static SortedSet<string> Names() {
        var names = new SortedSet<string>(StringComparer.Ordinal);

        if (OperatingSystem.IsWindows()) {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");

            foreach (var value in key?.GetValueNames() ?? []) {
                if (key!.GetValue(value) is string name) {
                    names.Add(name);
                }
            }
        }
        else if (OperatingSystem.IsLinux()) {
            if (Directory.Exists("/sys/class/tty")) {
                foreach (var entry in Directory.EnumerateFileSystemEntries("/sys/class/tty")) {
                    var name = Path.GetFileName(entry);
                    var device = name.StartsWith("ttyS", StringComparison.Ordinal)
                        ? File.Exists($"{entry}/device/id") || Directory.Exists($"{entry}/device/of_node")
                        : Directory.Exists($"{entry}/device/tty");

                    if ((device || Directory.Exists($"/sys/bus/usb-serial/devices/{name}")) && File.Exists($"/dev/{name}")) {
                        names.Add($"/dev/{name}");
                    }
                }
            }
        }
        else {
            names.UnionWith(Directory.GetFiles("/dev", "cu.*"));
        }

        return names;
    }

    public override int Read(byte[] buffer, int offset, int count) {
        int read;

        while ((read = TryRead(buffer.AsSpan(offset, count))) < 0) {
            Wait(writing: false);
        }

        return read;
    }

    public override void Write(byte[] buffer, int offset, int count) {
        var rest = buffer.AsSpan(offset, count);

        while (rest.Length > 0) {
            var written = TryWrite(rest);

            if (written > 0) {
                rest = rest[written..];
            }
            else {
                Wait(writing: true);
            }
        }
    }

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    protected abstract int TryRead(Span<byte> buffer);

    protected abstract int TryWrite(ReadOnlySpan<byte> buffer);

    protected abstract bool Ready(bool writing);

    protected static IOException Failure(string message, int error) =>
        new($"{message}: {Marshal.GetPInvokeErrorMessage(error).TrimEnd('.', ' ', '\r', '\n')}.");

    private void Wait(bool writing) {
        using var cancel = new CancellationTokenSource();
        var token = cancel.Token;
        var ready = Task.Run(() => {
            while (!token.IsCancellationRequested && !Ready(writing)) { }
        });

        if (scheduler.Await(ready) is not Ok) {
            cancel.Cancel();
            throw new Interruption();
        }
    }
}

public unsafe partial class UnixSerialStream : SerialStream {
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

public unsafe partial class WindowsSerialStream : SerialStream {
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
