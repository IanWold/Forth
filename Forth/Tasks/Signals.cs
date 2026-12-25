using System.Runtime.InteropServices;

namespace Forth;

internal static unsafe partial class Signals {
    private const nint Ignore = 1;
    private const int BrokenPipe = 13;

    private static readonly List<PosixSignalRegistration> registrations = [];
    private static readonly ManualResetEventSlim ended = new();
    private static volatile Scheduler? listener;
    private static volatile bool prompt;
    private static volatile bool raising;
    private static int stopped;

    public static bool Installed { get; private set; }

    public static bool Prompt {
        set => prompt = value;
    }

    public static void Install(bool prompt) {
        Signals.prompt = prompt;

        if (Installed) {
            return;
        }

        Installed = true;

        PosixSignal[] handled = OperatingSystem.IsWindows()
            ? [PosixSignal.SIGINT, PosixSignal.SIGQUIT, PosixSignal.SIGHUP]
            : [PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP, PosixSignal.SIGQUIT];

        foreach (var signal in handled) {
            if (OperatingSystem.IsWindows() || !Ignored(signal)) {
                registrations.Add(PosixSignalRegistration.Create(signal, Handle));
            }
        }
    }

    public static void Listen(Interpreter? interpreter) =>
        listener = interpreter?.State.Scheduler;

    public static void End() =>
        ended.Set();

    public static int Stop(int number) {
        stopped = number;
        return 128 + number;
    }

    public static int Lost() =>
        Stop(BrokenPipe);

    public static void Raise() {
        if (stopped == 0 || OperatingSystem.IsWindows()) {
            return;
        }

        raising = true;

        if (stopped == BrokenPipe) {
            Restore(BrokenPipe, 0);
        }

        if (Kill(Environment.ProcessId, stopped) == 0) {
            Thread.Sleep(TimeSpan.FromSeconds(5));
        }
    }

    public static void Nap() {
        if (OperatingSystem.IsWindows()) {
            Thread.Sleep(20);
            return;
        }

        var entry = new PollEntry { Handle = 0, Events = 1 };

        _ = Poll(&entry, 1, 200);
    }

    private static void Handle(PosixSignalContext context) {
        if (raising || context.Signal == PosixSignal.SIGQUIT && !prompt && !OperatingSystem.IsWindows()) {
            return;
        }

        context.Cancel = listener?.Signal(Number(context.Signal), prompt) ?? false;

        if (context.Cancel && OperatingSystem.IsWindows() && context.Signal == PosixSignal.SIGHUP) {
            ended.Wait(TimeSpan.FromSeconds(10));
        }
    }

    private static int Number(PosixSignal signal) =>
        signal switch {
            PosixSignal.SIGTERM => 15,
            PosixSignal.SIGHUP => OperatingSystem.IsWindows() ? 15 : 1,
            _ => 2,
        };

    private static bool Ignored(PosixSignal signal) {
        var number = signal switch {
            PosixSignal.SIGHUP => 1,
            PosixSignal.SIGINT => 2,
            PosixSignal.SIGQUIT => 3,
            _ => 15,
        };
        var old = stackalloc byte[256];

        return Query(number, null, old) == 0 && *(nint*)old == Ignore;
    }

    [LibraryImport("libc", EntryPoint = "poll")]
    private static partial int Poll(PollEntry* entries, nuint count, int milliseconds);

    [LibraryImport("libc", EntryPoint = "signal")]
    private static partial nint Restore(int signal, nint handler);

    [LibraryImport("libc", EntryPoint = "kill")]
    private static partial int Kill(int process, int signal);

    [LibraryImport("libc", EntryPoint = "sigaction")]
    private static partial int Query(int signal, byte* action, byte* old);
}
