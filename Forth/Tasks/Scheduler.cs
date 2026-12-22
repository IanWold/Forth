using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Forth;

public class Scheduler(State state) {
    private const int StackSize = 16 * 1024 * 1024;

    private static readonly TimeSpan Nap = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(int.MaxValue - 1);

    private readonly Dictionary<long, Job> jobs = [];
    private readonly Dictionary<long, string> names = [];
    private readonly List<Job> ring = [];
    private bool deadlocked;

    public Job Operator { get; } = new(State.UserArea, "OPERATOR") { Running = true, Pad = State.PadBuffer, Pictured = State.HoldBuffer };
    public bool Idle { get; set; }
    public bool HasTasks => ring.Count > 0;
    public IEnumerable<Job> Jobs => jobs.Values.Prepend(Operator);
    public bool CanRun => ring.Exists(job => Waiting(job) || Runnable(job));
    public Action<Job, Error>? Failed { get; set; }

    public void Name(long address, string name) =>
        names[address] = name;

    public bool TryGet(long address, [MaybeNullWhen(false)] out Job job) {
        job = address == Operator.Address ? Operator : jobs.GetValueOrDefault(address);
        return job is not null;
    }

    public bool Construct(long address) {
        if (TryGet(address, out _)) {
            return false;
        }

        jobs[address] = new Job(address, names.TryGetValue(address, out var name) ? name : $"Task {address}");
        state.Memory.Span(address, State.UserSize).Clear();
        state.Memory[address] = 10;

        return true;
    }

    public void Forget(long here) {
        foreach (var job in jobs.Values.Where(job => job.Address >= here && job != state.Job).ToList()) {
            jobs.Remove(job.Address);
            ring.Remove(job);
            job.Running = false;

            if (job.Pad is { } pad) {
                state.Memory.TryFree(pad);
            }

            if (job.Pictured is { } pictured) {
                state.Memory.TryFree(pictured);
            }

            foreach (var slot in job.Transient ?? []) {
                state.Memory.TryFree(slot);
            }
        }

        foreach (var address in names.Keys.Where(address => address >= here).ToList()) {
            names.Remove(address);
        }
    }

    public Result Start(long address, Word word) {
        if (!TryGet(address, out var job)) {
            return Errors.Argument("Requires a task made by CONSTRUCT.");
        }

        if (job.Running) {
            return Errors.Argument($"{job.Name} is already running.");
        }

        job.Reset();
        job.Text = state.Inherit();
        job.Running = true;
        ring.Add(job);

        new Thread(() => Run(job, word), StackSize) { IsBackground = true, Name = job.Name }.Start();

        return Result.Ok;
    }

    public Result Pause() {
        if (ring.Count == 0) {
            return Result.Ok;
        }

        state.Job.Wait = Wait.None;
        return Yield();
    }

    public Result Sleep(long milliseconds) {
        var me = state.Job;

        var perMillisecond = Stopwatch.Frequency / 1000;

        me.Until = Stopwatch.GetTimestamp() + Math.Min(milliseconds, long.MaxValue / 4 / perMillisecond) * perMillisecond;
        me.Wait = Wait.Sleep;

        var result = Yield();
        me.Wait = Wait.None;

        return result;
    }

    public Result Stop() {
        var me = state.Job;

        if (!me.Awakened) {
            me.Wait = Wait.Stop;

            var result = Yield();
            me.Wait = Wait.None;

            if (result is not Ok) {
                return result;
            }
        }

        me.Awakened = false;
        return Result.Ok;
    }

    public Result Awaken(long address) {
        if (!TryGet(address, out var job)) {
            return Errors.Argument("Requires a task made by CONSTRUCT.");
        }

        job.Awakened = true;
        return Result.Ok;
    }

    public Result Get(long mutex) {
        var result = Pause();
        var me = state.Job;

        if (result is Ok && state.Memory[mutex] is not 0 && state.Memory[mutex] != me.Address) {
            me.Mutex = mutex;
            me.Wait = Wait.Mutex;
            result = Yield();
            me.Wait = Wait.None;
        }

        if (result is Ok) {
            state.Memory[mutex] = me.Address;
        }

        return result;
    }

    public Result AwaitKey(Input input) {
        if (ring.Count == 0 && state.Job.Deadline == long.MaxValue || !input.Interactive) {
            return Result.Ok;
        }

        while (!input.KeyAvailable) {
            if (Sleep(Nap.Milliseconds) is Error error) {
                return error;
            }
        }

        return Result.Ok;
    }

    public Result Await(Task task) {
        if (task.IsCompleted) {
            return Result.Ok;
        }

        state.Output.Flush();

        if (ring.Count == 0) {
            while (Task.WaitAny([task], Nap) < 0) {
                if ((state.Interrupted || Expired(Operator)) && Check() is Error error) {
                    return error;
                }
            }

            return Result.Ok;
        }

        var me = state.Job;
        me.Pending = task;
        me.Wait = Wait.Network;

        var result = Yield();
        
        me.Wait = Wait.None;
        me.Pending = null;

        return result;
    }

    public Result Await(Func<bool> ready) {
        var me = state.Job;

        me.Ready = ready;
        me.Wait = Wait.Load;

        var result = Yield();

        me.Wait = Wait.None;
        me.Ready = null;

        return result;
    }

    public Result Await(Func<bool> ready, long until) {
        var me = state.Job;

        me.Ready = ready;
        me.Until = until;
        me.Wait = Wait.Channel;

        var result = Yield();

        me.Wait = Wait.None;
        me.Ready = null;

        return result;
    }

    public Result Check() {
        var me = state.Job;

        if (state.Pressed) {
            if (me == Operator || Idle) {
                Dismiss();
                return Errors.Thrown(Errors.UserInterrupt);
            }

            Switch(me, Operator);
        }

        if (Expired(me)) {
            return TimeLimit();
        }

        state.Settle(expired: false);
        return Result.Ok;
    }

    public void Dismiss() =>
        state.Dismiss(Expired(state.Job));

    public static bool Expired(Job job) =>
        job.Deadline != long.MaxValue && Stopwatch.GetTimestamp() >= job.Deadline;

    public TimeSpan? TimeLeft() {
        var deadline = state.Job.Deadline;

        if (deadline == long.MaxValue) {
            return null;
        }

        var left = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), deadline);

        return left < Moment ? Moment : left > Longest ? Longest : left;
    }

    private Result Yield() {
        var me = state.Job;
        Job? next;

        while ((next = Next(ring.IndexOf(me))) is null) {
            if (!ring.Exists(Waiting) && !Waiting(Operator)) {
                if (me == Operator) {
                    return Deadlock();
                }

                deadlocked = true;
                next = Operator;
                break;
            }

            Doze();
        }

        if (next != me) {
            Switch(me, next);
        }

        if (me == Operator && !Idle && deadlocked) {
            return Deadlock();
        }

        if (Expired(me)) {
            return TimeLimit();
        }

        if (me != Operator || Idle || !state.Pressed) {
            return Result.Ok;
        }

        Dismiss();
        return Errors.Thrown(Errors.UserInterrupt);
    }

    private Job? Next(int index) {
        var count = ring.Count + 1;

        for (var i = 1; i <= count; i++) {
            var position = (index + 1 + i) % count;
            var job = position == 0 ? Operator : ring[position - 1];

            if (Runnable(job)) {
                return job;
            }
        }

        return null;
    }

    private bool Runnable(Job job) =>
        job == Operator && state.Pressed || Expired(job) || job.Wait switch {
            Wait.None => true,
            Wait.Sleep => Stopwatch.GetTimestamp() >= job.Until,
            Wait.Stop => job.Awakened,
            Wait.Mutex => state.Memory[job.Mutex] == 0,
            Wait.Network => job.Pending is { IsCompleted: true },
            Wait.Channel => job.Ready!() || Stopwatch.GetTimestamp() >= job.Until,
            Wait.Load => job.Ready!(),
            _ => false,
        };

    private static bool Waiting(Job job) =>
        Timed(job) || job.Wait == Wait.Network || job.Deadline != long.MaxValue;

    private static bool Timed(Job job) =>
        job.Wait == Wait.Sleep || job.Wait == Wait.Channel && job.Until != long.MaxValue;

    private void Doze() {
        state.Output.Flush();

        var jobs = ring.Append(Operator).ToList();
        var wait = jobs.Exists(Timed)
            ? Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), jobs.Where(Timed).Min(job => job.Until))
            : Nap;
        var pending = jobs.Where(job => job.Wait == Wait.Network).Select(job => job.Pending!).ToArray();

        wait = wait < TimeSpan.Zero ? TimeSpan.Zero : wait > Nap ? Nap : wait;

        if (pending.Length > 0) {
            Task.WaitAny(pending, wait);
        }
        else {
            Thread.Sleep(wait);
        }
    }

    public Error TimeLimit() {
        state.Wake();
        return Errors.Thrown(Errors.TimeLimit);
    }

    private Error Deadlock() {
        deadlocked = false;
        return new Error(Errors.Deadlock, "No other task can run.");
    }

    private void Switch(Job from, Job to) {
        state.Save(from);
        state.Load(to);
        to.Turn.Release();
        from.Turn.Wait();
    }

    private void Run(Job job, Word word) {
        job.Turn.Wait();

        Result result;

        try {
            var called = word.Call(state);

            if (called is Ok && state.Compiler.Definition is { } open) {
                called = open.Unclosed();
            }

            result = Words.EndScope(state, 0, called);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            result = new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
        }

        if (result is Error { Code: not (Errors.Quit or Errors.Abort) } error) {
            Failed?.Invoke(job, error);
        }

        var index = ring.IndexOf(job);

        state.Save(job);
        ring.Remove(job);
        job.Running = false;
        job.Wait = Wait.None;

        Job? next;

        while ((next = Next(index - 1)) is null) {
            if (!ring.Append(Operator).Any(Waiting)) {
                deadlocked = true;
                next = Operator;
                break;
            }

            Doze();
        }

        Hand(next);
    }

    private void Hand(Job next) {
        state.Load(next);
        next.Turn.Release();
    }
}
