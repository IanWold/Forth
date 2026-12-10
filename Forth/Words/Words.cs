using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using System.Text;

namespace Forth;

public static partial class Words {
    private static readonly (string Alias, string Name)[] _aliases = [
        ("SQRT", "FSQRT"),
        ("POW", "F**"),
        ("SIN", "FSIN"),
        ("COS", "FCOS"),
        ("TAN", "FTAN"),
        ("ASIN", "FASIN"),
        ("ACOS", "FACOS"),
        ("ATAN", "FATAN"),
        ("ATAN2", "FATAN2"),
        ("SINH", "FSINH"),
        ("COSH", "FCOSH"),
        ("TANH", "FTANH"),
        ("ROUND", "FROUND"),
        ("TRUNC", "FTRUNC"),
        ("EXP", "FEXP"),
        ("LN", "FLN"),
        ("LOG", "FLOG"),
        ("XEMIT", "EMIT"),
        ("XKEY", "KEY"),
        ("XKEY?", "KEY?"),
    ];

    public static readonly FrozenDictionary<string, Word> Dictionary =
        Combine(
            CoreWords(),
            CompilerWords(),
            SourceWords(),
            DoubleWords(),
            FloatWords(),
            FileWords(),
            ToolWords(),
            FacilityWords(),
            BlockWords(),
            StringWords()
        )
        .ToFrozenDictionary(entry => entry.Key, entry => entry.Value with { Name = entry.Key }, StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, Word> Combine(params Dictionary<string, Word>[] sets) {
        var words = new Dictionary<string, Word>(StringComparer.OrdinalIgnoreCase);
        foreach (var set in sets) {
            foreach (var (name, word) in set) {
                words.Add(name, word);
            }
        }

        foreach (var (alias, name) in _aliases) {
            words[alias] = words[name];
        }

        return words;
    }

    public static Result Run(Instruction[] code, int ip, State state) {
        if (++state.Depth > State.ShallowDepth && !RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            state.Depth--;
            return Errors.Overflow();
        }

        while ((uint)ip < (uint)code.Length) {
            var result = code[ip](state);
            ip++;

            if (ReferenceEquals(result.Value, Ok.Instance)) {
                continue;
            }

            if (result is not Branch branch) {
                state.Depth--;
                return result;
            }

            ip = branch.Target;
        }

        state.Depth--;
        return Result.Ok;
    }

    public static Instruction Literal(long value) => state => {
        state.Stack.Push(value);
        return Result.Ok;
    };

    public static Instruction Literal(long first, long second) => state => {
        state.Stack.Push(first, second);
        return Result.Ok;
    };

    public static Instruction FloatLiteral(double value) => state => {
        state.Floats.Push(value);
        return Result.Ok;
    };

    private static Instruction Entry(Definition definition, int entry) => state => {
        var loops = state.Loops.Count;
        var frame = state.LocalBase;
        var top = state.LocalTop;

        state.LocalBase = top;

        var result = Run(definition.Compiled, entry, state);

        state.LocalBase = frame;
        state.LocalTop = top;

        if (result is Ok) {
            state.Loops.Count = loops;
        }

        return result;
    };

    private static Word Do(Action<Stack<long>> action) => new(state => {
        action(state.Stack);
        return Result.Ok;
    });

    private static Word Constant(long value) =>
        new(Literal(value));

    private static Word FloatConstant(double value) =>
        new(FloatLiteral(value));

    private static Word Require(Func<Stack<long>, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 1 ? Errors.Underflow(1) : action(stateStack, stateStack.Pop());
    });

    private static Word Require(Func<Stack<long>, long, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 2 ? Errors.Underflow(2) : action(stateStack, stateStack.Pop(), stateStack.Pop());
    });

    private static Word Require(Func<Stack<long>, long, long, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 3 ? Errors.Underflow(3) : action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop());
    });

    private static Word Require(Func<Stack<long>, long, long, long, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 4 ? Errors.Underflow(4) : action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop());
    });

    private static Word Require(Action<Stack<long>, long> action) =>
        Require((s, a) => { action(s, a); return Result.Ok; });

    private static Word Require(Action<Stack<long>, long, long> action) =>
        Require((s, a, b) => { action(s, a, b); return Result.Ok; });

    private static Word Require(Action<Stack<long>, long, long, long> action) =>
        Require((s, a, b, c) => { action(s, a, b, c); return Result.Ok; });

    private static Word Require(Action<Stack<long>, long, long, long, long> action) =>
        Require((s, a, b, c, d) => { action(s, a, b, c, d); return Result.Ok; });

    private static Word Require(Action<Stack<long>, long, long, long, long, long, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 6) {
            return Errors.Underflow(6);
        }

        action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop());

        return Result.Ok;
    });

    private static Word RequireFloats(Action<Stack<double>, double> action) => new(state => {
        var f = state.Floats;
        if (f.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        action(f, f.Pop());

        return Result.Ok;
    });

    private static Word RequireFloats(Action<Stack<double>, double, double> action) => new(state => {
        var f = state.Floats;
        if (f.Count < 2) {
            return Errors.FloatsUnderflow(2);
        }

        action(f, f.Pop(), f.Pop());

        return Result.Ok;
    });

    private static Word RequireFloats(Action<Stack<double>, double, double, double> action) => new(state => {
        var f = state.Floats;
        if (f.Count < 3) {
            return Errors.FloatsUnderflow(3);
        }

        action(f, f.Pop(), f.Pop(), f.Pop());

        return Result.Ok;
    });

    private static Word Write(Action<State> write) => new(state => {
        write(state);
        return Result.Ok;
    });

    private static Word Take(Func<State, long, Result> action) => new(state =>
        state.Stack.Count < 1 ? Errors.Underflow(1) : action(state, state.Stack.Pop()));

    private static Word Take(Action<State, long> action) =>
        Take((state, value) => { action(state, value); return Result.Ok; });

    private static Word TakeFloat(Func<State, double, Result> action) => new(state =>
        state.Floats.Count < 1 ? Errors.FloatsUnderflow(1) : action(state, state.Floats.Pop()));

    private static Word TakeFloat(Action<State, double> action) =>
        TakeFloat((state, value) => { action(state, value); return Result.Ok; });

    private static Word Operator(Func<long, long> op) =>
        Require((s, a) => s.Push(op(a)));

    private static Word Operator(Func<long, long, long> op) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var b = stateStack.Pop();

        stateStack.Push(op(stateStack.Pop(), b));

        return Result.Ok;
    });

    private static Word Dividing(Func<long, long, long> op) => Require((s, b, a) => {
        if (b == 0) {
            return DivisionByZero();
        }

        s.Push(op(a, b));
        return Result.Ok;
    });

    private static Word Shift(Func<long, int, long> shift) => Require((s, n, a) => {
        if (n is < 0 or > 63) {
            return Errors.Argument("Requires a shift from 0 to 63.");
        }

        s.Push(shift(a, (int)n));
        return Result.Ok;
    });

    private static Word Predicate(Func<long, bool> predicate) =>
        Require((s, a) => s.Push(Flag(predicate(a))));

    private static Word Predicate(Func<long, long, bool> predicate) =>
        Require((s, b, a) => s.Push(Flag(predicate(a, b))));

    private static Word FloatOperator(Func<double, double> op) =>
        RequireFloats((f, a) => f.Push(op(a)));

    private static Word FloatOperator(Func<double, double, double> op) =>
        RequireFloats((f, b, a) => f.Push(op(a, b)));

    private static Word FloatPredicate(Func<double, bool> predicate) =>
        TakeFloat((state, a) => state.Stack.Push(Flag(predicate(a))));

    private static Word FloatPredicate(Func<double, double, bool> predicate) => new(state => {
        var f = state.Floats;
        if (f.Count < 2) {
            return Errors.FloatsUnderflow(2);
        }

        var b = f.Pop();
        var a = f.Pop();

        state.Stack.Push(Flag(predicate(a, b)));

        return Result.Ok;
    });

    private static Word Address(Action<State, long> action) =>
        Address((state, address) => { action(state, address); return Result.Ok; });

    private static Word Address(Func<State, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        var address = stateStack.Pop();

        return state.Memory.Contains(address) ? action(state, address) : Errors.Address();
    });

    private static Word Address(Action<State, long, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var address = stateStack.Pop();
        var value = stateStack.Pop();

        if (!state.Memory.Contains(address)) {
            return Errors.Address();
        }

        action(state, address, value);

        return Result.Ok;
    });

    private static Word Cells(int count, Func<State, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        var address = stateStack.Pop();
        return state.Memory.Contains(address, count) ? action(state, address) : Errors.Address();
    });

    private static Word Region(Func<State, long, int, Result> action) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        return TryPopRegion(state, out var address, out var length) ? action(state, address, length) : Errors.Range();
    });

    private static Word Region(Action<State, long, int> action) =>
        Region((state, address, length) => { action(state, address, length); return Result.Ok; });

    private static Word Regions(Func<State, long, int, long, int, Result> action) => new(state => {
        if (state.Stack.Count < 4) {
            return Errors.Underflow(4);
        }

        var secondValid = TryPopRegion(state, out var second, out var secondLength);
        var firstValid = TryPopRegion(state, out var first, out var firstLength);

        return firstValid && secondValid ? action(state, first, firstLength, second, secondLength) : Errors.Range();
    });

    private static Word Text(Func<State, string, Result> action) =>
        Region((state, address, length) => action(state, ReadText(state, address, length)));

    private static Word Delimited(Func<State, char, Result> action) => Take((state, delimiter) =>
        IsCharacter(delimiter) && delimiter <= char.MaxValue ? action(state, (char)delimiter) : Errors.Argument("Requires a valid delimiter."));

    private static Word Immediate(Instruction action) =>
        new(action, Immediate: true);

    private static Word Immediate(Action<State> action) =>
        Immediate(state => { action(state); return Result.Ok; });

    private static Word Compiling(Instruction action) =>
        new(state => state.IsCompiling ? action(state) : new Error(Errors.CompileOnly, "Only valid inside a definition."), Immediate: true) { CompileOnly = true };

    private static Word Compiling(Action<State> action) =>
        Compiling(state => { action(state); return Result.Ok; });

    private static Word Resolving(Func<State, Word, Result> action) => Take((state, token) =>
        state.TryGetWord(token, out var word) ? action(state, word) : Errors.Token());

    private static Word Defining(Func<State, string, Result> define) => new(state =>
        ReadName(state, out var name) is Error error ? error : define(state, name));

    private static Word Defining(Action<State, string> define) =>
        Defining((state, name) => { define(state, name); return Result.Ok; });

    private static Result Perform(State state, Instruction instruction) {
        if (!state.IsCompiling) {
            return instruction(state);
        }

        state.Compile(instruction);
        return Result.Ok;
    }

    private static Result Find(State state, Func<Word, Result> use) {
        var name = state.Tokens.Next();
        if (name.IsEmpty) {
            return Errors.Name();
        }

        return state.TryFind(name, out var word) ? use(word) : Errors.Unknown(name);
    }

    private static Result ReadName(State state, out string name) {
        name = "";

        var token = state.Tokens.Next();
        if (token.IsEmpty) {
            return Errors.Name();
        }

        name = token.ToString();

        if (Dictionary.TryGetValue(name, out var word) && word.Immediate) {
            return new Error(Errors.Protected, $"Cannot redefine {word.Name}.");
        }

        return Result.Ok;
    }

    private static string ReadText(State state, long address, int length) {
        var text = new StringBuilder(length);
        Span<char> buffer = stackalloc char[2];

        foreach (var code in state.Memory.Span(address, length)) {
            var rune = IsCharacter(code) ? new Rune((int)code) : Rune.ReplacementChar;
            text.Append(buffer[..rune.EncodeToUtf16(buffer)]);
        }

        return text.ToString();
    }

    private static int Append(State state, ReadOnlySpan<char> text) {
        var start = state.Memory.Here;
        foreach (var rune in text.EnumerateRunes()) {
            state.Memory.Add(rune.Value);
        }

        return state.Memory.Here - start;
    }

    private static bool TryPlace(State state, long address, int capacity, ReadOnlySpan<char> text, out int length) {
        length = 0;

        foreach (var rune in text.EnumerateRunes()) {
            if (length == capacity) {
                return false;
            }

            state.Memory[address + length++] = rune.Value;
        }

        return true;
    }

    private static Error DivisionByZero() =>
        new(Errors.DivisionByZero, "Division by zero.");

    private static bool IsCharacter(long value) =>
        value is >= 0 and <= 0x10FFFF && Rune.IsValid((int)value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long Flag(bool value) =>
        value ? -1 : 0;

    private static long Quotient(long a, long b) =>
        b == -1 ? -a : a / b;

    private static long Remainder(long a, long b) =>
        b == -1 ? 0 : a % b;

    private static bool TryGetRadix(State state, out int radix) =>
        (radix = state.Radix) > 0;

    private static UInt128 DoubleCell(long low, long high) =>
        ((UInt128)(ulong)high << 64) | (ulong)low;

    private static void PushDoubleCell(Stack<long> s, UInt128 value) =>
        s.Push((long)(ulong)value, (long)(ulong)(value >> 64));

    private static void PushDoubleCell(Stack<long> s, Int128 value) =>
        PushDoubleCell(s, (UInt128)value);

    private static bool TryPopRegion(State state, out long address, out int length) {
        var size = state.Stack.Pop();
        address = state.Stack.Pop();
        length = (int)size;
        return state.Memory.Contains(address, size);
    }

    public static void Push<T>(this Stack<T> s, params ReadOnlySpan<T> values) {
        foreach (var value in values) {
            s.Push(value);
        }
    }

    private static long PeekAt(this Stack<long> s, int depth) {
        foreach (var value in s) {
            if (depth-- == 0) {
                return value;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(depth));
    }
}
