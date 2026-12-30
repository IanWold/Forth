using System.Diagnostics;

namespace Forth.Embedding;

/// <summary>
/// An Ian's Forth interpreter that a .NET program runs Forth in.
/// Each one has every built-in word and its own dictionary, memory, stacks, files and tasks, and shares none of them with another interpreter.
/// Calls run one at a time, from any thread, and the main task runs on the calling thread.
/// The program's tasks run only while a call runs, so between calls they are paused.
/// Calls return a <see cref="ForthError"/> when the program fails, and null when it doesn't.
/// </summary>
public class Interpreter : IDisposable {
    private const int Idle = 0;
    private const int Calling = 1;
    private const int Ended = 2;
    private const int StackSize = 16 * 1024 * 1024;

    private static readonly TimeSpan Longest = TimeSpan.FromMilliseconds(int.MaxValue - 1);

    [ThreadStatic]
    private static HostCall? current;

    private readonly Forth.Interpreter inner;
    private readonly State state;
    private readonly Output output;
    private readonly TextWriter errors;
    private readonly Action<ForthError>? failed;
    private readonly TimeSpan timeout;
    private readonly ManualResetEventSlim ended = new();
    private readonly List<long> pushed = [];
    private int busy;
    private int disposing;
    private volatile bool disposed;
    private long disposedAt;

    /// <summary>
    /// Makes an interpreter with every built-in word, and with the options' input, output and timeout.
    /// </summary>
    public Interpreter(InterpreterOptions? options = null) {
        options ??= new InterpreterOptions();
        ArgumentNullException.ThrowIfNull(options.Output);
        ArgumentNullException.ThrowIfNull(options.Errors);
        ArgumentNullException.ThrowIfNull(options.Input);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.DisposeTimeout, TimeSpan.Zero);
        errors = options.Errors;
        failed = options.TaskFailed;
        timeout = options.DisposeTimeout;
        output = new Output(options.Output);
        inner = new Forth.Interpreter(output, new Input(options.Input), report: errors.WriteLine, errors: errors);
        state = inner.State;
        state.Scheduler.Failed = Failed;
        Stacks = new Stacks(this);
    }

    /// <summary>
    /// The stacks: the main task's between calls, and the running task's inside a C# word.
    /// </summary>
    public Stacks Stacks { get; }

    /// <summary>
    /// The status BYE ended the program with, or null if it hasn't.
    /// Once it's set, the interpreter takes no more calls.
    /// </summary>
    public int? ExitStatus { get; private set; }

    /// <summary>
    /// Interprets the source a line at a time, as a file is, so a \ comment ends with its line and a definition can run over several lines.
    /// A definition still open at the end is an error.
    /// After an error the stacks are emptied and the user variables that CATCH-RESTORES registered go back to what they were before the call, as they are at the prompt.
    /// </summary>
    public ForthError? Evaluate(string source, CancellationToken cancellation = default) {
        ArgumentNullException.ThrowIfNull(source);

        return Call(() => inner.Run(() => Interpret(source)), cancellation);
    }

    /// <summary>
    /// Interprets a file, as INCLUDED does, so its errors carry the file, line and column.
    /// A relative path is from the current directory.
    /// </summary>
    public ForthError? Include(string path, CancellationToken cancellation = default) {
        ArgumentException.ThrowIfNullOrEmpty(path);

        return Call(() => inner.Include(path), cancellation);
    }

    /// <summary>
    /// Runs a word in the main task, with its arguments from <see cref="Stacks"/>, and leaves its results there.
    /// </summary>
    public ForthError? Execute(Xt xt, CancellationToken cancellation = default) {
        var token = Token(xt);

        return Call(() => inner.Run(() => state.TryGetWord(token, out var word) ? word.Call(state) : Errors.Token()), cancellation);
    }

    /// <summary>
    /// Lets the program's tasks run until every one has ended, as the end of a file does for ians-forth.
    /// It returns exception -261 if they're all waiting for each other.
    /// A task's failure goes to <see cref="InterpreterOptions.TaskFailed"/> rather than here.
    /// </summary>
    public ForthError? AwaitTasks(CancellationToken cancellation = default) =>
        Call(() => inner.Run(state.Scheduler.AwaitAll), cancellation);

    /// <summary>
    /// Finds a word as the search order does, and returns null if there isn't one.
    /// </summary>
    public Xt? Find(string name) {
        ArgumentNullException.ThrowIfNull(name);

        return Using().TryFind(name, out var word) ? Xt(word) : null;
    }

    /// <summary>
    /// Adds a word that runs C#, to the word list that definitions go to.
    /// The help is written as a built-in word's is: its first line is the stack effect, such as ( n1 n2 -- n3 ), then a blank line, then what it does.
    /// HELP shows it, and the compiler's checks use the stack effect.
    /// The action reads and pushes through the stacks it's given, and fails by throwing <see cref="ForthException"/>.
    /// Any other exception fails the word with exception -21, keeping the exception for the host.
    /// A word that calls <see cref="Stacks.Wait"/> must set waits.
    /// </summary>
    public void Define(string name, string help, Action<Stacks> action, bool waits = false) {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentNullException.ThrowIfNull(help);
        ArgumentNullException.ThrowIfNull(action);

        if (name.Any(char.IsWhiteSpace)) {
            throw new ArgumentException("A word's name can't have spaces in it.", nameof(name));
        }

        var description = help.ReplaceLineEndings("\n").Trim();
        var effect = description.Split('\n', 2)[0].Trim();

        if (!effect.StartsWith('(') || !effect.EndsWith(')') || Contract.Parse(effect) is null) {
            throw new ArgumentException("The help's first line must be the word's stack effect, such as ( n1 n2 -- n3 ).", nameof(help));
        }

        var state = Using();

        state.Define(name, new Word(Adapt(name, action, waits)) {
            Description = description,
            Lifetime = StringsLeft(effect) switch {
                0 => null,
                1 => Lifetime.ShortLived(),
                _ => Lifetime.ShortLived("Each string"),
            },
            Waiting = waits ? Waiting.Always : null,
        });
        state.ReportWarnings();
    }

    /// <summary>
    /// Makes a new exception code with the message, as EXCEPTION does, for a C# word to throw or for Forth to THROW.
    /// </summary>
    public long Exception(string message) {
        ArgumentNullException.ThrowIfNull(message);

        var exceptions = Using().Exceptions;

        exceptions.Add(message);

        return Errors.FirstException - exceptions.Count + 1;
    }

    /// <summary>
    /// From any thread, makes the running call fail with exception -28 at its next loop or wait, as Ctrl+C does for ians-forth.
    /// It lands once, so CATCH can catch it.
    /// It does nothing when no call is running.
    /// </summary>
    public void Cancel() {
        if (Volatile.Read(ref busy) == Calling) {
            state.Press();
        }
    }

    /// <summary>
    /// From any thread, ends the program: it ends the running call, which returns exception -28, then cancels the tasks as KILL does and waits for them.
    /// Tasks still running after half of <see cref="InterpreterOptions.DisposeTimeout"/> end without their CATCHes running.
    /// Then it runs the main task's releases, such as FREE-LATER's, and closes every file the program opened.
    /// It also retires the program's C callbacks.
    /// A C function that calls one later throws exception -305 in whichever interpreter called that function.
    /// The slot of a retired callback is never used again.
    /// So a host that makes many interpreters needs their programs to free their callbacks with FREE-CALLBACK.
    /// It returns within the timeout, and a task inside a C# word or a C function that doesn't return ends when that returns.
    /// </summary>
    public void Dispose() {
        if (Interlocked.Exchange(ref disposing, 1) == 1) {
            return;
        }

        disposedAt = Stopwatch.GetTimestamp();
        disposed = true;

        if (Interlocked.CompareExchange(ref busy, Ended, Idle) == Idle) {
            Shutdown();
            return;
        }

        state.Scheduler.Abandon();

        if (Running() is null) {
            ended.Wait(Remaining());
        }
    }

    internal State Using() {
        if (Running() is not null) {
            return state;
        }

        ObjectDisposedException.ThrowIf(disposed, this);

        if (Volatile.Read(ref busy) != Idle) {
            throw new InvalidOperationException("A call is running, so only its C# words can use the interpreter until it returns.");
        }

        return state;
    }

    internal bool InWord =>
        Running() is not null;

    internal void Pushed(long address) =>
        pushed.Add(address);

    internal HostCall Inside() {
        if (Running() is { } call) {
            return call;
        }

        ObjectDisposedException.ThrowIf(disposed, this);

        throw new InvalidOperationException("Only a C# word of this interpreter can do this, while the word runs.");
    }

    internal long Token(Xt xt) =>
        ReferenceEquals(xt.Owner, this) ? xt.Token : throw new ArgumentException("The execution token belongs to another interpreter.", nameof(xt));

    internal Word Word(Xt xt) =>
        state.TryGetWord(Token(xt), out var word) ? word : throw new ForthException(Errors.Token());

    internal Xt? Find(long token) =>
        !state.TryGetWord(token, out var word) ? null
        : word is Forgotten forgotten ? throw new ForthException(forgotten.Fail())
        : Xt(word);

    private HostCall? Running() {
        var call = current;

        while (call is not null && call.Owner != this) {
            call = call.Outer;
        }

        return call;
    }

    private Xt Xt(Word word) =>
        new(this, state.ExecutionToken(word), word.Name);

    private Result Interpret(string source) {
        state.Push(new TextSource(source));

        try {
            while (state.Refill()) {
                if (Forth.Interpreter.Interpret(state) is not Ok and var result) {
                    return result;
                }
            }

            return Result.Ok;
        }
        finally {
            state.Pop();
        }
    }

    private ForthError? Call(Func<Result> run, CancellationToken cancellation) {
        Enter();

        try {
            if (cancellation.IsCancellationRequested) {
                return new ForthError(Errors.Thrown(Errors.UserInterrupt));
            }

            using var registration = cancellation.Register(state.Press);

            var result = run();

            output.Flush();

            return disposed ? new ForthError(new Error(Errors.UserInterrupt, "The interpreter was disposed.")) : Returned(result);
        }
        finally {
            foreach (var address in pushed) {
                state.Memory.TryFree(address);
            }

            pushed.Clear();
            Exit();
        }
    }

    private void Enter() {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (ExitStatus is not null) {
            throw new InvalidOperationException("BYE ended the program, so the interpreter takes no more calls.");
        }

        if (Interlocked.CompareExchange(ref busy, Calling, Idle) != Idle) {
            ObjectDisposedException.ThrowIf(disposed, this);
            throw new InvalidOperationException(Running() is not null
                ? "A C# word can't make a call into its own interpreter; Stacks.Execute runs a word from inside one."
                : "The interpreter is already running a call, and runs one at a time.");
        }

        state.Scheduler.Dismiss();

        if (disposed) {
            Exit();
            throw new ObjectDisposedException(GetType().FullName);
        }
    }

    private void Exit() {
        Interlocked.Exchange(ref busy, Idle);

        if (disposed && Interlocked.CompareExchange(ref busy, Ended, Idle) == Idle) {
            Shutdown();
        }
    }

    private ForthError? Returned(Result result) {
        switch (result) {
            case Bye bye:
                ExitStatus = bye.Status;
                return null;
            case Error { Code: not Errors.Quit } error:
                return new ForthError(error);
            default:
                return null;
        }
    }

    private Instruction Adapt(string name, Action<Stacks> action, bool waits) => _ => {
        var call = current = new HostCall(this, waits ? name : null, current);

        try {
            action(Stacks);
            return call.Leaving is { } bye ? bye : Result.Ok;
        }
        catch (Exception) when (call.Leaving is not null) {
            return call.Leaving;
        }
        catch (ForthException exception) {
            return exception.ToError(state);
        }
        catch (OutOfMemoryException) {
            return Errors.OutOfMemory();
        }
        catch (Exception exception) {
            return new HostError(Errors.Unsupported, exception.Message, exception);
        }
        finally {
            current = call.Outer;
        }
    };

    private void Failed(Job job, Error error) {
        var failure = new ForthError(inner.Placed(error with { Task = job.Name }));

        output.Flush();
        errors.WriteLine(failure);

        try {
            failed?.Invoke(failure);
        }
        catch (Exception exception) {
            errors.WriteLine($"TaskFailed threw {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void Shutdown() {
        var thread = new Thread(End, StackSize) { IsBackground = true, Name = "Dispose" };

        thread.Start();
        thread.Join(Remaining());
        ended.Set();
    }

    private void End() {
        var scheduler = state.Scheduler;

        scheduler.Stay();
        scheduler.Dismiss();

        if (scheduler.HasTasks) {
            using var press = new Timer(_ => state.Press(), null, Remaining() / 2, Timeout.InfiniteTimeSpan);

            inner.Run(scheduler.CancelAll);
            press.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            scheduler.Dismiss();
        }

        scheduler.EndAll();
        scheduler.Stay();
        scheduler.Dismiss();
        inner.End(Result.Ok);
        state.CloseFiles();
        output.Flush();
    }

    private TimeSpan Remaining() {
        var left = timeout - Stopwatch.GetElapsedTime(Volatile.Read(ref disposedAt));

        return left < TimeSpan.Zero ? TimeSpan.Zero : left > Longest ? Longest : left;
    }

    private static int StringsLeft(string effect) {
        var tokens = effect[(effect.LastIndexOf("--", StringComparison.Ordinal) + 2)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var strings = 0;

        for (var i = 1; i < tokens.Length; i++) {
            if (tokens[i - 1].AsSpan().TrimEnd("0123456789").EndsWith("addr", StringComparison.Ordinal) && tokens[i].AsSpan().TrimEnd("0123456789") is "u") {
                strings++;
            }
        }

        return strings;
    }
}
