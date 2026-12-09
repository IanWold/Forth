using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace Forth;

public static class Words {
    public static readonly FrozenDictionary<string, Func<Stack<double>, string?>> Dictionary = new Dictionary<string, Func<Stack<double>, string?>> {
        // Stack
        ["DROP"] = Require((s, _) => { }),
        ["DUP"] = Require((s, d) => s.Push(d, d)),
        ["SWAP"] = Require((s, b, a) => s.Push(b, a)),
        ["OVER"] = Require((s, b, a) => s.Push(a, b, a)),
        ["ROT"] = Require((s, c, b, a) => s.Push(b, c, a)),
        ["-ROT"] = Require((s, c, b, a) => s.Push(c, a, b)),
        ["NIP"] = Require((s, b, _) => s.Push(b)),
        ["TUCK"] = Require((s, b, a) => s.Push(b, a, b)),
        ["2DROP"] = Require((s, _, _) => { }),
        ["2DUP"] = Require((s, b, a) => s.Push(a, b, a, b)),
        ["2SWAP"] = Require((s, d, c, b, a) => s.Push(c, d, a, b)),

        ["DEPTH"] = Do(s => s.Push(s.Count)),

        ["CLEAR"] = Do(s => s.Clear()),

        // Output
        ["."] = Require((s, i) => {
            s.Push(i);
            Console.WriteLine(i);
        }),

        [".S"] = Do(s => Console.WriteLine($"<{s.Count}> {string.Join(" ", s.Reverse())}")),

        // Constants
        ["TRUE"] = Constant(1),
        ["FALSE"] = Constant(0),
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

        // Comparison
        ["="] = Predicate((a, b) => a == b),
        ["<>"] = Predicate((a, b) => a != b),
        ["<"] = Predicate((a, b) => a < b),
        [">"] = Predicate((a, b) => a > b),
        ["<="] = Predicate((a, b) => a <= b),
        [">="] = Predicate((a, b) => a >= b),
        ["0="] = Predicate(a => a == 0),
        ["0<"] = Predicate(a => a < 0),
        ["0>"] = Predicate(a => a > 0),

        // Boolean logic
        ["NOT"] = Predicate(a => a == 0),
        ["AND"] = Predicate((a, b) => a != 0 && b != 0),
        ["OR"] = Predicate((a, b) => a != 0 || b != 0),
        ["XOR"] = Predicate((a, b) => (a != 0) ^ (b != 0)),

        // Math
        ["SQRT"] = Operator(Math.Sqrt, a => a < 0, "Requires a non-negative value."),
        ["POW"] = Operator(Math.Pow),
        ["SIN"] = Operator(Math.Sin),
        ["COS"] = Operator(Math.Cos),
        ["TAN"] = Operator(Math.Tan),
        ["ASIN"] = Operator(Math.Asin, a => a < -1 || a > 1, "Requires a value in [-1, 1]."),
        ["ACOS"] = Operator(Math.Acos, a => a < -1 || a > 1, "Requires a value in [-1, 1]."),
        ["ATAN"] = Operator(Math.Atan),
        ["FLOOR"] = Operator(Math.Floor),
        ["CEIL"] = Operator(Math.Ceiling),
        ["ROUND"] = Operator(Math.Round),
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

        ["WITHIN"] = Require((s, high, low, x) => s.Push((x >= low && x < high) ? 1 : 0)),
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenDictionary<string, Func<Stack<double>, string?>>.AlternateLookup<ReadOnlySpan<char>> SpanLookup =
        Dictionary.GetAlternateLookup<ReadOnlySpan<char>>();

    public static bool TryGet(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Func<Stack<double>, string?> action) =>
        SpanLookup.TryGetValue(name, out action);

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

    private static Func<Stack<double>, string?> Predicate(Func<double, bool> predicate) =>
        Require((s, a) => s.Push(predicate(a) ? 1 : 0));

    private static Func<Stack<double>, string?> Predicate(Func<double, double, bool> predicate) =>
        Require((s, b, a) => s.Push(predicate(a, b) ? 1 : 0));

    private static void Push(this Stack<double> s, params ReadOnlySpan<double> values) {
        foreach (var value in values) {
            s.Push(value);
        }
    }
}
