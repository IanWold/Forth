using System.Numerics;

namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> DoubleWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Mixed arithmetic
        ["S>D"] = Require((s, n) => s.Push(n, n < 0 ? -1 : 0)),
        ["M*"] = Require((s, b, a) => PushDoubleCell(s, (Int128)a * b)),
        ["UM*"] = Require((s, b, a) => PushDoubleCell(s, (UInt128)(ulong)a * (ulong)b)),
        ["M+"] = Require((s, n, high, low) => PushDoubleCell(s, Signed(low, high) + n)),

        ["UM/MOD"] = Require((s, divisor, high, low) => {
            if (divisor == 0) {
                return DivisionByZero();
            }

            var dividend = DoubleCell(low, high);
            var quotient = dividend / (ulong)divisor;

            if (quotient > ulong.MaxValue) {
                return new Error(Errors.OutOfRange, "Result out of range.");
            }

            s.Push((long)(ulong)(dividend % (ulong)divisor), (long)(ulong)quotient);
            
            return Result.Ok;
        }),

        ["FM/MOD"] = Require((s, divisor, high, low) => Divide(s, Signed(low, high), divisor, floored: true)),
        ["SM/REM"] = Require((s, divisor, high, low) => Divide(s, Signed(low, high), divisor, floored: false)),

        ["M*/"] = Require((s, divisor, multiplier, high, low) => {
            if (divisor == 0) {
                return DivisionByZero();
            }

            var value = Signed(low, high);
            if (value >= long.MinValue && value <= long.MaxValue) {
                PushDoubleCell(s, value * multiplier / divisor);
                return Result.Ok;
            }

            var quotient = (BigInteger)value * multiplier / divisor;
            if (quotient < (BigInteger)Int128.MinValue || quotient > (BigInteger)Int128.MaxValue) {
                return new Error(Errors.OutOfRange, "Result out of range.");
            }

            PushDoubleCell(s, (Int128)quotient);

            return Result.Ok;
        }),

        // Double-cell numbers
        ["2CONSTANT"] = Defining((state, name) => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var second = state.Stack.Pop();
            var first = state.Stack.Pop();

            state.Define(name, new Word(Literal(first, second)) { Source = $"{first} {second} 2CONSTANT {name}" });

            return Result.Ok;
        }),

        ["2VARIABLE"] = Defining((state, name) => {
            state.Define(name, new Created(state.Memory.Here) { Source = $"2VARIABLE {name}" });
            state.Memory.Add(0);
            state.Memory.Add(0);
        }),

        ["2VALUE"] = Defining((state, name) => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            state.Define(name, new DoubleValue(state.Memory.Here) { Source = $"2VALUE {name}" });
            state.Memory.Add(state.Stack.Pop());
            state.Memory.Add(state.Stack.Pop());

            return Result.Ok;
        }),

        ["2LITERAL"] = Compiling(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var second = state.Stack.Pop();

            state.Compile(Literal(state.Stack.Pop(), second));

            return Result.Ok;
        }),

        ["2ROT"] = Require((s, f, e, d, c, b, a) => s.Push(c, d, e, f, a, b)),

        ["D+"] = DoubleOperator((a, b) => a + b),
        ["D-"] = DoubleOperator((a, b) => a - b),
        ["DMAX"] = DoubleOperator(Int128.Max),
        ["DMIN"] = DoubleOperator(Int128.Min),
        ["DNEGATE"] = DoubleOperator(a => -a),
        ["DABS"] = DoubleOperator(a => a < 0 ? -a : a),
        ["D2*"] = DoubleOperator(a => a << 1),
        ["D2/"] = DoubleOperator(a => a >> 1),

        ["D="] = DoublePredicate((a, b) => a == b),
        ["D<"] = DoublePredicate((a, b) => a < b),
        ["DU<"] = DoublePredicate((a, b) => (UInt128)a < (UInt128)b),
        ["D0="] = DoublePredicate(a => a == 0),
        ["D0<"] = DoublePredicate(a => a < 0),

        ["D>S"] = Require((s, _, low) => s.Push(low)),

        ["D."] = new(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var high = state.Stack.Pop();

            return PrintDouble(state, Signed(state.Stack.Pop(), high), null);
        }),

        ["D.R"] = new(state => {
            if (state.Stack.Count < 3) {
                return Errors.Underflow(3);
            }

            var width = state.Stack.Pop();
            var high = state.Stack.Pop();

            return PrintDouble(state, Signed(state.Stack.Pop(), high), width);
        }),
    };

    private static Int128 Signed(long low, long high) =>
        (Int128)DoubleCell(low, high);

    private static Word DoubleOperator(Func<Int128, Int128> op) =>
        Require((s, high, low) => PushDoubleCell(s, op(Signed(low, high))));

    private static Word DoubleOperator(Func<Int128, Int128, Int128> op) =>
        Require((s, high2, low2, high1, low1) => PushDoubleCell(s, op(Signed(low1, high1), Signed(low2, high2))));

    private static Word DoublePredicate(Func<Int128, bool> predicate) =>
        Require((s, high, low) => s.Push(Flag(predicate(Signed(low, high)))));

    private static Word DoublePredicate(Func<Int128, Int128, bool> predicate) =>
        Require((s, high2, low2, high1, low1) => s.Push(Flag(predicate(Signed(low1, high1), Signed(low2, high2)))));

    private static Result Divide(Stack<long> s, Int128 dividend, long divisor, bool floored) {
        if (divisor == 0) {
            return DivisionByZero();
        }

        var quotient = divisor == -1 ? -dividend : dividend / divisor;
        var remainder = divisor == -1 ? 0 : dividend % divisor;

        if (floored && remainder != 0 && (remainder < 0) != (divisor < 0)) {
            quotient--;
            remainder += divisor;
        }

        if (quotient < long.MinValue || quotient > long.MaxValue || (divisor == -1 && dividend == Int128.MinValue)) {
            return new Error(Errors.OutOfRange, "Result out of range.");
        }

        s.Push((long)remainder, (long)quotient);

        return Result.Ok;
    }

    private static Result PrintDouble(State state, Int128 value, long? width) {
        if (!TryGetRadix(state, out var radix)) {
            return Errors.Radix();
        }

        Span<char> buffer = stackalloc char[Number.MaxLength];

        return PrintText(state, Number.Format((UInt128)(value < 0 ? -value : value), value < 0, radix, buffer), width);
    }
}
