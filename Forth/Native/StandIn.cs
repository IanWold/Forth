using System.Runtime.ExceptionServices;

namespace Forth;

internal class StandIn {
    private static readonly TimeSpan Retire = TimeSpan.FromSeconds(20);
    private static readonly Lock Gate = new();
    private static readonly List<StandIn> Idle = [];

    private readonly SemaphoreSlim start = new(0);
    private readonly SemaphoreSlim finished = new(0);
    private Scheduler? scheduler;
    private Task? done;
    private Result result = Result.Ok;
    private ExceptionDispatchInfo? failure;

    private StandIn() =>
        new Thread(Run) { IsBackground = true, Name = "Stand-in" }.Start();

    public static StandIn Begin(Scheduler scheduler, Task done) {
        StandIn? standIn = null;

        lock (Gate) {
            if (Idle.Count > 0) {
                standIn = Idle[^1];
                Idle.RemoveAt(Idle.Count - 1);
            }
        }

        standIn ??= new StandIn();
        standIn.scheduler = scheduler;
        standIn.done = done;
        standIn.start.Release();

        return standIn;
    }

    public Result End() {
        finished.Wait();

        var ended = result;
        var failed = failure;

        scheduler = null;
        done = null;
        result = Result.Ok;
        failure = null;

        lock (Gate) {
            Idle.Add(this);
        }

        failed?.Throw();

        return ended;
    }

    private void Run() {
        while (true) {
            if (!start.Wait(Retire)) {
                lock (Gate) {
                    if (Idle.Remove(this)) {
                        return;
                    }
                }

                start.Wait();
            }

            try {
                result = scheduler!.Await(done!, blocking: true);
            }
            catch (Exception exception) {
                failure = ExceptionDispatchInfo.Capture(exception);
            }

            finished.Release();
        }
    }
}
