using System.Numerics;

namespace Forth;

internal class Isolation : IDisposable {
    private readonly State state;
    private readonly Job job;
    private readonly Compiler compiler;
    private readonly WordList[] order;
    private readonly WordList current;
    private readonly Word? latest;
    private readonly bool nameless;
    private readonly bool compiling;
    private readonly Definition? definition;
    private readonly int control;
    private readonly Interface? declaring;
    private readonly Implementation? implementing;
    private readonly CLibrary? library;
    private readonly CFunction? function;
    private readonly Signature? signature;
    private readonly Signature? callback;
    private readonly long radix;
    private readonly int precision;
    private readonly Stack<long> stack;
    private readonly Stack<double> floats;
    private readonly Stack<BigInteger> bigs;
    private readonly Depths depths;
    private readonly int localBase;
    private readonly int localTop;
    private readonly string? folder;
    private readonly Scope? scope;
    private readonly Seal[]? seals;
    private readonly Seal[] sealing;

    public Isolation(State state, WordList list, Scope package, string? packageFolder) {
        this.state = state;
        job = state.Job;
        compiler = state.Compiler;
        order = [.. state.Order];
        current = compiler.Current;
        latest = compiler.Latest;
        nameless = compiler.Nameless;
        compiling = state.IsCompiling;
        definition = compiler.Definition;
        control = compiler.Control.Count;
        declaring = compiler.Declaring;
        implementing = compiler.Implementing;
        library = compiler.CLibrary;
        function = compiler.LastFunction;
        signature = compiler.LastSignature;
        callback = compiler.LastCallback;
        radix = state.Memory[State.Base];
        precision = state.Precision;
        stack = state.Stack;
        floats = state.Floats;
        bigs = state.Bigs;
        depths = Depths.Of(state);
        localBase = state.LocalBase;
        localTop = state.LocalTop;
        folder = job.PackageFolder;
        scope = job.Scope;
        seals = job.Seals;
        sealing = [.. state.WordLists.Take(state.BuiltInLists).Select(builtIn => new Seal(builtIn.History.Count))];

        job.Seals = sealing;
        state.Seal(sealing);
        state.SetOrder([list, state.Forth]);

        compiler.Current = list;
        compiler.Latest = null;
        compiler.Nameless = false;
        compiler.Declaring = null;
        compiler.Implementing = null;
        compiler.CLibrary = null;
        compiler.LastFunction = null;
        compiler.LastSignature = null;
        compiler.LastCallback = null;
        state.IsCompiling = false;
        state.Memory[State.Base] = 10;
        state.Precision = State.StartPrecision;
        state.Stack = new();
        state.Floats = new();
        state.Bigs = new();
        job.PackageFolder = packageFolder;
        job.Scope = package;
    }

    public IReadOnlyList<Word> Added(int builtIn) =>
        sealing[builtIn].Added;

    public Result Check(string name) {
        if (compiler.Definition is { } open && open != definition) {
            return open.Unclosed() with { Included = [] };
        }

        if (Depths.Of(state).Since(depths with { Data = 0, Floats = 0, Bigs = 0 }) is not var (change, stack)) {
            return Result.Ok;
        }

        var items = Math.Abs(change) == 1 ? "item" : "items";
        var message = change < 0
            ? $"{name} took {-change} {items} from the {stack}, but a package has to leave it as it found it."
            : $"{name} left {change} {items} on the {stack}, but a package has to leave it {(stack == "return stack" ? "as it found it" : "empty")}.";

        return new Error(
            Errors.ControlMismatch,
            stack == "stack"
                ? $"{message} Check that each PACKAGE has its END-PACKAGE."
                : message
        );
    }

    public void Dispose() {
        if (seals is not null) {
            for (var i = 0; i < seals.Length; i++) {
                seals[i].Absorb(sealing[i]);
            }
        }

        job.Seals = seals;
        state.Seal(seals);
        state.SetOrder(order.Where(state.WordLists.Contains));

        compiler.Current = state.WordLists.Contains(current) ? current : state.Forth;
        compiler.Latest = latest;
        compiler.Nameless = nameless;
        compiler.Definition = definition;

        if (compiler.Control.Count > control) {
            compiler.Control.RemoveRange(control, compiler.Control.Count - control);
        }

        compiler.Declaring = declaring;
        compiler.Implementing = implementing;
        compiler.CLibrary = library;
        compiler.LastFunction = function;
        compiler.LastSignature = signature;
        compiler.LastCallback = callback;
        state.IsCompiling = compiling;
        state.Memory[State.Base] = radix;
        state.Precision = precision;
        state.Stack = stack;
        state.Floats = floats;
        state.Bigs = bigs;
        state.ReturnStack.Resize(Math.Min(state.ReturnStack.Count, depths.Returns));
        state.Loops.Count = Math.Min(state.Loops.Count, depths.Loops);
        state.LocalBase = localBase;
        state.LocalTop = localTop;
        job.PackageFolder = folder;
        job.Scope = scope;
    }
}
