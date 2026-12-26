using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;

namespace Forth;

internal static partial class Words {
    public const string Site = "https://ian.wold.guru/Forth/";

    public static readonly (string Alias, string Name)[] Aliases = [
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
        ("XEMIT", "EMIT"),
        ("XKEY", "KEY"),
        ("XKEY?", "KEY?"),
    ];

    public static readonly WordSet[] BuiltInSets = Sets();

    private static readonly HashSet<string> StandardAliases = ["XEMIT", "XKEY", "XKEY?"];

    public static readonly Dictionary<string, Dictionary<string, Word>> Lists = Combine(BuiltInSets);

    public static readonly Dictionary<string, Word> Dictionary = Lists["FORTH"];

    private static WordSet[] Sets() => [
        StackWords(),
        ArithmeticWords(),
        MemoryWords(),
        OutputWords(),
        CompilerWords(),
        SourceWords(),
        StringWords(),
        DoubleWords(),
        FloatWords(),
        StructureWords(),
        InterfaceWords(),
        WordListWords(),
        ToolWords(),
        FileWords(),
        DirectoryWords(),
        FileSystemWords(),
        BlockWords(),
        KeyboardWords(),
        TerminalWords(),
        SystemWords(),
        OptionWords(),
        LoggingWords(),
        ProjectWords(),
        TaskWords(),
        TextWords(),
        RegexWords(),
        ScannerWords(),
        TemplateWords(),
        CollectionWords(),
        StatisticWords(),
        BigWords(),
        RandomWords(),
        DateWords(),
        JsonWords(),
        XmlWords(),
        FormatWords(),
        HashWords(),
        CompressionWords(),
        TestingWords(),
        CLibraryWords(),
        NetWords(),
        SqlWords(),
        PictureWords(),
    ];

    public static bool TryGetBuiltIn(string name, [MaybeNullWhen(false)] out Word word, out string list) {
        foreach (var (key, words) in Lists) {
            if (words.TryGetValue(name, out word)) {
                list = key;
                return true;
            }
        }

        word = null;
        list = "";

        return false;
    }

    public static string? Whereabouts(string name) =>
        TryGetBuiltIn(name, out var word, out var list)
            ? $"{word.Name} is in the {list} word list, so ALSO {list} first."
            : FirstParty.TryGetWord(name, out word, out var package)
                ? FirstParty.Needed(word.Name, package)
                : null;

    public static (string Heading, string Page)? Reference(string name, string list) {
        var original = Aliases.FirstOrDefault(alias => alias.Alias.Equals(name, StringComparison.OrdinalIgnoreCase)).Name ?? name;

        foreach (var set in BuiltInSets) {
            foreach (var word in set.Words) {
                if (word.Name.Equals(original, StringComparison.OrdinalIgnoreCase) && (set.List is { } named && !named.Equals(word.Name, StringComparison.OrdinalIgnoreCase) ? named : "FORTH").Equals(list, StringComparison.OrdinalIgnoreCase)) {
                    return (set.Heading, Address(set.Heading, name));
                }
            }
        }

        return null;
    }

    public static string Page(string heading) =>
        $"reference-{heading.ToLowerInvariant().Replace(' ', '-')}";

    public static string Address(string heading, string name) =>
        $"{Site}{Page(heading)}.html#{Uri.EscapeDataString(name)}";

    private static Dictionary<string, Dictionary<string, Word>> Combine(WordSet[] sets) {
        var forth = new Dictionary<string, Word>(512, StringComparer.OrdinalIgnoreCase);
        var lists = new Dictionary<string, Dictionary<string, Word>>(StringComparer.OrdinalIgnoreCase) { ["FORTH"] = forth };

        foreach (var set in sets) {
            foreach (var word in set.Words) {
                if (set.List is { } list && !list.Equals(word.Name, StringComparison.OrdinalIgnoreCase)) {
                    if (!lists.TryGetValue(list, out var words)) {
                        lists[list] = words = [with(StringComparer.OrdinalIgnoreCase)];
                    }

                    words.Add(word.Name, word);
                }
                else {
                    forth.Add(word.Name, word);
                }
            }
        }

        foreach (var (alias, name) in Aliases) {
            var target = forth[name];

            forth.Add(alias, target with {
                Name = alias,
                Source = $"SYNONYM {alias} {name}",
                Description = StandardAliases.Contains(alias) ? target.Description : Unstandard(target.Description, $"{alias} isn't part of the Forth 2012 standard, so other Forths may not have it."),
            });
        }

        return lists;

        static string Unstandard(string description, string sentence) {
            var also = description.LastIndexOf("\nSee also:", StringComparison.Ordinal);

            return also < 0 ? $"{description.TrimEnd()}\n\n{sentence}" : $"{description[..also].TrimEnd()}\n\n{sentence}\n\n{description[(also + 1)..]}";
        }
    }

    public static Result Run(Word[] code, int ip, State state) {
        if (++state.Depth > State.ShallowDepth && !RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            state.Depth--;
            return Errors.Overflow();
        }

        while ((uint)ip < (uint)code.Length) {
            var word = code[ip++];
            var result = word is Branch branch ? Follow(branch, state, ref ip) : word.Action(state);

            if (!ReferenceEquals(result.Value, Ok.Instance)) {
                return Failed(state, result, code, word, ip);
            }
        }

        if (--state.Depth < state.CaughtDepth) {
            state.Forget(state.Depth + 1);
        }

        return Result.Ok;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Result Failed(State state, Result result, Word[] code, Word word, int ip) {
        if (--state.Depth < state.CaughtDepth) {
            state.Forget(state.Depth + 1);
        }

        if (result is not Error error) {
            return result;
        }

        if (word is Branch) {
            for (var i = 0; i < code.Length; i++) {
                if (ReferenceEquals(code[i], word)) {
                    return error.Within(code, i);
                }
            }
        }

        return error.Within(code, ip - 1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Result Follow(Branch branch, State state, ref int ip) {
        var stateStack = state.Stack;
        var loops = state.Loops;

        switch (branch.Kind) {
            case Jump.Always:
                ip = branch.Target;
                break;

            case Jump.Unless:
                if (stateStack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (stateStack.Pop() == 0) {
                    ip = branch.Target;
                }

                break;

            case Jump.Of:
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var candidate = stateStack.Pop();

                if (stateStack.Peek() != candidate) {
                    ip = branch.Target;
                }
                else {
                    stateStack.Pop();
                }

                break;

            case Jump.QuestionDo:
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var index = stateStack.Pop();
                var limit = stateStack.Pop();

                if (index == limit) {
                    ip = branch.Target;
                }
                else {
                    loops.Push(index, limit);
                }

                break;

            case Jump.Loop: {
                if (loops.Count < 1) {
                    return Errors.Thrown(Errors.LoopUnavailable);
                }

                ref var frame = ref loops.Top;

                if (++frame.Index != frame.Limit) {
                    ip = branch.Target;
                }
                else {
                    loops.Count--;
                }

                break;
            }

            case Jump.PlusLoop: {
                if (stateStack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (loops.Count < 1) {
                    return Errors.Thrown(Errors.LoopUnavailable);
                }

                var step = stateStack.Pop();
                ref var frame = ref loops.Top;
                var offset = frame.Index - frame.Limit;
                frame.Index += step;

                if (((offset ^ (offset + step)) & (offset ^ step)) >= 0) {
                    ip = branch.Target;
                }
                else {
                    loops.Count--;
                }

                break;
            }

            case Jump.Leave:
                if (loops.Count < 1) {
                    return Errors.Thrown(Errors.LoopUnavailable);
                }

                loops.Count--;
                ip = branch.Target;
                break;
        }

        return state.Interrupted ? Interrupt(state) : Result.Ok;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Result Interrupt(State state) =>
        state.Scheduler.Check();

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

    private static Instruction Entry(Word[] code, int entry) => state => {
        var loops = state.Loops.Count;
        var frame = state.LocalBase;
        var top = state.LocalTop;

        state.LocalBase = top;

        var result = Run(code, entry, state);

        state.LocalBase = frame;
        state.LocalTop = top;

        if (result is Ok) {
            state.Loops.Count = loops;
        }

        return result;
    };

    private static Instruction Entry(State state, Definition definition, Body body) =>
        definition.Breaks && state.Debugger is { CanBreak: true } ? Stepper.Runner(body) : Entry(definition, body);

    private static Instruction Entry(Definition definition, Body body) => (definition.UsesLocals, definition.UsesLoops) switch {
        (true, true) => Entry(body.Code, 0),
        (true, false) => state => {
            var frame = state.LocalBase;
            var top = state.LocalTop;

            state.LocalBase = top;

            var result = Run(body.Code, 0, state);

            state.LocalBase = frame;
            state.LocalTop = top;

            return result;
        },
        (false, true) => state => {
            var loops = state.Loops.Count;
            var result = Run(body.Code, 0, state);

            if (result is Ok) {
                state.Loops.Count = loops;
            }

            return result;
        },
        _ => body.Run,
    };

    [Inline]
    private static Word Do(Action<Stack<long>> action) => new(state => {
        action(state.Stack);
        return Result.Ok;
    });

    private static Word Constant(long value) =>
        new(Literal(value)) { Effect = value == 0 ? Effect.Push : Effect.Nonzero };

    private static Word FloatConstant(double value) =>
        new(FloatLiteral(value)) { Effect = Effect.PushFloat };

    [Inline]
    private static Word Require(int depth, Action<Stack<long>> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < depth) {
            return Errors.Underflow(depth);
        }

        action(stateStack);

        return Result.Ok;
    });

    [Inline]
    private static Word Require(Func<Stack<long>, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 1 ? Errors.Underflow(1) : action(stateStack, stateStack.Pop());
    });

    [Inline]
    private static Word Require(Func<Stack<long>, long, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 2 ? Errors.Underflow(2) : action(stateStack, stateStack.Pop(), stateStack.Pop());
    });

    [Inline]
    private static Word Require(Func<Stack<long>, long, long, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 3 ? Errors.Underflow(3) : action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop());
    });

    [Inline]
    private static Word Require(Func<Stack<long>, long, long, long, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        return stateStack.Count < 4 ? Errors.Underflow(4) : action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop());
    });

    [Inline]
    private static Word Require(Action<Stack<long>, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        action(stateStack, stateStack.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word Require(Action<Stack<long>, long, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        action(stateStack, stateStack.Pop(), stateStack.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word Require(Action<Stack<long>, long, long, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word Require(Action<Stack<long>, long, long, long, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 4) {
            return Errors.Underflow(4);
        }

        action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word Require(Action<Stack<long>, long, long, long, long, long, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 6) {
            return Errors.Underflow(6);
        }

        action(stateStack, stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop(), stateStack.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word RequireFloats(int depth, Action<Stack<double>> action) => new(state => {
        var f = state.Floats;
        if (f.Count < depth) {
            return Errors.FloatsUnderflow(depth);
        }

        action(f);

        return Result.Ok;
    });

    [Inline]
    private static Word RequireFloats(Action<Stack<double>, double> action) => new(state => {
        var f = state.Floats;
        if (f.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        action(f, f.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word Write(Action<State> write) => new(state => {
        write(state);
        return Result.Ok;
    });

    [Inline]
    private static Word Take(Func<State, long, Result> action) => new(state =>
        state.Stack.Count < 1 ? Errors.Underflow(1) : action(state, state.Stack.Pop()));

    [Inline]
    private static Word Take(Action<State, long> action) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        action(state, state.Stack.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word TakeFloat(Func<State, double, Result> action) => new(state =>
        state.Floats.Count < 1 ? Errors.FloatsUnderflow(1) : action(state, state.Floats.Pop()));

    [Inline]
    private static Word TakeFloat(Action<State, double> action) => new(state => {
        if (state.Floats.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        action(state, state.Floats.Pop());

        return Result.Ok;
    });

    [Inline]
    private static Word Operator(Func<long, long> op) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        ref var a = ref stateStack[0];
        a = op(a);

        return Result.Ok;
    });

    [Inline]
    private static Word Operator(Func<long, long, long> op) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var b = stateStack.Pop();
        ref var a = ref stateStack[0];
        a = op(a, b);

        return Result.Ok;
    });

    [Inline]
    private static Word Dividing(Func<long, long, long> op) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var b = stateStack.Pop();
        var a = stateStack.Pop();

        if (b == 0) {
            return DivisionByZero();
        }

        stateStack.Push(op(a, b));
        return Result.Ok;
    });

    [Inline]
    private static Word Shift(Func<long, int, long> shift) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var n = stateStack.Pop();
        var a = stateStack.Pop();

        if (n is < 0 or > 63) {
            return Errors.Argument("Requires a shift from 0 to 63.");
        }

        stateStack.Push(shift(a, (int)n));
        return Result.Ok;
    });

    [Inline]
    private static Word Predicate(Func<long, bool> predicate) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        ref var a = ref stateStack[0];
        a = Flag(predicate(a));

        return Result.Ok;
    });

    [Inline]
    private static Word Predicate(Func<long, long, bool> predicate) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var b = stateStack.Pop();
        ref var a = ref stateStack[0];
        a = Flag(predicate(a, b));

        return Result.Ok;
    });

    [Inline]
    private static Word FloatOperator(Func<double, double> op) => new(state => {
        var f = state.Floats;
        if (f.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        ref var top = ref f[0];
        top = op(top);

        return Result.Ok;
    });

    [Inline]
    private static Word FloatOperator(Func<double, double, double> op) => new(state => {
        var f = state.Floats;
        if (f.Count < 2) {
            return Errors.FloatsUnderflow(2);
        }

        var b = f.Pop();
        ref var top = ref f[0];
        top = op(top, b);

        return Result.Ok;
    });

    [Inline]
    private static Word FloatPredicate(Func<double, bool> predicate) => new(state => {
        if (state.Floats.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        state.Stack.Push(Flag(predicate(state.Floats.Pop())));

        return Result.Ok;
    });

    [Inline]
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

    [Inline]
    private static Word Address(Action<State, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        var address = stateStack.Pop();

        if (!state.Memory.Contains(address)) {
            return Errors.Address();
        }

        action(state, address);

        return Result.Ok;
    });

    [Inline]
    private static Word Fetching(Func<State, long, long> fetch) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        ref var address = ref stateStack[0];

        if (!state.Memory.Contains(address)) {
            stateStack.Pop();
            return Errors.Address();
        }

        address = fetch(state, address);

        return Result.Ok;
    });

    [Inline]
    private static Word Address(Func<State, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        var address = stateStack.Pop();

        return state.Memory.Contains(address) ? action(state, address) : Errors.Address();
    });

    [Inline]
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

    [Inline]
    private static Word Cells(int count, Func<State, long, Result> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        var address = stateStack.Pop();
        return state.Memory.Contains(address, count) ? action(state, address) : Errors.Address();
    });

    [Inline]
    private static Word Region(Func<State, long, int, Result> action) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        return TryPopRegion(state, out var address, out var length) ? action(state, address, length) : Errors.Range();
    });

    [Inline]
    private static Word Region(Action<State, long, int> action) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        action(state, address, length);

        return Result.Ok;
    });

    [Inline]
    private static Word Regions(Func<State, long, int, long, int, Result> action) => new(state => {
        if (state.Stack.Count < 4) {
            return Errors.Underflow(4);
        }

        var secondValid = TryPopRegion(state, out var second, out var secondLength);
        var firstValid = TryPopRegion(state, out var first, out var firstLength);

        return firstValid && secondValid ? action(state, first, firstLength, second, secondLength) : Errors.Range();
    });

    [Inline]
    private static Word Text(Func<State, string, Result> action) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        return TryPopRegion(state, out var address, out var length) ? action(state, ReadText(state, address, length).ToString()) : Errors.Range();
    });

    [Inline]
    private static Word Delimited(Func<State, char, Result> action) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var delimiter = state.Stack.Pop();

        return IsCharacter(delimiter) && delimiter <= char.MaxValue ? action(state, (char)delimiter) : Errors.Argument("Requires a valid delimiter.");
    });

    private static Word Immediate(Instruction action) =>
        new(action, Immediate: true);

    private static Word Immediate(Action<State> action) =>
        Immediate(state => { action(state); return Result.Ok; });

    private static Word Compiling(Instruction action) =>
        new(state => state.IsCompiling ? action(state) : new Error(Errors.CompileOnly, "Only valid inside a definition."), Immediate: true) { CompileOnly = true };

    private static Word Compiling(Action<State> action) => new(state => {
        if (!state.IsCompiling) {
            return new Error(Errors.CompileOnly, "Only valid inside a definition.");
        }

        action(state);

        return Result.Ok;
    }, Immediate: true) { CompileOnly = true };

    [Inline]
    private static Word Running(Func<State, Word, Result> action) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        return state.TryGetWord(state.Stack.Pop(), out var word) ? action(state, word) : Errors.Token();
    });

    [Inline]
    private static Word Resolving(Func<State, Word, Result> action) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        return !state.TryGetWord(state.Stack.Pop(), out var word)
            ? Errors.Token()
            : word is Forgotten forgotten
                ? forgotten.Fail()
                : action(state, word);
    });

    private static Word Defining(Func<State, string, Result> define) => new(state =>
        ReadName(state, out var name) is Error error ? error : define(state, name));

    private static Word Defining(Action<State, string> define) => new(state => {
        if (ReadName(state, out var name) is Error error) {
            return error;
        }

        define(state, name);

        return Result.Ok;
    });

    private static Result Perform(State state, Instruction instruction, Effect effect) {
        if (!state.IsCompiling) {
            return instruction(state);
        }

        state.Compile(instruction, effect);
        return Result.Ok;
    }

    private static Result Perform(State state, Word word, Instruction instruction, Effect effect) {
        if (!state.IsCompiling) {
            return instruction(state);
        }

        state.Compile(new Reference(word, instruction, effect));
        
        return Result.Ok;
    }

    private static Result Find(State state, Func<Word, Result> use, bool builtIn = false) {
        var name = state.Tokens.Next();
        if (name.IsEmpty) {
            return Errors.Name();
        }

        return state.TryFind(name, out var word) || builtIn && (TryGetBuiltIn(name.ToString(), out word, out _) || FirstParty.TryGetWord(name.ToString(), out word, out _)) ? use(word) : Errors.Unknown(name);
    }

    private static Word Packaging(bool keep, Action<State, WordList> action) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var tag = keep ? state.Stack.Peek() : state.Stack.Pop();

        if (!state.TryGetWordList(tag, out var list) || list.Parent is null) {
            return Errors.Argument("Requires a tag that PACKAGE left.");
        }

        action(state, list);

        return Result.Ok;
    });

    private static WordList Parent(State state, WordList list) =>
        state.WordLists.Contains(list.Parent!) ? list.Parent! : state.Forth;

    private static Result Replace(State state, WordList list) {
        if (state.Order.Count == 0) {
            return new Error(Errors.OrderUnderflow, "The search order is empty.");
        }

        state.SetOrder([list, .. state.Order.Skip(1)]);
        
        return Result.Ok;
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

    private static Result Allocated(State state, ReadOnlySpan<char> text) {
        var length = 0L;

        foreach (var _ in text.EnumerateRunes()) {
            length++;
        }

        if (length > Memory.Limit) {
            return Errors.TooLong();
        }

        if (!state.Memory.TryHand(length, out var address)) {
            return Errors.Thrown(-59);
        }

        state.Memory.Store(address, text);
        state.Stack.Push(address, length);

        return Result.Ok;
    }

    private static ReadOnlySpan<char> ReadText(State state, long address, int length) {
        var text = state.Scratch(length * 2);
        var count = 0;

        foreach (var code in state.Memory.Span(address, length)) {
            if ((ulong)code < 0xD800) {
                text[count++] = (char)code;
            }
            else {
                var rune = IsCharacter(code) ? new Rune((int)code) : Rune.ReplacementChar;
                count += rune.EncodeToUtf16(text[count..]);
            }
        }

        return text[..count];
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

    private static void PushDoubleCell(Stack<long> s, UInt128 value) {
        s.Push((long)(ulong)value);
        s.Push((long)(ulong)(value >> 64));
    }

    private static void PushDoubleCell(Stack<long> s, Int128 value) =>
        PushDoubleCell(s, (UInt128)value);

    private static bool TryPopRegion(State state, out long address, out int length) {
        var size = state.Stack.Pop();
        address = state.Stack.Pop();
        length = (int)size;
        return state.Memory.Contains(address, size);
    }

    public static void Push<T>(this Stack<T> s, params ReadOnlySpan<T> values) where T : struct {
        foreach (var value in values) {
            s.Push(value);
        }
    }
}
