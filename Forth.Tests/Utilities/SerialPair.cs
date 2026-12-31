using System.Runtime.InteropServices;
using System.Text;

namespace Forth.Tests;

public class SerialPair : IDisposable {
    private static readonly Lazy<SerialPair> Shared = new(() => {
        var pair = new SerialPair();
        Environment.SetEnvironmentVariable("TEST_SERIAL_A", pair.First);
        Environment.SetEnvironmentVariable("TEST_SERIAL_B", pair.Second);

        return pair;
    });

    private readonly int[] terminals = new int[2];
    private readonly int[] holders = new int[2];
    private readonly string[] names = new string[2];
    private readonly Thread bridge;
    private volatile bool stopping;
    private bool closed;

    public SerialPair() {
        for (var i = 0; i < 2; i++) {
            var name = new byte[128];
            terminals[i] = OpenTerminal(2 | 0x100 | 0x80000);

            if (terminals[i] < 0 || Grant(terminals[i]) != 0 || Unlock(terminals[i]) != 0 || NameOf(terminals[i], name, name.Length) != 0) {
                throw new IOException($"Unable to make a pseudo-terminal: {Marshal.GetPInvokeErrorMessage(Marshal.GetLastSystemError())}");
            }

            names[i] = Encoding.ASCII.GetString(name, 0, Array.IndexOf(name, (byte)0));
            holders[i] = Open(names[i], 2 | 0x100 | 0x80000);

            if (holders[i] < 0) {
                throw new IOException($"Unable to open {names[i]}: {Marshal.GetPInvokeErrorMessage(Marshal.GetLastSystemError())}");
            }
        }

        bridge = new Thread(Carry) { IsBackground = true };
        bridge.Start();
    }

    public string First => names[0];
    public string Second => names[1];

    public static void Share() {
        if (OperatingSystem.IsLinux()) {
            _ = Shared.Value;
        }
    }

    public void HangUp() {
        if (closed) {
            return;
        }

        closed = true;
        stopping = true;
        bridge.Join(TimeSpan.FromSeconds(1));

        foreach (var terminal in terminals) {
            _ = Close(terminal);
        }

        foreach (var holder in holders) {
            _ = Close(holder);
        }
    }

    public void Dispose() =>
        HangUp();

    private void Carry() {
        var buffer = new byte[4096];
        var entries = new long[] { 1L << 32 | (uint)terminals[0], 1L << 32 | (uint)terminals[1] };

        while (!stopping) {
            if (Poll(entries, 2, 20) <= 0) {
                continue;
            }

            for (var i = 0; i < 2; i++) {
                if ((entries[i] >> 48 & 1) == 0) {
                    continue;
                }

                var read = (int)Read(terminals[i], buffer, buffer.Length);

                for (var written = 0; written < read;) {
                    var count = (int)Write(terminals[1 - i], buffer[written..read], read - written);

                    if (count <= 0) {
                        break;
                    }

                    written += count;
                }
            }
        }
    }

#pragma warning disable SYSLIB1054
    [DllImport("libc", EntryPoint = "posix_openpt")]
    private static extern int OpenTerminal(int flags);

    [DllImport("libc", EntryPoint = "grantpt")]
    private static extern int Grant(int terminal);

    [DllImport("libc", EntryPoint = "unlockpt")]
    private static extern int Unlock(int terminal);

    [DllImport("libc", EntryPoint = "ptsname_r")]
    private static extern int NameOf(int terminal, byte[] name, nint length);

    [DllImport("libc", EntryPoint = "open")]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);

    [DllImport("libc", EntryPoint = "close")]
    private static extern int Close(int terminal);

    [DllImport("libc", EntryPoint = "read")]
    private static extern nint Read(int terminal, byte[] buffer, nint count);

    [DllImport("libc", EntryPoint = "write")]
    private static extern nint Write(int terminal, byte[] buffer, nint count);

    [DllImport("libc", EntryPoint = "poll")]
    private static extern int Poll(long[] entries, nuint count, int milliseconds);
#pragma warning restore SYSLIB1054
}
