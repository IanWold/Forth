using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Forth;

public enum Wait {
    None,
    Sleep,
    Stop,
    Mutex,
    Network,
}

public class Job(long address, string name) {
    public long Address { get; } = address;
    public string Name { get; } = name;
    public bool Running { get; set; }
    public Wait Wait { get; set; }
    public long Until { get; set; }
    public long Mutex { get; set; }
    public Task? Pending { get; set; }
    public bool Awakened { get; set; }
    public SemaphoreSlim Turn { get; } = new(0);
    public Stack<long> Stack { get; set; } = new();
    public Stack<long> ReturnStack { get; set; } = new();
    public Stack<double> Floats { get; set; } = new();
    public Stack<BigInteger> Bigs { get; set; } = new();
    public LoopStack Loops { get; set; } = new();
    public long[] Locals { get; set; } = new long[64];
    public int LocalBase { get; set; }
    public int LocalTop { get; set; }
    public int Depth { get; set; }
    public Error? Caught { get; set; }
    public Trial? Trial { get; set; }
    public Match? LastMatch { get; set; }
    public List<(string Name, string Value)> RequestHeaders { get; set; } = [];
    public Dictionary<string, string> ResponseHeaders { get; set; } = [with(StringComparer.OrdinalIgnoreCase)];
    public Redirection? Redirect { get; set; }

    public void Reset() {
        Stack = new();
        ReturnStack = new();
        Floats = new();
        Bigs = new();
        Loops = new();
        Locals = new long[64];
        LocalBase = LocalTop = Depth = 0;
        Caught = null;
        Trial = null;
        LastMatch = null;
        RequestHeaders = [];
        ResponseHeaders = new(StringComparer.OrdinalIgnoreCase);
        Redirect = null;
        Wait = Wait.None;
        Awakened = false;
    }
}

public class Scheduler(State state) {
    private const int StackSize = 16 * 1024 * 1024;

    private static readonly TimeSpan Nap = TimeSpan.FromMilliseconds(10);

    private readonly Dictionary<long, Job> jobs = [];
    private readonly Dictionary<long, string> names = [];
    private readonly List<Job> ring = [];
    private Job? current;
    private bool deadlocked;

    public Job Operator { get; } = new(State.UserArea, "OPERATOR") { Running = true };
    public Job Current => current ?? Operator;
    public bool Idle { get; set; }
    public bool HasTasks => ring.Count > 0;
    public bool IsOperator => current is null || current == Operator;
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
        foreach (var job in jobs.Values.Where(job => job.Address >= here && job != current).ToList()) {
            jobs.Remove(job.Address);
            ring.Remove(job);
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
        job.Running = true;
        ring.Add(job);

        new Thread(() => Run(job, word), StackSize) { IsBackground = true, Name = job.Name }.Start();

        return Result.Ok;
    }

    public Result Pause() {
        if (ring.Count == 0) {
            return Result.Ok;
        }

        Current.Wait = Wait.None;
        return Yield();
    }

    public Result Sleep(long milliseconds) {
        var me = Current;

        var perMillisecond = Stopwatch.Frequency / 1000;

        me.Until = Stopwatch.GetTimestamp() + Math.Min(milliseconds, long.MaxValue / 4 / perMillisecond) * perMillisecond;
        me.Wait = Wait.Sleep;

        var result = Yield();
        me.Wait = Wait.None;

        return result;
    }

    public Result Stop() {
        var me = Current;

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
        var me = Current;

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
        if (ring.Count == 0 || !input.Interactive) {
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
                if (state.Interrupted) {
                    state.Interrupted = false;
                    return Errors.Thrown(Errors.UserInterrupt);
                }
            }

            return Result.Ok;
        }

        var me = Current;
        me.Pending = task;
        me.Wait = Wait.Network;

        var result = Yield();
        
        me.Wait = Wait.None;
        me.Pending = null;

        return result;
    }

    public Result Interrupt() {
        if (Idle) {
            state.Interrupted = false;
            return Errors.Thrown(Errors.UserInterrupt);
        }

        Switch(Current, Operator);
        return Result.Ok;
    }

    private Result Yield() {
        var me = Current;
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

        if (me != Operator || Idle) {
            return Result.Ok;
        }

        if (deadlocked) {
            return Deadlock();
        }

        if (state.Interrupted) {
            state.Interrupted = false;
            return Errors.Thrown(Errors.UserInterrupt);
        }

        return Result.Ok;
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
        job == Operator && state.Interrupted || job.Wait switch {
            Wait.None => true,
            Wait.Sleep => Stopwatch.GetTimestamp() >= job.Until,
            Wait.Stop => job.Awakened,
            Wait.Mutex => state.Memory[job.Mutex] == 0,
            Wait.Network => job.Pending is { IsCompleted: true },
            _ => false,
        };

    private static bool Waiting(Job job) =>
        job.Wait is Wait.Sleep or Wait.Network;

    private void Doze() {
        state.Output.Flush();

        var jobs = ring.Append(Operator).ToList();
        var wait = jobs.Exists(job => job.Wait == Wait.Sleep)
            ? Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), jobs.Where(job => job.Wait == Wait.Sleep).Min(job => job.Until))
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

    private Error Deadlock() {
        deadlocked = false;
        return new Error(Errors.Deadlock, "No other task can run.");
    }

    private void Switch(Job from, Job to) {
        state.Save(from);
        state.Load(to);
        current = to;
        to.Turn.Release();
        from.Turn.Wait();
    }

    private void Run(Job job, Word word) {
        job.Turn.Wait();

        Result result;

        try {
            result = word.Call(state);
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
        current = next;
        next.Turn.Release();
    }
}
