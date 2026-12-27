using System.Diagnostics;

namespace Forth;

internal static class Patience {
    public static long Until(long milliseconds) =>
        milliseconds is > 0 and <= int.MaxValue
        ? Stopwatch.GetTimestamp() + milliseconds * Stopwatch.Frequency / 1000
        : long.MaxValue;

    public static void Share(Scheduler scheduler) =>
        Interrupt(scheduler.Share());

    public static void Heed(Scheduler scheduler) =>
        Interrupt(scheduler.Stops());

    private static void Interrupt(Result result) {
        if (result is Error error) {
            throw new Interruption(error);
        }
    }

    public static void Await(Scheduler scheduler, Task task, CancellationTokenSource cancel, long until = long.MaxValue) {
        if (until != long.MaxValue && !task.IsCompleted) {
            var left = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), until);

            cancel.CancelAfter(left > TimeSpan.Zero ? left : TimeSpan.Zero);
        }

        if (scheduler.Await(task, waits: "waits for the network") is Error error) {
            cancel.Cancel();
            throw new Interruption(error);
        }

        if (task.IsCanceled || task.Exception?.InnerException is OperationCanceledException) {
            throw new SocketTimeout();
        }
    }
}
