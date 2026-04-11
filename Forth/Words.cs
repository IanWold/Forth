namespace Forth;

public static class Words {
    public static readonly Dictionary<string, Func<Stack<double>, string?>> Dictionary = new(StringComparer.OrdinalIgnoreCase) {
        // Stack
        ["DROP"] = Require((s, _) => { }),
        ["DUP"] = Require((s, d) => Push(d, d)(s)),
        ["SWAP"] = Require((s, b, a) => Push(b, a)(s)),
        ["OVER"] = Require((s, b, a) => Push(a, b, a)(s)),
        ["ROT"] = Require((s, c, b, a) => Push(b, c, a)(s)),
        ["-ROT"] = Require((s, c, b, a) => Push(c, a, b)(s)),
        ["NIP"] = Require((s, b, _) => Push(b)(s)),
        ["TUCK"] = Require((s, b, a) => Push(b, a, b)(s)),
        ["2DROP"] = Require((s, _, _) => { }),
        ["2DUP"] = Require((s, b, a) => Push(a, b, a ,b)(s)),
        ["2SWAP"] = Require((s, d, c, b, a) => Push(c, d, a, b)(s)),

        ["DEPTH"] = Do(s => s.Push(s.Count)),

        ["CLEAR"] = Do(s => s.Clear()),

        // Output
        ["."] = Require((s, i) => {
            s.Push(i);
            Console.WriteLine(i);
        }),

        [".S"] = Do(s => Console.WriteLine($"<{s.Count}> {string.Join(" ", s.Reverse())}")),

        // Constants
        ["TRUE"] = Push(1),
        ["FALSE"] = Push(0),
        ["PI"] = Push(Math.PI),
        ["E"] = Push(Math.E),

        // Arithmetic
        ["+"] = Operator((a, b) => [a + b]),
        ["-"] = Operator((a, b) => [a - b]),
        ["*"] = Operator((a, b) => [a * b]),
        ["/"] = Operator((a, b) => [a / b], (a, b) => b == 0, "Division by zero."),
        ["MOD"] = Operator((a, b) => [a % b], (a, b) => b == 0, "Division by zero."),

        ["1+"] = Operator(a => a + 1),
        ["1-"] = Operator(a => a - 1),
        ["NEGATE"] = Operator(a => -a),
        ["ABS"] = Operator(Math.Abs),
        ["MIN"] = Operator((a, b) => [Math.Min(a, b)]),
        ["MAX"] = Operator((a, b) => [Math.Max(a, b)]),

        ["/MOD"] = Operator((a, b) => [a % b, Math.Truncate(a / b)], (a, b) => b == 0, "Division by zero."),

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
        ["POW"] = Operator((a, b) => [Math.Pow(a, b)]),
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
        ["CLAMP"] = Require(3, (s, a) => {
            if (a[1] > a[0]) {
                return "Requires min <= max.";
            }

            s.Push(Math.Clamp(a[2], a[1], a[0]));
            return null;
        }),

        ["WITHIN"] = Require((s, high, low, x) => s.Push((x >= low && x < high) ? 1 : 0)),
    };

    private static Func<Stack<double>, string?> Do(Action<Stack<double>> action) => s => {
        action(s);
        return null;
    };

    private static Func<Stack<double>, string?> Push(params double[] values) => Do(s => {
        foreach (var value in values) {
            s.Push(value);
        }
    });

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double> action) =>
        Require(1, (s, a) => { action(s, a[0]); return null; });

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double, double> action) =>
        Require(2, (s, a) => { action(s, a[0], a[1]); return null; });

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double, double, double> action) =>
        Require(3, (s, a) => { action(s, a[0], a[1], a[2]); return null; });

    private static Func<Stack<double>, string?> Require(Action<Stack<double>, double, double, double, double> action) =>
        Require(4, (s, a) => { action(s, a[0], a[1], a[2], a[3]); return null; });

    private static Func<Stack<double>, string?> Require(int count, Func<Stack<double>, double[], string?> action) => s =>
        s.Count < count ? $"Requires {count} value{(count == 1 ? "" : "s")} on the stack." : action(s, [..s.Pop(count)]);

    private static Func<Stack<double>, string?> Operator(Func<double, double> op, Func<double, bool>? validate = null, string error = "Error!") =>
        Require(1, (s, a) => {
            if (validate?.Invoke(a[0]) ?? false) {
                return error;
            }

            s.Push(op(a[0]));
            return null;
        });

    private static Func<Stack<double>, string?> Operator(Func<double, double, double[]> op, Func<double, double, bool>? validate = null, string error = "Error!") =>
        Require(2, (s, a) => {
            if (validate?.Invoke(a[1], a[0]) ?? false) {
                return error;
            }

            Push(op(a[1], a[0]))(s);
            return null;
        });

    private static Func<Stack<double>, string?> Predicate(Func<double, bool> predicate) =>
        Require((s, a) => s.Push(predicate(a) ? 1 : 0));

    private static Func<Stack<double>, string?> Predicate(Func<double, double, bool> predicate) =>
        Require((s, b, a) => s.Push(predicate(a, b) ? 1 : 0));

    private static IEnumerable<double> Pop(this Stack<double> s, int count) {
        for (int i = 0; i < count; i++) {
            yield return s.Pop();
        }
    }
}
