using System.Collections.Frozen;
using System.Runtime.InteropServices;
using System.Text;

namespace Forth;

public static class Words {
    public static readonly FrozenDictionary<string, Word> Dictionary = new Dictionary<string, Word>(StringComparer.OrdinalIgnoreCase) {
        // Stack
        ["DROP"] = Require((s, _) => { }),
        ["DUP"] = Require((s, d) => s.Push(d, d)),
        ["?DUP"] = Require((s, d) => {
            s.Push(d);
            if (d != 0) {
                s.Push(d);
            }
        }),
        ["SWAP"] = Require((s, b, a) => s.Push(b, a)),
        ["OVER"] = Require((s, b, a) => s.Push(a, b, a)),
        ["ROT"] = Require((s, c, b, a) => s.Push(b, c, a)),
        ["-ROT"] = Require((s, c, b, a) => s.Push(c, a, b)),
        ["NIP"] = Require((s, b, _) => s.Push(b)),
        ["TUCK"] = Require((s, b, a) => s.Push(b, a, b)),
        ["2DROP"] = Require((s, _, _) => { }),
        ["2DUP"] = Require((s, b, a) => s.Push(a, b, a, b)),
        ["2SWAP"] = Require((s, d, c, b, a) => s.Push(c, d, a, b)),
        ["2OVER"] = Require((s, d, c, b, a) => s.Push(a, b, c, d, a, b)),

        ["PICK"] = Require((s, n) => {
            if (!IsInteger(n) || n < 0) {
                return new Error("Requires a non-negative integer.");
            }

            if (n >= s.Count) {
                return new Error("Not enough values on the stack.");
            }

            s.Push(s.PeekAt((int)n));
            return Result.Ok;
        }),

        ["ROLL"] = Require((s, d) => {
            var depth = (int)d;

            if (!IsInteger(depth) || depth < 0) {
                return new Error("Requires a non-negative integer.");
            }

            if (depth >= s.Count) {
                return new Error("Not enough values on the stack.");
            }

            Span<double> above = depth <= 64 ? stackalloc double[depth] : new double[depth];
            for (var i = 0; i < depth; i++) {
                above[i] = s.Pop();
            }

            var target = s.Pop();
            for (var i = depth - 1; i >= 0; i--) {
                s.Push(above[i]);
            }

            s.Push(target);
            return Result.Ok;
        }),

        ["DEPTH"] = Do(s => s.Push(s.Count)),

        ["CLEAR"] = Do(s => s.Clear()),

        // Output
        ["."] = Write((state, i) => state.Output.Write($"{i} ")),

        [".S"] = Write(state => state.Output.WriteLine($"<{state.Stack.Count}> {string.Join(" ", state.Stack.Reverse())}")),

        ["CR"] = Write(state => state.Output.WriteLine()),
        ["SPACE"] = Write(state => state.Output.Write(" ")),

        ["SPACES"] = Write((state, n) => {
            if (!IsInteger(n)) {
                return new Error("Requires an integer.");
            }

            for (var i = 0.0; i < n; i++) {
                state.Output.Write(" ");
            }

            return Result.Ok;
        }),

        ["EMIT"] = Write((state, c) => {
            if (!IsInteger(c) || c < 0 || c > 0x10FFFF || !Rune.IsValid((int)c)) {
                return new Error("Requires a valid character code.");
            }

            Span<char> buffer = stackalloc char[2];
            state.Output.Write(buffer[..new Rune((int)c).EncodeToUtf16(buffer)]);
            return Result.Ok;
        }),

        [".\""] = Immediate(state => {
            var text = state.Tokens.ReadUntil('"', out _);

            if (state.IsCompiling) {
                state.Compile(Print(text.ToString()));
            }
            else {
                state.Output.Write(text);
            }
        }),

        // Constants
        ["TRUE"] = Constant(Flag(true)),
        ["FALSE"] = Constant(Flag(false)),
        ["PI"] = Constant(Math.PI),
        ["E"] = Constant(Math.E),

        // Arithmetic
        ["+"] = Operator((a, b) => a + b),
        ["-"] = Operator((a, b) => a - b),
        ["*"] = Operator((a, b) => a * b),
        ["/"] = Operator((a, b) => a / b, (a, b) => b == 0, "Division by zero."),
        ["MOD"] = Operator((a, b) => a % b, (a, b) => b == 0, "Division by zero."),

        ["1+"] = Operator(a => a + 1),
        ["1-"] = Operator(a => a - 1),
        ["2*"] = Operator(a => a * 2),
        ["2/"] = Operator(a => a / 2),
        ["NEGATE"] = Operator(a => -a),
        ["ABS"] = Operator(Math.Abs),
        ["MIN"] = Operator(Math.Min),
        ["MAX"] = Operator(Math.Max),

        ["/MOD"] = Require((s, b, a) => {
            if (b == 0) {
                return new Error("Division by zero.");
            }

            s.Push(a % b, Math.Truncate(a / b));
            return Result.Ok;
        }),

        ["*/"] = Require((s, c, b, a) => {
            if (c == 0) {
                return new Error("Division by zero.");
            }

            s.Push(a * b / c);
            return Result.Ok;
        }),

        ["*/MOD"] = Require((s, c, b, a) => {
            if (c == 0) {
                return new Error("Division by zero.");
            }

            var product = a * b;
            s.Push(product % c, Math.Truncate(product / c));
            return Result.Ok;
        }),

        // Comparison
        ["="] = Predicate((a, b) => a == b),
        ["<>"] = Predicate((a, b) => a != b),
        ["<"] = Predicate((a, b) => a < b),
        [">"] = Predicate((a, b) => a > b),
        ["<="] = Predicate((a, b) => a <= b),
        [">="] = Predicate((a, b) => a >= b),
        ["0="] = Predicate(a => a == 0),
        ["0<>"] = Predicate(a => a != 0),
        ["0<"] = Predicate(a => a < 0),
        ["0>"] = Predicate(a => a > 0),

        // Logic
        ["NOT"] = Predicate(a => a == 0),
        ["AND"] = Bitwise((a, b) => a & b),
        ["OR"] = Bitwise((a, b) => a | b),
        ["XOR"] = Bitwise((a, b) => a ^ b),

        // Math
        ["SQRT"] = Operator(Math.Sqrt, a => a < 0, "Requires a non-negative value."),
        ["POW"] = Operator(Math.Pow),
        ["HYPOT"] = Operator(double.Hypot),
        ["SIN"] = Operator(Math.Sin),
        ["COS"] = Operator(Math.Cos),
        ["TAN"] = Operator(Math.Tan),
        ["ASIN"] = Operator(Math.Asin, a => a < -1 || a > 1, "Requires a value in [-1, 1]."),
        ["ACOS"] = Operator(Math.Acos, a => a < -1 || a > 1, "Requires a value in [-1, 1]."),
        ["ATAN"] = Operator(Math.Atan),
        ["ATAN2"] = Operator(Math.Atan2),
        ["SINH"] = Operator(Math.Sinh),
        ["COSH"] = Operator(Math.Cosh),
        ["TANH"] = Operator(Math.Tanh),
        ["FLOOR"] = Operator(Math.Floor),
        ["CEIL"] = Operator(Math.Ceiling),
        ["ROUND"] = Operator(Math.Round),
        ["TRUNC"] = Operator(Math.Truncate),
        ["SIGN"] = Operator(a => double.IsNaN(a) ? double.NaN : Math.Sign(a)),
        ["EXP"] = Operator(Math.Exp),
        ["LN"] = Operator(Math.Log, a => a <= 0, "Requires a positive value."),
        ["LOG"] = Operator(Math.Log10, a => a <= 0, "Requires a positive value."),

        // Utilities
        ["CLAMP"] = Require((s, max, min, x) => {
            if (min > max) {
                return new Error("Requires min <= max.");
            }

            s.Push(Math.Clamp(x, min, max));
            return Result.Ok;
        }),

        ["WITHIN"] = Require((s, high, low, x) => s.Push(Flag(x >= low && x < high))),

        // Memory
        ["@"] = Address((state, address) => state.Stack.Push(state.Memory[address])),
        ["!"] = Address((state, address, value) => state.Memory[address] = value),
        ["+!"] = Address((state, address, value) => state.Memory[address] += value),
        ["?"] = Address((state, address) => state.Output.Write($"{state.Memory[address]} ")),

        // Definitions
        [":"] = Defining((state, name) => state.Blocks.Push(new Definition(name))),

        [";"] = Compiling(state => {
            if (state.Blocks.Peek() is not Definition definition) {
                return new Error($"Unclosed {state.Blocks.Peek().Opener}.");
            }

            state.Blocks.Pop();
            state.Define(definition.Name, new(Subroutine(definition.Code)));
            return Result.Ok;
        }),

        ["VARIABLE"] = Defining((state, name) => {
            state.Define(name, Constant(state.Memory.Count));
            state.Memory.Add(0);
        }),

        ["CONSTANT"] = Defining((state, name) => {
            if (state.Stack.Count < 1) {
                return new Error("Requires 1 value on the stack.");
            }

            state.Define(name, Constant(state.Stack.Pop()));
            return Result.Ok;
        }),

        // Control flow
        ["IF"] = Opening("IF"),
        ["ELSE"] = Opening("ELSE", after: "IF"),

        ["THEN"] = Compiling(state => {
            if (state.TryClose("ELSE", out var otherwise)) {
                state.Compile(If(state.Blocks.Pop().Code, otherwise.Code));
                return Result.Ok;
            }

            if (state.TryClose("IF", out var then)) {
                state.Compile(If(then.Code, []));
                return Result.Ok;
            }

            return new Error("THEN without IF.");
        }),

        ["BEGIN"] = Opening("BEGIN"),
        ["UNTIL"] = Closing("UNTIL", "BEGIN", (_, body) => state => {
            do {
                var result = Run(body, state);
                if (result is not Ok) {
                    return result;
                }

                if (state.Stack.Count < 1) {
                    return new Error("UNTIL: Requires 1 value on the stack.");
                }
            } while (state.Stack.Pop() == 0);

            return Result.Ok;
        }),
        ["WHILE"] = Opening("WHILE", after: "BEGIN"),
        ["REPEAT"] = Closing("REPEAT", "WHILE", (initialState, body) => {
            var condition = initialState.Blocks.Pop().Code;

            return state => {
                while (true) {
                    var tested = Run(condition, state);
                    if (tested is not Ok) {
                        return tested;
                    }

                    if (state.Stack.Count < 1) {
                        return new Error("WHILE: Requires 1 value on the stack.");
                    }

                    if (state.Stack.Pop() == 0) {
                        return Result.Ok;
                    }

                    var result = Run(body, state);
                    if (result is not Ok) {
                        return result;
                    }
                }
            };
        }),

        ["DO"] = Opening("DO"),
        ["?DO"] = Opening("?DO"),
        ["LOOP"] = Looping("LOOP", stepped: false),
        ["+LOOP"] = Looping("+LOOP", stepped: true),
        ["LEAVE"] = InLoop(1, _ => Result.Leave),
        ["I"] = LoopIndex(1),
        ["J"] = LoopIndex(2),

        ["RECURSE"] = Compiling(state => {
            var definition = state.Blocks.OfType<Definition>().Single();
            state.Compile(Subroutine(definition.Code));
        }),

        ["EXIT"] = Compiling(state => state.Compile(_ => Result.Exit)),

        // Comments
        ["("] = Immediate(state => state.SkipComment()),
        ["\\"] = Immediate(state => state.Tokens.SkipLine()),

        // System
        ["PAGE"] = Write(state => state.Output.Clear()),
        ["BYE"] = new(_ => Result.Bye),
        ["WORDS"] = new(state => {
            if (Dictionary is not null) {
                var names = state.Definitions.Keys
                    .Concat(Dictionary.Keys)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Order(StringComparer.OrdinalIgnoreCase);

                state.Output.WriteLine(string.Join(" ", names));
            }

            return Result.Ok;
        }),
    }.ToFrozenDictionary(entry => entry.Key, entry => entry.Value with { Name = entry.Key }, StringComparer.OrdinalIgnoreCase);

    private static Word Do(Action<Stack<double>> action) => new(state => {
        action(state.Stack);
        return Result.Ok;
    });

    private static Word Constant(double value) =>
        Do(s => s.Push(value));

    private static Word Require(Func<Stack<double>, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 1 ? new Error("Requires 1 value on the stack.") : action(s, s.Pop());
    });

    private static Word Require(Func<Stack<double>, double, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 2 ? new Error("Requires 2 values on the stack.") : action(s, s.Pop(), s.Pop());
    });

    private static Word Require(Func<Stack<double>, double, double, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 3 ? new Error("Requires 3 values on the stack.") : action(s, s.Pop(), s.Pop(), s.Pop());
    });

    private static Word Require(Func<Stack<double>, double, double, double, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 4 ? new Error("Requires 4 values on the stack.") : action(s, s.Pop(), s.Pop(), s.Pop(), s.Pop());
    });

    private static Word Require(Action<Stack<double>, double> action) =>
        Require((s, a) => { action(s, a); return Result.Ok; });

    private static Word Require(Action<Stack<double>, double, double> action) =>
        Require((s, a, b) => { action(s, a, b); return Result.Ok; });

    private static Word Require(Action<Stack<double>, double, double, double> action) =>
        Require((s, a, b, c) => { action(s, a, b, c); return Result.Ok; });

    private static Word Require(Action<Stack<double>, double, double, double, double> action) =>
        Require((s, a, b, c, d) => { action(s, a, b, c, d); return Result.Ok; });

    private static Word Write(Action<State> write) => new(state => {
        write(state);
        return Result.Ok;
    });

    private static Word Write(Func<State, double, Result> write) => new(state =>
        state.Stack.Count < 1 ? new Error("Requires 1 value on the stack.") : write(state, state.Stack.Pop()));

    private static Word Write(Action<State, double> write) =>
        Write((state, value) => { write(state, value); return Result.Ok; });

    private static Word Operator(Func<double, double> op, Func<double, bool>? validate = null, string error = "Error!") =>
        Require((s, a) => {
            if (validate?.Invoke(a) ?? false) {
                return new Error(error);
            }

            s.Push(op(a));
            return Result.Ok;
        });

    private static Word Operator(Func<double, double, double> op, Func<double, double, bool>? validate = null, string error = "Error!") =>
        Require((s, b, a) => {
            if (validate?.Invoke(a, b) ?? false) {
                return new Error(error);
            }

            s.Push(op(a, b));
            return Result.Ok;
        });

    private static Word Bitwise(Func<long, long, long> op) =>
        Operator((a, b) => op((long)a, (long)b), (a, b) => !IsInteger(a) || !IsInteger(b), "Requires integer values.");

    private static Word Predicate(Func<double, bool> predicate) =>
        Require((s, a) => s.Push(Flag(predicate(a))));

    private static Word Predicate(Func<double, double, bool> predicate) =>
        Require((s, b, a) => s.Push(Flag(predicate(a, b))));

    private static Word Address(Action<State, int> action) => new(state => {
        var s = state.Stack;
        if (s.Count < 1) {
            return new Error("Requires 1 value on the stack.");
        }

        if (!TryGetAddress(state, s.Pop(), out var address)) {
            return new Error("Invalid address.");
        }

        action(state, address);
        return Result.Ok;
    });

    private static Word Address(Action<State, int, double> action) => new(state => {
        var s = state.Stack;
        if (s.Count < 2) {
            return new Error("Requires 2 values on the stack.");
        }

        var target = s.Pop();
        var value = s.Pop();

        if (!TryGetAddress(state, target, out var address)) {
            return new Error("Invalid address.");
        }

        action(state, address, value);
        return Result.Ok;
    });

    private static Word Immediate(Func<State, Result> action) => new(action, Immediate: true);

    private static Word Immediate(Action<State> action) =>
        Immediate(state => { action(state); return Result.Ok; });

    private static Word Compiling(Func<State, Result> action) =>
        Immediate(state => state.IsCompiling ? action(state) : new Error("Only valid inside a definition."));

    private static Word Compiling(Action<State> action) =>
        Compiling(state => { action(state); return Result.Ok; });

    private static Word Opening(string opener, string? after = null) => Compiling(state => {
        if (after is not null && state.Blocks.Peek().Opener != after) {
            return new Error($"{opener} without {after}.");
        }

        state.Blocks.Push(new(opener));
        return Result.Ok;
    });

    private static Word Closing(string closer, string opener, Func<State, List<Instruction>, Instruction> close) => Compiling(state => {
        if (!state.TryClose(opener, out var block)) {
            return new Error($"{closer} without {opener}.");
        }

        state.Compile(close(state, block.Code));
        return Result.Ok;
    });

    private static Word Looping(string closer, bool stepped) => Compiling(state => {
        if (!state.TryClose("DO", out var block) && !state.TryClose("?DO", out block)) {
            return new Error($"{closer} without DO.");
        }

        state.Compile(Loop(block.Opener, block.Code, stepped));
        return Result.Ok;
    });

    private static Word InLoop(int depth, Instruction instruction) => Compiling(state => {
        if (state.Blocks.Count(block => block.Opener is "DO" or "?DO") < depth) {
            return new Error(depth == 1 ? "Only valid inside DO ... LOOP." : "Only valid inside nested DO ... LOOPs.");
        }

        state.Compile(instruction);
        return Result.Ok;
    });

    private static Word LoopIndex(int depth) => InLoop(depth, state => {
        state.Stack.Push(state.Loops[^depth]);
        return Result.Ok;
    });

    private static Word Defining(Func<State, string, Result> define) => Immediate(state => {
        if (state.IsCompiling) {
            return new Error("Cannot be used inside a definition.");
        }

        if (ReadName(state, out var name) is Error error) {
            return error;
        }

        return define(state, name);
    });

    private static Word Defining(Action<State, string> define) =>
        Defining((state, name) => { define(state, name); return Result.Ok; });

    private static Result Run(List<Instruction> body, State state) {
        foreach (var instruction in CollectionsMarshal.AsSpan(body)) {
            var result = instruction(state);
            if (result is not Ok) {
                return result;
            }
        }

        return Result.Ok;
    }

    private static Instruction Subroutine(List<Instruction> body) => state =>
        Run(body, state) switch {
            Exit => Result.Ok,
            var result => result,
        };

    private static Instruction Print(string text) => state => {
        state.Output.Write(text);
        return Result.Ok;
    };

    private static Instruction If(List<Instruction> then, List<Instruction> otherwise) => state =>
        state.Stack.Count < 1 ? new Error("IF: Requires 1 value on the stack.") : Run(state.Stack.Pop() != 0 ? then : otherwise, state);

    private static Instruction Loop(string opener, List<Instruction> body, bool stepped) {
        var skipWhenEqual = opener == "?DO";

        return state => {
            var stack = state.Stack;
            if (stack.Count < 2) {
                return new Error($"{opener}: Requires 2 values on the stack.");
            }

            var index = stack.Pop();
            var limit = stack.Pop();

            if (skipWhenEqual && index == limit) {
                return Result.Ok;
            }

            var loops = state.Loops;
            var depth = loops.Count;
            loops.Add(index);

            try {
                while (true) {
                    var result = Run(body, state);
                    if (result is not Ok) {
                        return result is Leave ? Result.Ok : result;
                    }

                    var step = 1.0;
                    if (stepped) {
                        if (stack.Count < 1) {
                            return new Error("+LOOP: Requires 1 value on the stack.");
                        }

                        step = stack.Pop();
                    }

                    index += step;
                    if (step >= 0 ? index >= limit : index < limit) {
                        return Result.Ok;
                    }

                    loops[depth] = index;
                }
            }
            finally {
                loops.RemoveAt(depth);
            }
        };
    }

    private static Result ReadName(State state, out string name) {
        name = "";

        var token = state.Tokens.Next();
        if (token.IsEmpty) {
            return new Error("Requires a name.");
        }

        if (double.TryParse(token, out _)) {
            return new Error("Names cannot be numbers.");
        }

        name = token.ToString();

        if (Dictionary.TryGetValue(name, out var word) && word.Immediate) {
            return new Error($"Cannot redefine {word.Name}.");
        }

        return Result.Ok;
    }

    private static double Flag(bool value) =>
        value ? -1 : 0;

    private static bool IsInteger(double value) =>
        double.IsInteger(value) && value >= long.MinValue && value < -(double)long.MinValue;

    private static bool TryGetAddress(State state, double value, out int address) {
        address = (int)value;
        return double.IsInteger(value) && value >= 0 && value < state.Memory.Count;
    }

    private static void Push(this Stack<double> s, params ReadOnlySpan<double> values) {
        foreach (var value in values) {
            s.Push(value);
        }
    }

    private static double PeekAt(this Stack<double> s, int depth) {
        foreach (var value in s) {
            if (depth-- == 0) {
                return value;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(depth));
    }
}
