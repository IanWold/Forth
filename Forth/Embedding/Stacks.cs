using System.Text;

namespace Forth.Embedding;

/// <summary>
/// The stacks of an interpreter's running task.
/// Between calls they are the main task's, so a host pushes arguments before a call and pops results after it.
/// Inside a C# word they are the stacks of the task that runs the word.
/// A value that's missing, or isn't what was asked for, throws <see cref="ForthException"/>, which a C# word can let through as its error.
/// </summary>
public class Stacks {
    private readonly Interpreter owner;

    internal Stacks(Interpreter owner) =>
        this.owner = owner;

    /// <summary>
    /// How many values the data stack holds.
    /// </summary>
    public int Depth =>
        owner.Using().Stack.Count;

    /// <summary>
    /// How many numbers the float stack holds.
    /// </summary>
    public int FloatDepth =>
        owner.Using().Floats.Count;

    /// <summary>
    /// Pushes a number onto the data stack.
    /// </summary>
    public void Push(long value) =>
        owner.Using().Stack.Push(value);

    /// <summary>
    /// Pushes a flag onto the data stack, as -1 for true and 0 for false.
    /// </summary>
    public void Push(bool flag) =>
        owner.Using().Stack.Push(flag ? -1 : 0);

    /// <summary>
    /// Pushes a number onto the float stack.
    /// </summary>
    public void Push(double value) =>
        owner.Using().Floats.Push(value);

    /// <summary>
    /// Copies the text into the interpreter and pushes its address and length, as addr u.
    /// Between calls, the copy lasts until the next call returns, however many strings are pushed before it.
    /// Inside a word written in C#, it's that word's short-lived result, which lasts until the task runs another word that may make a short-lived string.
    /// A program that needs it for longer copies it, as SAVE-MEM does.
    /// </summary>
    public void Push(string text) {
        ArgumentNullException.ThrowIfNull(text);

        var state = owner.Using();
        long address;
        long length;

        if (owner.InWord) {
            if (state.Transient(text, out address, out length) is Error error) {
                throw new ForthException(error);
            }
        }
        else {
            if (!state.Memory.TryAllocate(Math.Max(text.Length, 1), out address)) {
                throw new ForthException(Errors.OutOfMemory());
            }

            length = state.Memory.Store(address, text);
            
            owner.Pushed(address);
        }

        state.Stack.Push(address);
        state.Stack.Push(length);
    }

    /// <summary>
    /// Pushes an execution token onto the data stack.
    /// </summary>
    public void Push(Xt xt) =>
        owner.Using().Stack.Push(owner.Token(xt));

    /// <summary>
    /// Pops a number from the data stack, and throws exception -4 if it's empty.
    /// </summary>
    public long Pop() {
        var stack = owner.Using().Stack;

        if (stack.Count < 1) {
            throw new ForthException(Errors.Underflow(1));
        }

        return stack.Pop();
    }

    /// <summary>
    /// Pops a flag from the data stack, where any number but 0 is true.
    /// </summary>
    public bool PopFlag() =>
        Pop() != 0;

    /// <summary>
    /// Pops a number from the float stack, and throws exception -45 if it's empty.
    /// </summary>
    public double PopFloat() {
        var floats = owner.Using().Floats;

        if (floats.Count < 1) {
            throw new ForthException(Errors.FloatsUnderflow(1));
        }

        return floats.Pop();
    }

    /// <summary>
    /// Pops a string's address and length, as addr u, and copies the text out.
    /// It throws exception -9 if the string isn't in the interpreter's memory, and -24 if a cell in it isn't a character.
    /// </summary>
    public string PopString() {
        var state = owner.Using();
        var stack = state.Stack;

        if (stack.Count < 2) {
            throw new ForthException(Errors.Underflow(2));
        }

        var length = stack.Pop();
        var address = stack.Pop();

        if (length < 0 || length > Memory.Limit || !state.Memory.Contains(address, length)) {
            throw new ForthException(Errors.Range());
        }

        var text = new StringBuilder((int)length);

        foreach (var code in state.Memory.Span(address, (int)length)) {
            if (code is < 0 or > 0x10FFFF || !Rune.IsValid((int)code)) {
                throw new ForthException(Errors.Argument($"Requires text, but {code} isn't a character."));
            }

            text.Append(new Rune((int)code));
        }

        return text.ToString();
    }

    /// <summary>
    /// Pops an execution token, and throws exception -256 if the number isn't one, or -305 if MARKER has forgotten its word.
    /// </summary>
    public Xt PopXt() =>
        owner.Find(Pop()) ?? throw new ForthException(Errors.Token());

    /// <summary>
    /// Runs a word on these stacks, from inside a C# word.
    /// If the word fails, it throws <see cref="ForthException"/> with the word's error, which the C# word can let through or catch, as CATCH would.
    /// If the word runs BYE, it throws too, and the program ends when the C# word does, even if it catches the exception.
    /// Between calls, use <see cref="Interpreter.Execute"/> instead.
    /// </summary>
    public void Execute(Xt xt) {
        var call = owner.Inside();

        switch (owner.Word(xt).Call(owner.Using())) {
            case Bye bye:
                call.Leaving = bye;
                throw new ForthException(new Error(Errors.Leaving, "Leaving.") { Leaving = bye });
            case Error error:
                throw new ForthException(error);
        }
    }

    /// <summary>
    /// Waits for the work to finish, from inside a C# word defined with waits set, while the interpreter's other tasks take turns.
    /// Cancel, KILL and Dispose end the wait with their error, and cancel the token the work was given.
    /// An exception from the work is thrown here, as it would be by awaiting it.
    /// </summary>
    public void Wait(Func<CancellationToken, Task> work) {
        ArgumentNullException.ThrowIfNull(work);

        Await(work).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Waits for the work to finish and returns its result, from inside a C# word defined with waits set, while the interpreter's other tasks take turns.
    /// Cancel, KILL and Dispose end the wait with their error, and cancel the token the work was given.
    /// An exception from the work is thrown here, as it would be by awaiting it.
    /// </summary>
    public T Wait<T>(Func<CancellationToken, Task<T>> work) {
        ArgumentNullException.ThrowIfNull(work);

        return Await(work).GetAwaiter().GetResult();
    }

    private TTask Await<TTask>(Func<CancellationToken, TTask> work) where TTask : Task {
        var name = owner.Inside().Waiter ?? throw new InvalidOperationException("Only a C# word defined with waits set can wait.");
        var state = owner.Using();
        var cancellation = new CancellationTokenSource();
        var task = work(cancellation.Token);

        if (state.Scheduler.Await(task, waits: $"waits in {name}") is Error error) {
            cancellation.Cancel();
            throw new ForthException(error);
        }

        cancellation.Dispose();

        return task;
    }
}
