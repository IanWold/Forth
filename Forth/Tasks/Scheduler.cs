using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

namespace Forth;

internal class Scheduler(State state) {
    private const int StackSize = 16 * 1024 * 1024;

    private static readonly TimeSpan Nap = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(int.MaxValue - 1);
    private static readonly TimeSpan Slice = TimeSpan.FromMilliseconds(10);

    private readonly Dictionary<long, Job> jobs = [];
    private readonly Dictionary<long, string> names = [];
    private readonly Dictionary<long, List<Job>> held = [];
    private readonly LinkedList<Job> ring = new();
    private readonly List<Clock> clocks = [];
    private readonly List<Channel> listening = [];
    private volatile int signalled;
    private volatile bool stopping;
    private bool deadlocked;
    private int lost;
    private long switches;

    public Job Operator { get; } = new(State.UserArea, "OPERATOR") { Running = true, Pad = State.PadBuffer, Pictured = State.HoldBuffer };
    public bool Idle { get; set; }
    public bool HasTasks => ring.Count > 0;
    public IEnumerable<Job> Jobs => jobs.Values.Prepend(Operator);
    public bool CanRun => ring.Any(job => Waiting(job) || Runnable(job));
    public Action<Job, Error>? Failed { get; set; }
    public Bye? Leaving { get; private set; }
    public bool Abandoned { get; private set; }
    public int Unjoined => lost + jobs.Values.Count(job => job.Failure is not null && !job.Joined && !Quiet(job));
    public int Signalled => signalled;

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

        var job = jobs[address] = new Job(address, names.TryGetValue(address, out var name) ? name : $"Task {address}");
        state.Memory.Span(address, State.UserSize).Clear();
        state.Memory[address] = 10;

        if (state.Memory.Block(address) is not 0 and var block) {
            if (!held.TryGetValue(block, out var tasks)) {
                held[block] = tasks = [];
            }

            tasks.Add(job);
        }

        return true;
    }

    public bool Busy(long block) =>
        held.Count > 0 && held.TryGetValue(block, out var tasks) && tasks.Exists(job => job.Running);

    public void ForgetBlock(long block) {
        if (held.Count > 0 && held.Remove(block, out var tasks)) {
            foreach (var job in tasks) {
                Drop(job);
            }
        }
    }

    public TaskState StateOf(Job job) =>
        !job.Running ? job.Outcome
        : job == state.Job || job.Wait == Wait.None ? TaskState.Running
        : TaskState.Waiting;

    public List<Job> Doomed(long here, HashSet<Word> forgotten) =>
        [.. jobs.Values.Where(job => (Forgotten(job.Address, here) || job.Word is { } word && forgotten.Contains(word)) && job != state.Job && job.Running)];

    public Result Retire(List<Job> doomed) {
        foreach (var job in doomed) {
            job.Cancelled = true;
        }

        return Await(() => !doomed.Exists(job => job.Running), $"waits for {doomed[0].Name} to end");
    }

    public void Forget(long here) {
        foreach (var job in jobs.Values.Where(job => Forgotten(job.Address, here) && job != state.Job).ToList()) {
            Drop(job);
        }

        foreach (var address in names.Keys.Where(address => Forgotten(address, here)).ToList()) {
            names.Remove(address);
        }
    }

    private static bool Forgotten(long address, long here) =>
        address >= here && address < Memory.Limit;

    private void Drop(Job job) {
        jobs.Remove(job.Address);
        names.Remove(job.Address);

        job.Running = false;

        job.Group?.Members.Remove(job);
        state.Output.TakeLost(job);

        if (job.Link.List == ring) {
            ring.Remove(job.Link);
        }

        if (job.Failure is not null && !job.Joined && !Quiet(job)) {
            lost++;
        }

        Release(job);
    }

    public Result Start(long address, Word word, long[]? values = null) {
        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        if (!TryGet(address, out var job)) {
            return Errors.Argument("Requires a task made by CONSTRUCT.");
        }

        if (job.Running) {
            return Errors.Argument($"{job.Name} is still running, so JOIN it before starting it again.");
        }

        if (word is Forgotten forgotten) {
            return forgotten.Fail();
        }

        if (!names.ContainsKey(address)) {
            job.Name = word.Name.Length > 0 ? word.Name : $"Task {address}";
        }

        try {
            new Thread(() => Run(job, word), StackSize) { IsBackground = true, Name = job.Name }.Start();
        }
        catch (OutOfMemoryException) {
            return new Error(-59, $"Unable to start {job.Name}, since the operating system won't make another thread.");
        }

        if (job.Failure is not null && !job.Joined) {
            lost++;
        }

        job.Reset();
        job.Failure = null;
        job.Reported = job.Joined = job.Cancelled = false;
        job.Text = state.Inherit();
        job.Clock = state.Job.Clock;
        job.Mount = state.Job.Mount;
        job.Word = word;
        job.Running = true;
        ring.AddLast(job.Link);

        foreach (var value in values ?? []) {
            job.Stack.Push(value);
        }

        if ((state.Job.Inner ?? state.Job.Group) is { Open: true } group) {
            job.Group = group;
            group.Members.Add(job);
        }

        return Result.Ok;
    }

    public Result Join(long address, bool kill) {
        if (!TryGet(address, out var job)) {
            return Errors.Argument("Requires a task made by CONSTRUCT.");
        }

        if (job == Operator) {
            return Errors.Argument($"Unable to {(kill ? "KILL" : "JOIN")} the main task, which runs until the program ends.");
        }

        if (job == state.Job) {
            return kill ? Errors.Thrown(Errors.Cancelled) : Errors.Argument("A task can't JOIN itself, since it would wait for ever.");
        }

        if (job.Running) {
            var me = state.Job;

            if (kill) {
                job.Cancelled = true;
            }

            me.Joining = job;

            var result = Await(() => !job.Running, $"waits for {job.Name} to end");

            me.Joining = null;

            if (result is not Ok) {
                if (!job.Running && job.Failure is { } missed && !job.Reported && !job.Joined) {
                    Report(job, missed);
                }

                return result;
            }
        }

        if (job.Outcome != TaskState.Failed || job.Failure is not { } failure) {
            return Result.Ok;
        }

        job.Joined = true;

        return failure.Joined();
    }

    public Result AwaitAll() =>
        ring.Count == 0 ? Result.Ok : Await(() => ring.Count == 0, null);

    public Result CancelAll() {
        foreach (var job in ring) {
            job.Cancelled = true;
        }

        return AwaitAll();
    }

    public void Abandon() {
        Leaving ??= Bye.Instance;
        state.Press();
    }

    public void Stay() =>
        Leaving = null;

    public void Listen(Channel channel) {
        lock (listening) {
            listening.Add(channel);
        }
    }

    public void Ignore(Channel channel) {
        lock (listening) {
            listening.Remove(channel);
        }
    }

    public bool Signal(int number, bool prompt) {
        if (stopping) {
            return false;
        }

        lock (listening) {
            if (listening.Count > 0) {
                var held = true;

                foreach (var channel in listening) {
                    held &= channel.Hold(number);
                }

                return held;
            }
        }

        if (state.Pressed || !prompt && Input.Blocking) {
            return false;
        }

        if (!prompt) {
            signalled = number;
        }
        else if (number != 2) {
            Leaving ??= new Bye(128 + number);
            signalled = number;
            stopping = true;
        }

        state.Press();
        return true;
    }

    public void Caught() {
        if (Leaving is null) {
            stopping = false;
            signalled = 0;
        }
    }

    public void EndAll() {
        Abandoned = true;
        Abandon();

        while (ring.First is { } next) {
            Switch(Operator, next.Value);
        }
    }

    public Result Pause() {
        Waited();

        if (ring.Count == 0) {
            return Stopped();
        }

        state.Job.Wait = Wait.None;
        return Yield();
    }

    public Result Share() {
        var me = state.Job;
        var now = Stopwatch.GetTimestamp();

        if (me.Took != switches) {
            me.Took = switches;
            me.Began = now;
        }
        else if (Stopwatch.GetElapsedTime(me.Began, now) >= Slice) {
            var result = Pause();

            me.Took = switches;
            me.Began = Stopwatch.GetTimestamp();

            return result;
        }

        return Stops();
    }

    public Result Stops() =>
        state.Interrupted || state.Job.Cancelled ? Stopped() : Result.Ok;

    public Result Sleep(long milliseconds) {
        Waited();

        var me = state.Job;

        me.Until = Clock.Later(me.Outside ? null : me.Clock, milliseconds);
        me.Wait = Wait.Sleep;

        var result = Yield();
        me.Wait = Wait.None;

        return result;
    }

    public Result Stop() {
        Waited();

        var me = state.Job;

        if (!me.Awakened) {
            me.Wait = Wait.Stop;
            me.Waits = "waits for AWAKEN";

            var result = Yield();
            me.Wait = Wait.None;
            me.Waits = null;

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
            me.Waits = "waits for a mutex";
            result = Yield();
            me.Wait = Wait.None;
            me.Waits = null;
        }

        if (result is Ok) {
            state.Memory[mutex] = me.Address;
        }

        return result;
    }

    public Result AwaitKey(Input input) {
        Waited();

        if (ring.Count == 0 && state.Job.Deadline == long.MaxValue || !input.Interactive) {
            return Result.Ok;
        }

        var me = state.Job;
        var result = Result.Ok;

        me.Outside = true;

        while (!input.KeyAvailable && result is Ok) {
            me.Waits = "waits for a key";
            result = Sleep(Nap.Milliseconds);
            me.Waits = null;
        }

        me.Outside = false;

        return result;
    }

    public Result Await(Task task, bool blocking = false, string? waits = null) {
        Waited();

        if (task.IsCompleted) {
            return Result.Ok;
        }

        state.Output.Flush();

        if (ring.Count == 0) {
            var profile = state.Profile;
            var start = profile is null ? 0 : Stopwatch.GetTimestamp();

            try {
                while (Task.WaitAny([task], Nap) < 0) {
                    if ((state.Interrupted || Expired(Operator)) && Check() is Error error) {
                        return error;
                    }
                }

                return Result.Ok;
            }
            finally {
                profile?.Waited(state.Job, Stopwatch.GetTimestamp() - start);
            }
        }

        var me = state.Job;
        me.Pending = task;
        me.Wait = blocking ? Wait.Blocking : Wait.Network;
        me.Waits = waits ?? (blocking ? "waits for a C function" : "waits for input or output");

        var result = Yield();
        
        me.Wait = Wait.None;
        me.Pending = null;
        me.Waits = null;

        return result;
    }

    public Result Await(Func<bool> ready, string? waits) {
        var me = state.Job;

        me.Ready = ready;
        me.Wait = Wait.Ready;
        me.Waits = waits;

        var result = Yield();

        me.Wait = Wait.None;
        me.Ready = null;
        me.Waits = null;

        return result;
    }

    public Result Await(Func<bool> ready, long until, string waits, bool outside = false, bool hearing = false) {
        Waited();

        var me = state.Job;

        me.Ready = ready;
        me.Until = until;
        me.Wait = Wait.Channel;
        me.Waits = waits;
        me.Outside = outside;
        me.Hearing = hearing;

        var result = Yield();

        me.Wait = Wait.None;
        me.Ready = null;
        me.Waits = null;
        me.Outside = false;
        me.Hearing = false;

        return result;
    }

    public Result Check() {
        var me = state.Job;

        if (Ends(me)) {
            return Leave();
        }

        if (state.Pressed) {
            if (me == Operator || Idle) {
                Dismiss();
                return Interrupted();
            }

            if (Operator.Wait != Wait.Blocking) {
                Switch(me, Operator);

                if (Ends(me)) {
                    return Leave();
                }
            }
        }

        if (state.Output.TakeLost(me)) {
            state.Settle(expired: false);
            return Errors.Thrown(Errors.ClosedOutput);
        }

        if (Expired(me)) {
            return TimeLimit();
        }

        state.Settle(expired: false);
        return Result.Ok;
    }

    public Result Stopped() {
        if (Landed() is Error cancelled) {
            return cancelled;
        }

        if ((state.Interrupted || Expired(state.Job)) && Check() is Error stopped) {
            return stopped;
        }

        return Landed();
    }

    public Result Landed() {
        var me = state.Job;

        if (!me.Cancelled) {
            return Result.Ok;
        }

        me.Cancelled = false;

        return Errors.Thrown(Errors.Cancelled);
    }

    public void Dismiss() =>
        state.Dismiss(Expired(state.Job));

    public static bool Expired(Job job) =>
        job.Deadline != long.MaxValue && Clock.Now(job.Clock) >= job.Deadline
        || job.Clock is { Limit: not long.MaxValue } clock && clock.Owner == job && Stopwatch.GetTimestamp() >= clock.Limit;

    public TimeSpan? TimeLeft() {
        var deadline = state.Job.Deadline;

        if (deadline == long.MaxValue || state.Job.Clock is not null) {
            return null;
        }

        var left = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), deadline);

        return left < Moment ? Moment : left > Longest ? Longest : left;
    }

    private void Waited() =>
        state.Memory.Leaks?.Waited();

    private Result Yield() {
        if (state.Profile is not { } profile) {
            return Pass();
        }

        var me = state.Job;
        var start = Stopwatch.GetTimestamp();
        var result = Pass();

        profile.Waited(me, Stopwatch.GetTimestamp() - start);

        return result;
    }

    private Result Pass() {
        var me = state.Job;
        Job? next;

        if (Ends(me)) {
            return Leave();
        }

        do {
            Advance();

            while ((next = Next(me == Operator ? null : me.Link)) is null) {
                if (Advance()) {
                    continue;
                }

                if (!ring.Any(Waiting) && !Waiting(Operator)) {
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

            if (Ends(me)) {
                return Leave();
            }
        } while (me.Wait == Wait.Blocking && me.Pending is { IsCompleted: false });

        if (me == Operator && !Idle && deadlocked) {
            return Deadlock();
        }

        if (me.Wait == Wait.Blocking) {
            return Result.Ok;
        }

        if (me.Cancelled) {
            return Landed();
        }

        if (Expired(me)) {
            return TimeLimit();
        }

        if (me != Operator || Idle || !state.Pressed) {
            return Result.Ok;
        }

        Dismiss();
        return Interrupted();
    }

    private Error Interrupted() {
        stopping |= signalled != 0;
        return Errors.Thrown(Errors.UserInterrupt);
    }

    private bool Quiet(Job job) =>
        job.Failure is { Code: Errors.ClosedOutput } && state.Output.Closed;

    private Job? Next(LinkedListNode<Job>? after) {
        var node = after is null ? ring.First : after.Next;

        for (var i = 0; i <= ring.Count; i++) {
            Job job;

            if (node is null) {
                job = Operator;
                node = ring.First;
            }
            else {
                job = node.Value;
                node = node.Next;
            }

            if (Runnable(job)) {
                return job;
            }
        }

        return null;
    }

    private bool Runnable(Job job) =>
        job.Wait == Wait.Blocking ? job.Pending is { IsCompleted: true } || job == Operator && Leaving is not null
        : job == Operator && (state.Pressed || Leaving is not null) || job.Cancelled || Expired(job) || job.Wait switch {
            Wait.None => true,
            Wait.Sleep => Now(job) >= job.Until,
            Wait.Stop => job.Awakened,
            Wait.Mutex => state.Memory[job.Mutex] == 0,
            Wait.Network => job.Pending is { IsCompleted: true },
            Wait.Channel => job.Ready!() || Now(job) >= job.Until,
            Wait.Ready => job.Ready!(),
            _ => false,
        };

    private static bool Waiting(Job job) =>
        Timed(job) || job.Wait is Wait.Network or Wait.Blocking || job.Hearing || job.Deadline != long.MaxValue
        || job.Clock is { Limit: not long.MaxValue } clock && clock.Owner == job;

    private static bool Timed(Job job) =>
        job.Wait == Wait.Sleep || job.Wait == Wait.Channel && job.Until != long.MaxValue;

    private static bool RealTimed(Job job) =>
        Timed(job) && (job.Clock is null || job.Outside);

    private static long Now(Job job) =>
        Clock.Now(job.Outside ? null : job.Clock);

    private bool Advance() {
        if (clocks.Count == 0) {
            return false;
        }

        var jumped = false;

        foreach (var clock in clocks) {
            var wake = long.MaxValue;
            var quiet = true;

            foreach (var job in ring.Append(Operator)) {
                if (job.Clock != clock) {
                    continue;
                }

                if (job.Outside || job.Wait is Wait.Network or Wait.Blocking || Runnable(job)) {
                    quiet = false;
                    break;
                }

                wake = Math.Min(wake, Math.Min(job.Deadline, Timed(job) ? job.Until : long.MaxValue));
            }

            if (!quiet || wake == long.MaxValue) {
                clock.Quiet = -1;
                continue;
            }

            var others = ring.Append(Operator).Count(job => job.Clock != clock && Runnable(job));

            if (clock.Quiet < 0) {
                clock.Quiet = switches;
                clock.Others = others;
            }

            if (others > 0 && switches - clock.Quiet < clock.Others) {
                continue;
            }

            clock.Ticks = Math.Max(clock.Ticks, wake);
            clock.Quiet = -1;
            jumped = true;
        }

        return jumped;
    }

    private void Doze() {
        state.Output.Flush();

        var jobs = ring.Append(Operator).ToList();
        var wait = jobs.Exists(RealTimed)
            ? Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), jobs.Where(RealTimed).Min(job => job.Until))
            : Nap;
        var pending = jobs.Where(job => job.Wait is Wait.Network or Wait.Blocking).Select(job => job.Pending!).ToArray();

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

    private Error Leave() =>
        new(Errors.Leaving, "Leaving.") { Leaving = Leaving };

    private bool Ends(Job job) =>
        Leaving is not null && (job == Operator || Abandoned);

    private Error Deadlock() {
        deadlocked = false;

        var stuck = ring.Prepend(Operator).Where(job => job.Waits is not null).Select(job => $"{job.Name} {job.Waits}").ToList();

        return new Error(Errors.Deadlock, stuck.Count == 0 ? "No other task can run." : $"No task can run: {string.Join(", ", stuck)}.");
    }

    private void Switch(Job from, Job to) {
        switches++;
        state.Save(from);
        state.Load(to);
        to.Turn.Release();
        from.Turn.Wait();
    }

    private void Run(Job job, Word word) {
        job.Turn.Wait();

        Result result;
        var stopped = false;

        try {
            var called = Ends(job) ? Leave() : job.Cancelled ? Landed() : word.Call(state);

            if (called is Ok && state.Compiler.Definition is { } open) {
                called = open.Unclosed();
            }

            if (called is Error { Code: not (Errors.Quit or Errors.Cancelled), Leaving: null } failed && state.Debugger is { Debugging: true } debugger) {
                stopped = true;

                if (debugger.Stop(job, failed) is Bye leaving) {
                    called = leaving;
                }
            }

            result = Words.EndTask(state, called);
        }
        catch (OutOfMemoryException) {
            result = Words.EndTask(state, Errors.OutOfMemory().Within(word, given: true));
        }
        catch (Exception exception) {
            result = new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
        }

        job.Cancelled = false;
        job.Outcome = result switch {
            Error { Code: Errors.Cancelled } or Error { Leaving: not null } => TaskState.Cancelled,
            Error { Code: not Errors.Quit } => TaskState.Failed,
            _ => TaskState.Ended,
        };

        if (result is Bye bye) {
            Leaving = bye;
            state.Wake();
        }

        if (result is Error { Code: not (Errors.Quit or Errors.Cancelled), Leaving: null } error) {
            job.Failure = error with { Task = job.Name };

            if (job.Group is { Open: true } group) {
                job.Joined = true;
                Fail(group, job, job.Failure);
            }
            else if (stopped || Quiet(job)) {
                job.Reported = true;
            }
            else if (error.Code != Errors.Abort && !ring.Prepend(Operator).Any(other => other.Joining == job)) {
                Report(job, job.Failure);
            }
        }

        var after = job.Link.Previous;

        state.Save(job);
        ring.Remove(job.Link);
        job.Running = false;
        job.Group?.Members.Remove(job);
        state.Output.TakeLost(job);
        Release(job);

        Job? next;

        if (Leaving is not null) {
            next = Operator;
        }
        else {
            Advance();

            while ((next = Next(after)) is null) {
                if (Advance()) {
                    continue;
                }

                if (!ring.Append(Operator).Any(Waiting)) {
                    deadlocked = true;
                    next = Operator;
                    break;
                }

                Doze();
            }
        }

        Hand(next);
    }

    public Result Group(Word word) {
        var me = state.Job;
        var group = new Group(me, me.Inner);
        me.Inner = group;
        var result = word.Call(state);
        me.Inner = group.Outer;

        if (group.Interrupted && me.Cancelled) {
            me.Cancelled = false;
        }

        group.Waiting = true;

        if (result is Bye or Error { Code: Errors.Leaving }) {
            group.Open = false;
            return result;
        }

        if (result is Error error && group.Failure is null) {
            group.Failure = error;
        }
        else if (result is Error { Code: not Errors.Cancelled } own && own != group.Failure) {
            group.Later.Add(own);
        }

        if (group.Failure is not null) {
            Cancel(group);
        }

        var waited = group.Members.Count == 0 ? Result.Ok : AwaitMembers(group, cleanup: group.Failure is not null);

        if (waited is Error { Code: not Errors.Leaving } stopped && group.Failure is null) {
            group.Failure = stopped;
            Cancel(group);
            waited = AwaitMembers(group, cleanup: true);
        }

        group.Open = false;

        if (waited is Error { Code: Errors.Leaving } leaving) {
            return leaving;
        }

        foreach (var later in group.Later) {
            state.Warn(later.Task is { } task ? $"{task} failed after an earlier error in its group: {later.Chain}" : $"TASK-GROUP-EXECUTE's word failed after an earlier error: {later.Chain}", "task");
        }

        return group.Failure?.Joined() ?? Result.Ok;
    }

    public void CancelGroup() {
        if (state.Job.Inner is { } group) {
            Cancel(group);
        }
    }

    private Result AwaitMembers(Group group, bool cleanup) {
        var me = state.Job;
        var deadline = me.Deadline;
        var clock = me.Clock?.Owner == me ? me.Clock : null;
        var limit = clock?.Limit ?? long.MaxValue;

        if (cleanup) {
            me.Deadline = long.MaxValue;
            clock?.Limit = long.MaxValue;
        }

        var result = Await(() => group.Members.Count == 0, "waits for the tasks in its group to end");

        me.Deadline = deadline;
        clock?.Limit = limit;

        return result;
    }

    public Result Group(Word word, long start) {
        var me = state.Job;

        if (me.Clock is not null) {
            return Errors.Argument("This task is already on a fake clock, and FAKE-CLOCK-EXECUTE can't be nested.");
        }

        var clock = new Clock(me, start) { Limit = me.Deadline };

        me.Deadline = long.MaxValue;
        me.Clock = clock;
        clocks.Add(clock);

        var result = Group(word);

        clocks.Remove(clock);
        me.Clock = null;
        me.Deadline = clock.Limit;

        foreach (var job in ring.Where(job => job.Clock == clock)) {
            var shift = Stopwatch.GetTimestamp() - clock.Ticks;

            job.Until = job.Until == long.MaxValue ? job.Until : job.Until + shift;
            job.Deadline = job.Deadline == long.MaxValue ? job.Deadline : job.Deadline + shift;
            job.Clock = null;
        }

        clock.Stop();

        return result;
    }

    private static void Fail(Group group, Job job, Error error) {
        if (group.Failure is not null) {
            group.Later.Add(error);
            return;
        }

        group.Failure = error;
        Cancel(group, except: job);

        if (!group.Waiting && !group.Owner.Cancelled) {
            group.Owner.Cancelled = true;
            group.Interrupted = true;
        }
    }

    private static void Cancel(Group group, Job? except = null) {
        foreach (var member in group.Members) {
            if (member != except) {
                member.Cancelled = true;
            }
        }
    }

    private void Report(Job job, Error error) {
        job.Reported = true;
        Failed?.Invoke(job, error);
    }

    private void Release(Job job) {
        if (job == Operator) {
            return;
        }

        if (job.Pad is { } pad) {
            state.Memory.TryFree(pad);
        }

        if (job.Pictured is { } pictured) {
            state.Memory.TryFree(pictured);
        }

        if (job.MatchCopy is { } copy) {
            state.Memory.TryFree(copy);
        }

        foreach (var slot in (job.Transient ?? []).Concat(job.Literals ?? []).Concat(job.Lent)) {
            if (slot != 0) {
                state.Memory.TryFree(slot);
            }
        }

        job.Pad = job.Pictured = job.MatchCopy = null;
        job.Transient = job.Literals = null;
        job.NextTransient = job.NextLiteral = 0;
        job.Lent.Clear();
        job.Text = null;
        job.Reset();
    }

    private void Hand(Job next) {
        switches++;
        state.Load(next);
        next.Turn.Release();
    }
}
