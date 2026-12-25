using System.Runtime.InteropServices;

namespace Forth;

internal unsafe partial class StandardOutputStream : Stream {
    private const int Interrupted = 4;
    private const int BrokenPipe = 32;
    private const int WindowsBrokenPipe = 109;
    private const int WindowsNoData = 232;

    private static readonly bool Windows = OperatingSystem.IsWindows();
    private static readonly int WouldBlock = OperatingSystem.IsLinux() ? 11 : 35;

    private readonly nint handle = Windows ? GetStdHandle(-11) : 1;

    public Action? Lost { get; set; }

    public bool Closed { get; private set; }

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length =>
        throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> bytes) {
        if (Closed) {
            Lost?.Invoke();
            return;
        }

        fixed (byte* start = bytes) {
            var next = start;
            var left = bytes.Length;

            while (left > 0) {
                var written = Windows ? WriteWindows(next, left) : WriteUnix(next, left);

                if (written > 0) {
                    next += written;
                    left -= written;
                    continue;
                }

                if (written == 0) {
                    return;
                }

                var error = Marshal.GetLastPInvokeError();

                if (!Windows && error == Interrupted) {
                    continue;
                }

                if (!Windows && error == WouldBlock) {
                    var entry = new PollEntry { Handle = (int)handle, Events = 4 };
                    _ = Poll(&entry, 1, -1);
                    continue;
                }

                if (Windows ? error is WindowsBrokenPipe or WindowsNoData : error == BrokenPipe) {
                    Closed = true;
                    Lost?.Invoke();
                    return;
                }

                throw new IOException(Marshal.GetPInvokeErrorMessage(error));
            }
        }
    }

    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    private int WriteUnix(byte* bytes, int count) =>
        (int)WriteFile((int)handle, bytes, count);

    private int WriteWindows(byte* bytes, int count) =>
        WriteFile(handle, bytes, count, out var written, 0) != 0 ? written : -1;

    [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
    private static partial nint WriteFile(int handle, byte* bytes, nint count);

    [LibraryImport("libc", EntryPoint = "poll")]
    private static partial int Poll(PollEntry* entries, nuint count, int milliseconds);

    [LibraryImport("kernel32.dll", EntryPoint = "WriteFile", SetLastError = true)]
    private static partial int WriteFile(nint handle, byte* bytes, int count, out int written, nint overlapped);

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);
}
