namespace Forth;

internal class CallContext(State state, bool blocking, CallContext? outer) {
    [ThreadStatic]
    private static CallContext? current;

    private TaskCompletionSource? back;
    private StandIn? away;

    public static CallContext? Current => current;

    public State State { get; } = state;
    public bool Blocking { get; } = blocking;
    public Error? Error { get; set; }

    public static CallContext Enter(State state, bool blocking) =>
        current = new CallContext(state, blocking, current);

    public void Leave() =>
        current = outer;

    public void Release() {
        if (!Blocking || !State.Scheduler.HasTasks) {
            return;
        }

        back = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        away = StandIn.Begin(State.Scheduler, back.Task);
    }

    public void Reclaim() {
        if (back is null || away is null) {
            return;
        }

        back.SetResult();

        if (away.End() is Error error) {
            Error ??= error;
        }

        back = null;
        away = null;
    }

    public static Result Stopped(State state) {
        var scheduler = state.Scheduler;

        if (scheduler.Landed() is Error cancelled) {
            return cancelled;
        }

        if ((state.Interrupted || Scheduler.Expired(state.Job)) && scheduler.Check() is Error stopped) {
            return stopped;
        }

        return scheduler.Landed();
    }

    public Result Finish() =>
        Error ?? (Blocking ? Stopped(State) : State.Interrupted ? State.Scheduler.Check() : Result.Ok);
}
