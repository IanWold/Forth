using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Forth;

public static class Words {
    public static readonly FrozenDictionary<string, Func<Stack<double>, string?>> Dictionary = new Dictionary<string, Func<Stack<double>, string?>> {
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
                return "Requires a non-negative integer.";
            }

            if (n >= s.Count) {
                return "Not enough values on the stack.";
            }

            s.Push(s.PeekAt((int)n));
            return null;
        }),

        ["ROLL"] = Require((s, n) => {
            if (!IsInteger(n) || n < 0) {
                return "Requires a non-negative integer.";
            }

            if (n >= s.Count) {
                return "Not enough values on the stack.";
            }

            s.Roll((int)n);
            return null;
        }),

        ["DEPTH"] = Do(s => s.Push(s.Count)),

        ["CLEAR"] = Do(s => s.Clear()),

        // Output
        ["."] = Require((s, i) => Output.Write($"{i} ")),

        [".S"] = Do(s => Output.WriteLine($"<{s.Count}> {string.Join(" ", s.Reverse())}")),

        ["CR"] = Do(s => Output.WriteLine()),
        ["SPACE"] = Do(s => Output.Write(" ")),

        ["SPACES"] = Require((s, n) => {
            if (!IsInteger(n)) {
                return "Requires an integer.";
            }

            for (var i = 0.0; i < n; i++) {
                Output.Write(" ");
            }

            return null;
        }),

        ["EMIT"] = Require((s, c) => {
            if (!IsInteger(c) || c < 0 || c > 0x10FFFF || !Rune.IsValid((int)c)) {
                return "Requires a valid character code.";
            }

            Span<char> buffer = stackalloc char[2];
            Output.Write(buffer[..new Rune((int)c).EncodeToUtf16(buffer)]);
            return null;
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
                return "Division by zero.";
            }

            s.Push(a % b, Math.Truncate(a / b));
            return null;
        }),

        ["*/"] = Require((s, c, b, a) => {
            if (c == 0) {
                return "Division by zero.";
            }

            s.Push(a * b / c);
            return null;
        }),

        ["*/MOD"] = Require((s, c, b, a) => {
            if (c == 0) {
                return "Division by zero.";
            }

            var product = a * b;
            s.Push(product % c, Math.Truncate(product / c));
            return null;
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
                return "Requires min <= max.";
            }

            s.Push(Math.Clamp(x, min, max));
            return null;
        }),

        ["WITHIN"] = Require((s, high, low, x) => s.Push(Flag(x >= low && x < high))),

        // System
        ["WORDS"] = Do(s => Output.WriteLine(ListWords())),
        ["PAGE"] = Do(s => Output.Clear()),
        ["BYE"] = Do(s => {
            Output.EndLine();
            Environment.Exit(0);
        }),
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, Func<Stack<double>, string?>>.AlternateLookup<ReadOnlySpan<char>> SpanLookup =
        Dictionary.GetAlternateLookup<ReadOnlySpan<char>>();

    public static bool TryGet(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Func<Stack<double>, string?> action) =>
        SpanLookup.TryGetValue(name, out action);

    private static string ListWords() =>
        string.Join(" ", Dictionary.Keys.Order(StringComparer.Ordinal));

    private static Func<Stack<double>, string?> Do(Action<Stack<double>> action) => s => {
        action(s);
        return null;
    };

    private static Func<Stack<double>, string?> Constant(double value) =>
        Do(s => s.Push(value));

    private static Func<Stack<double>, string?> Require(Func<Stack<double>, double, string?> action) => s =>
        s.Count < 1 ? "Requires 1 value on the stack." : action(s, s.Pop());

    private static Func<Stack<double>, string?> Require(Func<Stack<double>, double, double, string?> action) => s =>
        s.Count < 2 ? "Requires 2 values on the stack." : action(s, s.Pop(), s.Pop());

    private static Func<Stack<double>, string?> Require(Func<Stack<double>, double, double, double, string?> action) => s =>
        s.Count < 3 ? "Requires 3 values on the stack." : action(s, s.Pop(), s.Pop(), s.Pop());

    private static Func<Stack<double>, string?> Require(Func<Stack<double>, double, double, double, double, string?> action) => s =>
        s.Count < 4 ? "Requires 4 values on the stack." : action(s, s.Pop(), s.Pop(), s.Pop(), s.Pop());

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double> action) =>
        Require((s, a) => { action(s, a); return null; });

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double, double> action) =>
        Require((s, a, b) => { action(s, a, b); return null; });

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double, double, double> action) =>
        Require((s, a, b, c) => { action(s, a, b, c); return null; });

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double, double, double, double> action) =>
        Require((s, a, b, c, d) => { action(s, a, b, c, d); return null; });

    private static Func<Stack<double>, string?> Operator(Func<double, double> op, Func<double, bool>? validate = null, string error = "Error!") =>
        Require((s, a) => {
            if (validate?.Invoke(a) ?? false) {
                return error;
            }

            s.Push(op(a));
            return null;
        });

    private static Func<Stack<double>, string?> Operator(Func<double, double, double> op, Func<double, double, bool>? validate = null, string error = "Error!") =>
        Require((s, b, a) => {
            if (validate?.Invoke(a, b) ?? false) {
                return error;
            }

            s.Push(op(a, b));
            return null;
        });

    private static Func<Stack<double>, string?> Bitwise(Func<long, long, long> op) =>
        Operator((a, b) => op((long)a, (long)b), (a, b) => !IsInteger(a) || !IsInteger(b), "Requires integer values.");

    private static Func<Stack<double>, string?> Predicate(Func<double, bool> predicate) =>
        Require((s, a) => s.Push(Flag(predicate(a))));

    private static Func<Stack<double>, string?> Predicate(Func<double, double, bool> predicate) =>
        Require((s, b, a) => s.Push(Flag(predicate(a, b))));

    private static double Flag(bool value) => value ? -1 : 0;

    private static bool IsInteger(double value) =>
        double.IsInteger(value) && value >= long.MinValue && value < -(double)long.MinValue;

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

    private static void Roll(this Stack<double> s, int depth) {
        Span<double> above = depth <= 64 ? stackalloc double[depth] : new double[depth];
        for (var i = 0; i < depth; i++) {
            above[i] = s.Pop();
        }

        var target = s.Pop();
        for (var i = depth - 1; i >= 0; i--) {
            s.Push(above[i]);
        }

        s.Push(target);
    }
}
