using System.Numerics;

namespace Forth;

internal static partial class Words {
    private static WordSet DoubleWords() => new("Double-cell numbers") {
        // Mixed arithmetic
        ["S>D", """
            ( n -- d )

            Changes an ordinary number into a double-cell number.

                42 S>D D.  \ 42

            A double-cell number is 128 bits, so it can be much bigger than an ordinary number, but it takes up two items on the stack.
            To type one, end it with a point:

                42. D.  \ 42

            See also: D>S, M*, D., S>F
            """
        ] =
            Require((s, n) => PushDoubleCell(s, n)),

        ["M*", """
            ( n1 n2 -- d )

            Multiplies two numbers, and leaves the result as a double-cell number so that it can't be too big.

                9000000000000000000 10 M* D.  \ 90000000000000000000

            See also: UM*, *, SM/REM, S>D
            """
        ] =
            Require((s, b, a) => PushDoubleCell(s, (Int128)a * b)),

        ["UM*", """
            ( u1 u2 -- ud )

            Multiplies two unsigned numbers, and leaves the result as an unsigned double-cell number so that it can't be too big.

                9000000000000000000 10 UM* D.  \ 90000000000000000000

            See also: M*, UM/MOD, *
            """
        ] =
            Require((s, b, a) => PushDoubleCell(s, (UInt128)(ulong)a * (ulong)b)),

        ["M+", """
            ( d1 n -- d2 )

            Adds an ordinary number to a double-cell number.

                100. 5 M+ D.  \ 105

            See also: D+, +, S>D
            """
        ] =
            Require((s, n, high, low) => PushDoubleCell(s, Signed(low, high) + n)),

        ["UM/MOD", """
            ( ud u1 -- u2 u3 )

            Divides an unsigned double-cell number by an unsigned number, and leaves both the remainder u2 and the quotient u3.

                17. 5 UM/MOD .S  \ <2> 2 3

            It throws exception -10 if u1 is 0, or -11 if the quotient is too big for an ordinary number.

            See also: UM*, FM/MOD, SM/REM, /MOD
            """
        ] =
            Require((s, divisor, high, low) => {
                if (divisor == 0) {
                    return DivisionByZero();
                }

                if (high == 0) {
                    s.Push((long)((ulong)low % (ulong)divisor), (long)((ulong)low / (ulong)divisor));
                    return Result.Ok;
                }

                var dividend = DoubleCell(low, high);
                var quotient = dividend / (ulong)divisor;

                if (quotient > ulong.MaxValue) {
                    return new Error(Errors.OutOfRange, "Result out of range.");
                }

                s.Push((long)(ulong)(dividend % (ulong)divisor), (long)(ulong)quotient);
            
                return Result.Ok;
            }),

        ["FM/MOD", """
            ( d n1 -- n2 n3 )

            Divides a double-cell number by an ordinary number, and leaves both the remainder n2 and the quotient n3.
            The quotient is rounded down, and the remainder has the same sign as n1.

                -17. 5 FM/MOD .S  \ <2> 3 -4

            Use it when a remainder has to be positive, such as to wrap a position around the edge of a screen:

                : WRAP ( n1 n2 -- n3 )  >R S>D R> FM/MOD DROP ;
                -1 80 WRAP .  \ 79

            It throws exception -10 if n1 is 0, or -11 if the quotient is too big for an ordinary number.

            See also: SM/REM, UM/MOD, /MOD
            """
        ] =
            Require((s, divisor, high, low) => Divide(s, Signed(low, high), divisor, floored: true)),

        ["SM/REM", """
            ( d n1 -- n2 n3 )

            Divides a double-cell number by an ordinary number, and leaves both the remainder n2 and the quotient n3.
            The quotient is rounded toward zero, and the remainder has the same sign as d.

                -17. 5 SM/REM .S  \ <2> -2 -3

            It throws exception -10 if n1 is 0, or -11 if the quotient is too big for an ordinary number.

            See also: FM/MOD, UM/MOD, /MOD
            """
        ] =
            Require((s, divisor, high, low) => Divide(s, Signed(low, high), divisor, floored: false)),

        ["M*/", """
            ( d1 n1 n2 -- d2 )

            Multiplies a double-cell number by n1, then divides by n2.

                100000000000000000000. 3 4 M*/ D.  \ 75000000000000000000

            The result of the multiplication can be bigger than a double-cell number.
            It throws exception -10 if n2 is 0, or -11 if the result is too big.

            See also: */, M*, D+
            """
        ] =
            Require((s, divisor, multiplier, high, low) => {
                if (divisor == 0) {
                    return DivisionByZero();
                }

                var value = Signed(low, high);
                if (value >= long.MinValue && value <= long.MaxValue) {
                    var upper = Math.BigMul(low, multiplier, out var product);

                    PushDoubleCell(s, upper == product >> 63 && divisor != -1 ? product / divisor : value * multiplier / divisor);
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
        ["2CONSTANT", """
            ( x1 x2 "name" -- )

            Makes a word that always leaves the same two items.

                3 4 2CONSTANT POINT
                POINT .S  \ <2> 3 4

            Use it for values that take up two items, such as double-cell numbers.

            See also: CONSTANT, 2VALUE, 2VARIABLE
            """
        ] =
            Defining((state, name) => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var second = state.Stack.Pop();
                var first = state.Stack.Pop();

                state.Define(name, new Word(Literal(first, second)) { Source = $"{first} {second} 2CONSTANT {name}", Effect = Effect.PushPair });

                return Result.Ok;
            }),

        ["2VARIABLE", """
            ( "name" -- )

            Makes a variable that holds two items, such as a double-cell number.
            The variable's name leaves its address, so use 2! to store the items and 2@ to read them.

                2VARIABLE TOTAL
                100. TOTAL 2!
                TOTAL 2@ D.  \ 100

            It holds two zeros to start with.

            See also: 2@, 2!, VARIABLE, 2VALUE
            """
        ] =
            Defining((state, name) => {
                state.Define(name, new Created(state.Memory.Here) { Source = $"2VARIABLE {name}" });
                state.Memory.Add(0);
                state.Memory.Add(0);
            }),

        ["2VALUE", """
            ( x1 x2 "name" -- )

            Makes a word that leaves two items, which you can change with TO.

                100. 2VALUE TOTAL
                TOTAL D.  \ 100
                250. TO TOTAL
                TOTAL D.  \ 250

            Use it for values that take up two items, such as double-cell numbers.

            See also: TO, VALUE, 2CONSTANT, 2VARIABLE
            """
        ] =
            Defining((state, name) => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                state.Define(name, new DoubleValue(state.Memory.Here) { Source = $"2VALUE {name}" });
                state.Memory.Add(state.Stack.Pop());
                state.Memory.Add(state.Stack.Pop());

                return Result.Ok;
            }),

        ["2LITERAL", """
            ( x1 x2 -- )

            Takes two items off the stack while a definition is being written, and adds them to the definition.
            The items go on the stack each time that the definition runs.

                : LIMIT ( -- d )  [ 1000000. 1000000 1 M*/ ] 2LITERAL ;
                LIMIT D.  \ 1000000000000

            It can only be used inside a definition.

            See also: LITERAL, [, SLITERAL
            """
        ] =
            Compiling(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var second = state.Stack.Pop();

                state.Compile(Literal(state.Stack.Pop(), second), Effect.PushPair);

                return Result.Ok;
            }),

        ["2ROT", """
            ( x1 x2 x3 x4 x5 x6 -- x3 x4 x5 x6 x1 x2 )

            Moves the third pair of items on the stack to the top.

                1 2 3 4 5 6 2ROT .S  \ <6> 3 4 5 6 1 2

            Use it with values that take up two items, such as strings and double-cell numbers.

            See also: ROT, 2SWAP, 2OVER
            """
        ] =
            Require((s, f, e, d, c, b, a) => s.Push(c, d, e, f, a, b)),

        ["D+", """
            ( d1 d2 -- d3 )

            Adds two double-cell numbers.

                100. 30. D+ D.  \ 130

            See also: D-, M+, +
            """
        ] =
            DoubleOperator((a, b) => a + b),

        ["D-", """
            ( d1 d2 -- d3 )

            Subtracts the top double-cell number on the stack from the one below it.

                100. 30. D- D.  \ 70

            See also: D+, DNEGATE, -
            """
        ] =
            DoubleOperator((a, b) => a - b),

        ["DMAX", """
            ( d1 d2 -- d3 )

            Leaves the larger of two double-cell numbers.

                100. 30. DMAX D.  \ 100

            See also: DMIN, MAX
            """
        ] =
            DoubleOperator(Int128.Max),

        ["DMIN", """
            ( d1 d2 -- d3 )

            Leaves the smaller of two double-cell numbers.

                100. 30. DMIN D.  \ 30

            See also: DMAX, MIN
            """
        ] =
            DoubleOperator(Int128.Min),

        ["DNEGATE", """
            ( d1 -- d2 )

            Changes the sign of a double-cell number.

                100. DNEGATE D.  \ -100

            See also: DABS, NEGATE
            """
        ] =
            DoubleOperator(a => -a),

        ["DABS", """
            ( d -- ud )

            Leaves the absolute value of a double-cell number, which is the number without its sign.

                -100. DABS D.  \ 100

            See also: DNEGATE, ABS
            """
        ] =
            DoubleOperator(a => a < 0 ? -a : a),

        ["D2*", """
            ( d1 -- d2 )

            Doubles a double-cell number.

                100. D2* D.  \ 200

            See also: D2/, 2*
            """
        ] =
            DoubleOperator(a => a << 1),

        ["D2/", """
            ( d1 -- d2 )

            Halves a double-cell number, rounding down.

                100. D2/ D.  \ 50
                -7. D2/ D.  \ -4

            See also: D2*, 2/
            """
        ] =
            DoubleOperator(a => a >> 1),

        ["D=", """
            ( d1 d2 -- flag )

            Tests whether two double-cell numbers are equal.
            It leaves -1 if they are, or 0 if they aren't.

                100. 100. D= .  \ -1
                100. 30. D= .  \ 0

            See also: =, D0=, D<
            """
        ] =
            DoublePredicate((a, b) => a == b),

        ["D<", """
            ( d1 d2 -- flag )

            Tests whether the second double-cell number on the stack is less than the top one.
            It leaves -1 if it is, or 0 if it isn't.

                30. 100. D< .  \ -1
                100. 30. D< .  \ 0

            See also: <, DU<, D0<, D=
            """
        ] =
            DoublePredicate((a, b) => a < b),

        ["DU<", """
            ( ud1 ud2 -- flag )

            Tests whether the second double-cell number on the stack is less than the top one, when both are unsigned.
            It leaves -1 if it is, or 0 if it isn't.

                30. 100. DU< .  \ -1

            Unsigned numbers are never negative, so a number that's negative for D< is very large for DU<:

                -1. 100. DU< .  \ 0

            See also: D<, U<
            """
        ] =
            DoublePredicate((a, b) => (UInt128)a < (UInt128)b),

        ["D0=", """
            ( d -- flag )

            Tests whether a double-cell number is zero.
            It leaves -1 if it is, or 0 if it isn't.

                0. D0= .  \ -1
                100. D0= .  \ 0

            See also: 0=, D=, D0<
            """
        ] =
            DoublePredicate(a => a == 0),

        ["D0<", """
            ( d -- flag )

            Tests whether a double-cell number is negative.
            It leaves -1 if it is, or 0 if it isn't.

                -100. D0< .  \ -1
                100. D0< .  \ 0

            See also: 0<, D<, D0=
            """
        ] =
            DoublePredicate(a => a < 0),

        ["D>S", """
            ( d -- n )

            Changes a double-cell number into an ordinary number.

                42. D>S .  \ 42

            If the number is too big for an ordinary number, the result isn't meaningful.

            See also: S>D, F>S
            """
        ] =
            Require((s, _, low) => s.Push(low)),

        ["D.", """
            ( d -- )

            Prints a double-cell number, followed by a space.

                42. D.  \ 42
                -42. D.  \ -42

            See also: D.R, ., S>D
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var high = state.Stack.Pop();

                return PrintDouble(state, Signed(state.Stack.Pop(), high), null);
            }),

        ["D.R", """
            ( d n -- )

            Prints a double-cell number at the right of a column that's n characters wide.

                ." [" 42. 5 D.R ." ]"  \ [   42]

            There's no space after the number.
            If the number is wider than the column, all of it is still printed.

            See also: D., .R
            """
        ] =
            new(state => {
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

    [Inline]
    private static Word DoubleOperator(Func<Int128, Int128> op) => new(state => {
        var s = state.Stack;
        if (s.Count < 2) {
            return Errors.Underflow(2);
        }

        var high = s.Pop();
        var low = s.Pop();

        PushDoubleCell(s, op(Signed(low, high)));

        return Result.Ok;
    });

    [Inline]
    private static Word DoubleOperator(Func<Int128, Int128, Int128> op) => new(state => {
        var s = state.Stack;
        if (s.Count < 4) {
            return Errors.Underflow(4);
        }

        var high2 = s.Pop();
        var low2 = s.Pop();
        var high1 = s.Pop();
        var low1 = s.Pop();

        PushDoubleCell(s, op(Signed(low1, high1), Signed(low2, high2)));

        return Result.Ok;
    });

    [Inline]
    private static Word DoublePredicate(Func<Int128, bool> predicate) => new(state => {
        var s = state.Stack;
        if (s.Count < 2) {
            return Errors.Underflow(2);
        }

        var high = s.Pop();
        var low = s.Pop();

        s.Push(Flag(predicate(Signed(low, high))));

        return Result.Ok;
    });

    [Inline]
    private static Word DoublePredicate(Func<Int128, Int128, bool> predicate) => new(state => {
        var s = state.Stack;
        if (s.Count < 4) {
            return Errors.Underflow(4);
        }

        var high2 = s.Pop();
        var low2 = s.Pop();
        var high1 = s.Pop();
        var low1 = s.Pop();

        s.Push(Flag(predicate(Signed(low1, high1), Signed(low2, high2))));

        return Result.Ok;
    });

    private static Result Divide(Stack<long> s, Int128 dividend, long divisor, bool floored) {
        if (divisor == 0) {
            return DivisionByZero();
        }

        var (quotient, remainder) = divisor == -1 ? (-dividend, 0) : dividend == (long)dividend ? Math.DivRem((long)dividend, divisor) : Int128.DivRem(dividend, divisor);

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
