using System.Collections;
using System.Runtime.InteropServices;
using System.Text;

namespace Forth.Tests;

public static class ClosedPipe {
    public static async Task<(string? Line, int Signal, int Status)> Run(string program, string[] arguments, TimeSpan limit, CancellationToken cancellation) {
        var ends = new int[2];

        if (Pipe(ends, 0x80000) != 0) {
            throw new IOException("Unable to make a pipe.");
        }

        var actions = new byte[512];
        _ = InitializeActions(actions);
        _ = AddDuplicate(actions, ends[1], 1);

        string?[] argv = [program, .. arguments, null];
        string?[] environment = [.. Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().Select(entry => $"{entry.Key}={entry.Value}"), null];
        var failed = Spawn(out var process, program, actions, 0, argv, environment);

        _ = DestroyActions(actions);
        _ = Close(ends[1]);

        if (failed != 0) {
            _ = Close(ends[0]);
            throw new IOException($"Unable to start {program}.");
        }

        var line = new List<byte>();
        var one = new byte[1];

        while (Read(ends[0], one, 1) == 1 && one[0] != '\n') {
            line.Add(one[0]);
        }

        _ = Close(ends[0]);

        var waiting = Task.Run(() => {
            _ = Wait(process, out var status, 0);
            return status;
        });

        if (await Task.WhenAny(waiting, Task.Delay(limit, cancellation)) != waiting) {
            _ = Kill(process, 9);
            await waiting;
            throw new TimeoutException($"{program} didn't end once its output was closed.");
        }

        var ended = await waiting;
        var signal = ended & 0x7f;

        return (Encoding.UTF8.GetString([.. line]), signal is 0 or 0x7f ? 0 : signal, ended >> 8 & 0xff);
    }

#pragma warning disable SYSLIB1054
    [DllImport("libc", EntryPoint = "pipe2")]
    private static extern int Pipe(int[] ends, int flags);

    [DllImport("libc", EntryPoint = "posix_spawn_file_actions_init")]
    private static extern int InitializeActions(byte[] actions);

    [DllImport("libc", EntryPoint = "posix_spawn_file_actions_adddup2")]
    private static extern int AddDuplicate(byte[] actions, int from, int to);

    [DllImport("libc", EntryPoint = "posix_spawn_file_actions_addclose")]
    private static extern int AddClose(byte[] actions, int handle);

    [DllImport("libc", EntryPoint = "posix_spawn_file_actions_destroy")]
    private static extern int DestroyActions(byte[] actions);

    [DllImport("libc", EntryPoint = "posix_spawn")]
    private static extern int Spawn(
        out int process,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        byte[] actions,
        nint attributes,
        [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string?[] arguments,
        [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string?[] environment
    );

    [DllImport("libc", EntryPoint = "read")]
    private static extern nint Read(int handle, byte[] buffer, nint count);

    [DllImport("libc", EntryPoint = "close")]
    private static extern int Close(int handle);

    [DllImport("libc", EntryPoint = "waitpid")]
    private static extern int Wait(int process, out int status, int options);

    [DllImport("libc", EntryPoint = "kill")]
    private static extern int Kill(int process, int signal);
#pragma warning restore SYSLIB1054
}
