using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Forth;

internal abstract class SerialStream(Scheduler scheduler) : Stream {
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

        if (scheduler.Await(ready, waits: "waits for a serial port") is Error error) {
            cancel.Cancel();
            throw new Interruption(error);
        }
    }
}
