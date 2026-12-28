namespace Forth;

internal static partial class Words {
    private static WordSet FloatWords() => new("Floating point") {
        // Float stack
        ["FDROP", """
            ( F: r -- )

            Removes the top number from the floating-point stack.

                1e 2e FDROP F.  \ 1.

            See also: DROP, FDUP, FDEPTH
            """
        ] =
            RequireFloats((f, _) => { }),

        ["FDUP", """
            ( F: r -- r r )

            Copies the top number on the floating-point stack.

                3e FDUP F* F.  \ 9.

            See also: DUP, FOVER, FDROP
            """
        ] =
            RequireFloats(1, f => f.Push(f.Peek())),

        ["FSWAP", """
            ( F: r1 r2 -- r2 r1 )

            Swaps the top two numbers on the floating-point stack.

                1e 2e FSWAP F. F.  \ 1. 2.

            See also: SWAP, FROT, FOVER
            """
        ] =
            RequireFloats(2, f => (f[0], f[1]) = (f[1], f[0])),

        ["FOVER", """
            ( F: r1 r2 -- r1 r2 r1 )

            Copies the second number on the floating-point stack to the top.

                1e 2e FOVER F. F. F.  \ 1. 2. 1.

            See also: OVER, FDUP, FSWAP
            """
        ] =
            RequireFloats(2, f => f.Push(f.PeekAt(1))),

        ["FROT", """
            ( F: r1 r2 r3 -- r2 r3 r1 )

            Moves the third number on the floating-point stack to the top.

                1e 2e 3e FROT F. F. F.  \ 1. 3. 2.

            See also: ROT, FSWAP
            """
        ] =
            RequireFloats(3, f => (f[2], f[1], f[0]) = (f[1], f[0], f[2])),

        ["FDEPTH", """
            ( -- n )

            Counts the numbers on the floating-point stack.

                1e 2e 3e FDEPTH .  \ 3

            See also: DEPTH, FDROP
            """
        ] =
            new(state => {
                state.Stack.Push(state.Floats.Count);
                return Result.Ok;
            }),

        // Float output
        ["F.", """
            ( F: r -- )

            Prints a floating-point number, followed by a space.

                1.5e F.  \ 1.5
                2e F.  \ 2.

            To type a floating-point number, put an E in it, as in 1.5E or 1.5e3.
            The E is what makes it a floating-point number: without it, 1.5 is a double-cell number with the value 15.

            Very large and very small numbers are easier to read with FS. or FE. instead.

            See also: FS., FE., SET-PRECISION, >FLOAT, .
            """
        ] =
            TakeFloat((state, r) => PrintText(state, Number.FormatFixed(r, state.Precision, stackalloc char[Number.MaxFloatLength]), null)),

        ["FS.", """
            ( F: r -- )

            Prints a floating-point number in scientific notation, followed by a space.
            The number after the E is how many places to move the point to the right.

                12345e FS.  \ 1.2345E4
                0.00012e FS.  \ 1.2E-4

            See also: FE., F., SET-PRECISION
            """
        ] =
            TakeFloat((state, r) => PrintText(state, Number.FormatScientific(r, state.Precision, engineering: false, stackalloc char[Number.MaxFloatLength]), null)),

        ["FE.", """
            ( F: r -- )

            Prints a floating-point number in engineering notation, followed by a space.
            It's like scientific notation, but the number after the E is always a multiple of 3.

                12345e FE.  \ 12.345E3
                0.00012e FE.  \ 120.E-6

            See also: FS., F., SET-PRECISION
            """
        ] =
            TakeFloat((state, r) => PrintText(state, Number.FormatScientific(r, state.Precision, engineering: true, stackalloc char[Number.MaxFloatLength]), null)),

        ["PRECISION", """
            ( -- u )

            Leaves the number of significant digits that floating-point numbers are printed with.
            It starts as 15.

                PRECISION .  \ 15

            See also: SET-PRECISION, F., FS.
            """
        ] =
            new(state => {
                state.Stack.Push(state.Precision);
                return Result.Ok;
            }),

        ["SET-PRECISION", """
            ( u -- )

            Sets the number of significant digits that floating-point numbers are printed with.

                4 SET-PRECISION
                2e 3e F/ F.  \ 0.6667

            It only affects how numbers look, not how they're calculated.
            It throws exception -24 if the number isn't from 1 to 17.

            See also: PRECISION, F., FS.
            """
        ] =
            Take((state, n) => {
                if (n is < 1 or > 17) {
                    return Errors.Argument("Requires a precision from 1 to 17.");
                }

                state.Precision = (int)n;
                return Result.Ok;
            }),

        ["REPRESENT", """
            ( addr u -- n flag1 flag2 ) ( F: r -- )

            Stores the first u significant digits of a floating-point number in memory at addr, as characters.
            Use it to print floating-point numbers in your own way.

            The number n says where the point goes, counting from the start of the digits.
            The first flag is true if the number is negative, and the second is true if it's an ordinary number, rather than infinity or NaN.

                PAD 5 31.4159e REPRESENT .S  \ <3> 2 0 -1
                PAD 5 TYPE  \ 31416

            See also: F., FS., PRECISION
            """
        ] =
            new(state => {
                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var r = state.Floats.Pop();
                var (digits, exponent) = Number.Represent(r, length);
                TryPlace(state, address, length, digits, out _);
                state.Stack.Push(exponent, Flag(double.IsNegative(r)), Flag(double.IsFinite(r)));
                return Result.Ok;
            }),

        [">FLOAT", """
            ( addr u -- true | false ) ( F: -- r | )

            Turns a string into a floating-point number.
            If the string is a number, it leaves true, and the number on the floating-point stack.
            If it isn't, it only leaves false.

                S" 1.5" >FLOAT . F.  \ -1 1.5
                S" abc" >FLOAT .  \ 0

            Unlike numbers in a program, the string doesn't need an E.
            A string that's empty, or only contains spaces, counts as zero.

            See also: >NUMBER, F., S>F
            """
        ] =
            Region((state, address, length) => {
                if (Number.TryConvertFloat(ReadText(state, address, length), out var r)) {
                    state.Floats.Push(r);
                    state.Stack.Push(Flag(true));
                }
                else {
                    state.Stack.Push(Flag(false));
                }

                return Result.Ok;
            }),

        // Constants
        ["PI", """
            ( F: -- r )

            Leaves the number pi.

                PI F.  \ 3.14159265358979

            PI is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FSIN, FCOS, FATAN2
            """
        ] =
            FloatConstant(Math.PI),

        // Floating point
        ["F+", """
            ( F: r1 r2 -- r3 )

            Adds two floating-point numbers.

                1.5e 2.25e F+ F.  \ 3.75

            See also: F-, +
            """
        ] =
            FloatOperator((a, b) => a + b),

        ["F-", """
            ( F: r1 r2 -- r3 )

            Subtracts the top number on the floating-point stack from the one below it.

                5e 1.5e F- F.  \ 3.5

            See also: F+, FNEGATE, -
            """
        ] =
            FloatOperator((a, b) => a - b),

        ["F*", """
            ( F: r1 r2 -- r3 )

            Multiplies two floating-point numbers.

                1.5e 4e F* F.  \ 6.

            See also: F/, F**, *
            """
        ] =
            FloatOperator((a, b) => a * b),

        ["F/", """
            ( F: r1 r2 -- r3 )

            Divides the second number on the floating-point stack by the top one.

                1e 4e F/ F.  \ 0.25

            Dividing by zero isn't an error.
            It leaves infinity or negative infinity, or NaN if both numbers are zero.

                1e 0e F/ F.  \ Inf

            See also: F*, /
            """
        ] =
            FloatOperator((a, b) => a / b),

        ["FNEGATE", """
            ( F: r1 -- r2 )

            Changes the sign of a floating-point number.

                1.5e FNEGATE F.  \ -1.5

            See also: FABS, NEGATE
            """
        ] =
            FloatOperator(a => -a),

        ["FABS", """
            ( F: r1 -- r2 )

            Leaves the absolute value of a floating-point number, which is the number without its sign.

                -1.5e FABS F.  \ 1.5

            See also: FNEGATE, ABS
            """
        ] =
            FloatOperator(Math.Abs),

        ["FMIN", """
            ( F: r1 r2 -- r3 )

            Leaves the smaller of two floating-point numbers.

                1.5e 2e FMIN F.  \ 1.5

            See also: FMAX, MIN
            """
        ] =
            FloatOperator(Math.Min),

        ["FMAX", """
            ( F: r1 r2 -- r3 )

            Leaves the larger of two floating-point numbers.

                1.5e 2e FMAX F.  \ 2.

            See also: FMIN, MAX
            """
        ] =
            FloatOperator(Math.Max),

        ["F0=", """
            ( -- flag ) ( F: r -- )

            Tests whether a floating-point number is zero.
            It leaves -1 if it is, or 0 if it isn't.

                0e F0= .  \ -1
                1.5e F0= .  \ 0

            See also: F0<>, F=, 0=
            """
        ] =
            FloatPredicate(a => a == 0),

        ["F0<", """
            ( -- flag ) ( F: r -- )

            Tests whether a floating-point number is negative.
            It leaves -1 if it is, or 0 if it isn't.

                -1.5e F0< .  \ -1
                1.5e F0< .  \ 0

            See also: F0>, F<, 0<
            """
        ] =
            FloatPredicate(a => a < 0),

        ["F<", """
            ( -- flag ) ( F: r1 r2 -- )

            Tests whether the second number on the floating-point stack is less than the top one.
            It leaves -1 if it is, or 0 if it isn't.

                1.5e 2e F< .  \ -1
                2e 1.5e F< .  \ 0

            See also: F>, F<=, F0<, <
            """
        ] =
            FloatPredicate((a, b) => a < b),

        ["F>", """
            ( -- flag ) ( F: r1 r2 -- )

            Tests whether the second number on the floating-point stack is greater than the top one.
            It leaves -1 if it is, or 0 if it isn't.

                2e 1.5e F> .  \ -1
                1.5e 2e F> .  \ 0

            F> is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            FSWAP F< does the same thing and works in every Forth that has floating-point numbers.

            See also: F<, F>=, F0>, >
            """
        ] =
            FloatPredicate((a, b) => a > b),

        ["F<=", """
            ( -- flag ) ( F: r1 r2 -- )

            Tests whether the second number on the floating-point stack is less than or equal to the top one.
            It leaves -1 if it is, or 0 if it isn't.

                1.5e 2e F<= .  \ -1
                2e 2e F<= .  \ -1

            F<= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: F>=, F<, <=
            """
        ] =
            FloatPredicate((a, b) => a <= b),

        ["F>=", """
            ( -- flag ) ( F: r1 r2 -- )

            Tests whether the second number on the floating-point stack is greater than or equal to the top one.
            It leaves -1 if it is, or 0 if it isn't.

                2e 1.5e F>= .  \ -1
                2e 2e F>= .  \ -1

            F>= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: F<=, F>, >=
            """
        ] =
            FloatPredicate((a, b) => a >= b),

        ["F=", """
            ( -- flag ) ( F: r1 r2 -- )

            Tests whether two floating-point numbers are equal.
            It leaves -1 if they are, or 0 if they aren't.

                1.5e 1.5e F= .  \ -1

            Most decimal fractions can't be stored exactly, so results that you'd expect to be equal often aren't.
            Use F~ to test whether numbers are close enough instead.

                0.1e 0.2e F+ 0.3e F= .  \ 0

            F= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: F<>, F~, F0=, =
            """
        ] =
            FloatPredicate((a, b) => a == b),

        ["F<>", """
            ( -- flag ) ( F: r1 r2 -- )

            Tests whether two floating-point numbers are different.
            It leaves -1 if they are, or 0 if they're equal.

                1.5e 2e F<> .  \ -1
                2e 2e F<> .  \ 0

            F<> is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: F=, F~, <>
            """
        ] =
            FloatPredicate((a, b) => a != b),

        ["F0>", """
            ( -- flag ) ( F: r -- )

            Tests whether a floating-point number is greater than zero.
            It leaves -1 if it is, or 0 if it isn't.

                1.5e F0> .  \ -1
                0e F0> .  \ 0

            F0> is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: F0<, F0>=, F>, 0>
            """
        ] =
            FloatPredicate(a => a > 0),

        ["F0<=", """
            ( -- flag ) ( F: r -- )

            Tests whether a floating-point number is zero or negative.
            It leaves -1 if it is, or 0 if it isn't.

                -1.5e F0<= .  \ -1
                0e F0<= .  \ -1

            F0<= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: F0>=, F0<, F<=
            """
        ] =
            FloatPredicate(a => a <= 0),

        ["F0>=", """
            ( -- flag ) ( F: r -- )

            Tests whether a floating-point number is zero or greater.
            It leaves -1 if it is, or 0 if it isn't.

                1.5e F0>= .  \ -1
                0e F0>= .  \ -1

            F0>= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: F0<=, F0>, F>=
            """
        ] =
            FloatPredicate(a => a >= 0),

        ["F0<>", """
            ( -- flag ) ( F: r -- )

            Tests whether a floating-point number is anything other than zero.
            It leaves -1 if it is, or 0 if the number is zero.

                1.5e F0<> .  \ -1
                0e F0<> .  \ 0

            F0<> is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            F0= 0= does the same thing and works in every Forth that has floating-point numbers.

            See also: F0=, F<>, 0<>
            """
        ] =
            FloatPredicate(a => a != 0),

        ["F~", """
            ( -- flag ) ( F: r1 r2 r3 -- )

            Tests whether two floating-point numbers, r1 and r2, are close enough to count as equal.
            It leaves -1 if they are, or 0 if they aren't.

            The number r3 says how close they have to be:

            - If it's positive, they have to be less than r3 apart.
            - If it's negative, it's a fraction of the size of the numbers, so -0.01e means that they have to differ by less than 1% of their sizes added together.
            - If it's zero, they have to be exactly the same.

                0.1e 0.2e F+ 0.3e 0.000001e F~ .  \ -1
                100e 101e 0.5e F~ .  \ 0
                100e 101e -0.01e F~ .  \ -1

            See also: F=, F<
            """
        ] =
            new(state => {
                var f = state.Floats;
                if (f.Count < 3) {
                    return Errors.FloatsUnderflow(3);
                }

                var tolerance = f.Pop();
                var b = f.Pop();
                var a = f.Pop();

                state.Stack.Push(Flag(Near(a, b, tolerance)));
                return Result.Ok;
            }),

        ["S>F", """
            ( n -- ) ( F: -- r )

            Changes an ordinary number into a floating-point number.

                5 S>F 2e F/ F.  \ 2.5

            See also: F>S, D>F, >FLOAT
            """
        ] =
            Take((state, n) => state.Floats.Push(n)),

        ["D>F", """
            ( d -- ) ( F: -- r )

            Changes a double-cell number into a floating-point number.

                5. D>F 2e F/ F.  \ 2.5

            See also: F>D, S>F
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var high = state.Stack.Pop();
                state.Floats.Push((double)Signed(state.Stack.Pop(), high));
                return Result.Ok;
            }),

        ["F>S", """
            ( -- n ) ( F: r -- )

            Changes a floating-point number into an ordinary number.
            It rounds toward zero, which removes anything after the point.

                2.7e F>S .  \ 2
                -2.7e F>S .  \ -2

            To round to the nearest whole number instead, use FROUND first.
            It throws exception -11 if the number is too big.

            See also: S>F, F>D, FROUND, FLOOR
            """
        ] =
            TakeFloat((state, r) => {
                if (!(r >= long.MinValue && r < -(double)long.MinValue)) {
                    return new Error(Errors.OutOfRange, "Requires a value in the range of a cell.");
                }

                state.Stack.Push((long)r);
                return Result.Ok;
            }),

        ["F>D", """
            ( -- d ) ( F: r -- )

            Changes a floating-point number into a double-cell number.
            It rounds toward zero, which removes anything after the point.

                2.7e F>D D.  \ 2

            It throws exception -11 if the number is too big.

            See also: D>F, F>S
            """
        ] =
            TakeFloat((state, r) => {
                if (!(r >= (double)Int128.MinValue && r < -(double)Int128.MinValue)) {
                    return new Error(Errors.OutOfRange, "Requires a value in the range of a double cell.");
                }

                PushDoubleCell(state.Stack, (Int128)r);
                return Result.Ok;
            }),

        // Math
        ["FSQRT", """
            ( F: r1 -- r2 )

            Leaves the square root of a floating-point number.

                2e FSQRT F.  \ 1.4142135623731

            The square root of a negative number is NaN.

            See also: F**, HYPOT
            """
        ] =
            FloatOperator(Math.Sqrt),

        ["F**", """
            ( F: r1 r2 -- r3 )

            Raises r1 to the power of r2.

                2e 10e F** F.  \ 1024.

            See also: FSQRT, FEXP, FALOG, F*
            """
        ] =
            FloatOperator(Math.Pow),

        ["HYPOT", """
            ( F: r1 r2 -- r3 )

            Leaves the length of the longest side of a right triangle, given the lengths of the other two.
            That's the square root of the sum of their squares.

                3e 4e HYPOT F.  \ 5.

            HYPOT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FSQRT, FATAN2
            """
        ] =
            FloatOperator(double.Hypot),

        ["FSIN", """
            ( F: r1 -- r2 )

            Leaves the sine of an angle in radians.

                PI 2e F/ FSIN F.  \ 1.

            See also: FCOS, FTAN, FSINCOS, FASIN
            """
        ] =
            FloatOperator(Math.Sin),

        ["FCOS", """
            ( F: r1 -- r2 )

            Leaves the cosine of an angle in radians.

                PI FCOS F.  \ -1.

            See also: FSIN, FTAN, FSINCOS, FACOS
            """
        ] =
            FloatOperator(Math.Cos),

        ["FTAN", """
            ( F: r1 -- r2 )

            Leaves the tangent of an angle in radians.

                PI 4e F/ FTAN F.  \ 1.

            See also: FSIN, FCOS, FATAN
            """
        ] =
            FloatOperator(Math.Tan),

        ["FSINCOS", """
            ( F: r1 -- r2 r3 )

            Leaves both the sine r2 and the cosine r3 of an angle in radians.

                0e FSINCOS F. F.  \ 1. 0.

            See also: FSIN, FCOS, FATAN2
            """
        ] =
            RequireFloats((f, a) => f.Push(Math.Sin(a), Math.Cos(a))),

        ["FASIN", """
            ( F: r1 -- r2 )

            Leaves the angle, in radians, whose sine is r1.

                1e FASIN F.  \ 1.5707963267949

            The result is NaN if r1 isn't from -1 to 1.

            See also: FSIN, FACOS, FATAN
            """
        ] =
            FloatOperator(Math.Asin),

        ["FACOS", """
            ( F: r1 -- r2 )

            Leaves the angle, in radians, whose cosine is r1.

                -1e FACOS F.  \ 3.14159265358979

            The result is NaN if r1 isn't from -1 to 1.

            See also: FCOS, FASIN, FATAN
            """
        ] =
            FloatOperator(Math.Acos),

        ["FATAN", """
            ( F: r1 -- r2 )

            Leaves the angle, in radians, whose tangent is r1.

                1e FATAN F.  \ 0.785398163397448

            To find the angle of a point, use FATAN2 instead.

            See also: FTAN, FATAN2
            """
        ] =
            FloatOperator(Math.Atan),

        ["FATAN2", """
            ( F: r1 r2 -- r3 )

            Leaves the angle, in radians, of the point that's r1 up and r2 across from the origin.
            The angle is measured counterclockwise from the right, and is from -pi to pi.

                1e -1e FATAN2 F.  \ 2.35619449019234

            See also: FATAN, HYPOT, FSINCOS
            """
        ] =
            FloatOperator(Math.Atan2),

        ["FSINH", """
            ( F: r1 -- r2 )

            Leaves the hyperbolic sine of a number.

                1e FSINH F.  \ 1.1752011936438

            See also: FCOSH, FTANH, FASINH
            """
        ] =
            FloatOperator(Math.Sinh),

        ["FCOSH", """
            ( F: r1 -- r2 )

            Leaves the hyperbolic cosine of a number.

                0e FCOSH F.  \ 1.

            See also: FSINH, FTANH, FACOSH
            """
        ] =
            FloatOperator(Math.Cosh),

        ["FTANH", """
            ( F: r1 -- r2 )

            Leaves the hyperbolic tangent of a number.

                0.5e FTANH F.  \ 0.46211715726001

            See also: FSINH, FCOSH, FATANH
            """
        ] =
            FloatOperator(Math.Tanh),

        ["FASINH", """
            ( F: r1 -- r2 )

            Leaves the number whose hyperbolic sine is r1.

                1e FASINH F.  \ 0.881373587019543

            See also: FSINH, FACOSH, FATANH
            """
        ] =
            FloatOperator(Math.Asinh),

        ["FACOSH", """
            ( F: r1 -- r2 )

            Leaves the number whose hyperbolic cosine is r1.

                1e FACOSH F.  \ 0.

            The result is NaN if r1 is less than 1.

            See also: FCOSH, FASINH, FATANH
            """
        ] =
            FloatOperator(Math.Acosh),

        ["FATANH", """
            ( F: r1 -- r2 )

            Leaves the number whose hyperbolic tangent is r1.

                0.5e FATANH F.  \ 0.549306144334055

            The result is NaN if r1 isn't from -1 to 1, and infinite if it's exactly -1 or 1.

            See also: FTANH, FASINH, FACOSH
            """
        ] =
            FloatOperator(Math.Atanh),

        ["FLOOR", """
            ( F: r1 -- r2 )

            Rounds a floating-point number down to a whole number.

                2.7e FLOOR F.  \ 2.
                -2.7e FLOOR F.  \ -3.

            The result is still a floating-point number, so use F>S after it if you need an ordinary one.

            See also: CEIL, FROUND, FTRUNC, F>S
            """
        ] =
            FloatOperator(Math.Floor),

        ["CEIL", """
            ( F: r1 -- r2 )

            Rounds a floating-point number up to a whole number.

                2.3e CEIL F.  \ 3.
                -2.7e CEIL F.  \ -2.

            The result is still a floating-point number, so use F>S after it if you need an ordinary one.

            CEIL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FLOOR, FROUND, FTRUNC
            """
        ] =
            FloatOperator(Math.Ceiling),

        ["FROUND", """
            ( F: r1 -- r2 )

            Rounds a floating-point number to the nearest whole number.

                2.3e FROUND F.  \ 2.
                2.7e FROUND F.  \ 3.

            A number that's exactly halfway is rounded to the nearest even number:

                2.5e FROUND F.  \ 2.
                3.5e FROUND F.  \ 4.

            The result is still a floating-point number, so use F>S after it if you need an ordinary one.

            See also: FLOOR, CEIL, FTRUNC, F>S
            """
        ] =
            FloatOperator(a => Math.Round(a)),

        ["FTRUNC", """
            ( F: r1 -- r2 )

            Rounds a floating-point number toward zero, which removes anything after the point.

                2.7e FTRUNC F.  \ 2.
                -2.7e FTRUNC F.  \ -2.

            The result is still a floating-point number, so use F>S by itself if you need an ordinary one.

            See also: FLOOR, CEIL, FROUND, F>S
            """
        ] =
            FloatOperator(Math.Truncate),

        ["SIGNUM", """
            ( F: r1 -- r2 )

            Leaves the sign of a floating-point number: 1 if it's positive, -1 if it's negative or 0 if it's zero.

                -2.5e SIGNUM F.  \ -1.

            SIGNUM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FABS, F0<, F0>
            """
        ] =
            FloatOperator(a => double.IsNaN(a) ? double.NaN : Math.Sign(a)),

        ["FEXP", """
            ( F: r1 -- r2 )

            Raises the number e, which is about 2.718, to the power of r1.

                1e FEXP F.  \ 2.71828182845905

            See also: FLN, FEXPM1, FALOG, F**
            """
        ] =
            FloatOperator(Math.Exp),

        ["FEXPM1", """
            ( F: r1 -- r2 )

            Raises the number e to the power of r1, then subtracts 1.

                1e FEXPM1 F.  \ 1.71828182845905

            It's more accurate than using FEXP and then subtracting 1 when r1 is close to zero.

            See also: FEXP, FLNP1
            """
        ] =
            FloatOperator(a => Math.Abs(a) < 1e-5 ? a + a * a / 2 + a * a * a / 6 : Math.Exp(a) - 1),

        ["FALOG", """
            ( F: r1 -- r2 )

            Raises 10 to the power of r1.

                3e FALOG F.  \ 1000.

            See also: FLOG, FEXP, F**
            """
        ] =
            FloatOperator(a => Math.Pow(10, a)),

        ["FLN", """
            ( F: r1 -- r2 )

            Leaves the natural logarithm of a number, which is its logarithm in base e.

                10e FLN F.  \ 2.30258509299405

            The logarithm of zero is negative infinity, and the logarithm of a negative number is NaN.

            See also: FEXP, FLNP1, FLOG
            """
        ] =
            FloatOperator(a => Math.Log(a)),

        ["FLNP1", """
            ( F: r1 -- r2 )

            Adds 1 to a number, then leaves the natural logarithm of the result.

                1e FLNP1 F.  \ 0.693147180559945

            It's more accurate than adding 1 and then using FLN when r1 is close to zero.

            See also: FLN, FEXPM1
            """
        ] =
            FloatOperator(a => Math.Abs(a) < 1e-5 ? a - a * a / 2 + a * a * a / 3 : Math.Log(1 + a)),

        ["FLOG", """
            ( F: r1 -- r2 )

            Leaves the logarithm of a number in base 10.

                1000e FLOG F.  \ 3.

            The logarithm of zero is negative infinity, and the logarithm of a negative number is NaN.

            See also: FALOG, FLN
            """
        ] =
            FloatOperator(Math.Log10),

        // Float memory
        ["F@", """
            ( addr -- ) ( F: -- r )

            Reads the floating-point number that's stored in memory at addr.

                FVARIABLE PRICE
                9.5e PRICE F!
                PRICE F@ F.  \ 9.5

            It throws exception -9 if addr is outside your program's memory.

            See also: F!, FVARIABLE, @
            """
        ] =
            Address((state, address) => state.Floats.Push(BitConverter.Int64BitsToDouble(state.Memory[address]))),

        ["F!", """
            ( addr -- ) ( F: r -- )

            Stores a floating-point number in memory at addr, replacing what was there.

                FVARIABLE PRICE
                9.5e PRICE F!
                PRICE F@ F.  \ 9.5

            It throws exception -9 if addr is outside your program's memory.

            See also: F@, FVARIABLE, !
            """
        ] =
            FloatStore(BitConverter.DoubleToInt64Bits),

        ["DF@", """
            ( addr -- ) ( F: -- r )

            Reads the 64-bit floating-point number that's stored in memory at addr.

                FVARIABLE PRICE
                9.5e PRICE DF!
                PRICE DF@ F.  \ 9.5

            Floating-point numbers are always 64 bits in Ian's Forth, so DF@ does the same thing as F@.

            See also: DF!, F@, SF@
            """
        ] =
            Address((state, address) => state.Floats.Push(BitConverter.Int64BitsToDouble(state.Memory[address]))),

        ["DF!", """
            ( addr -- ) ( F: r -- )

            Stores a floating-point number in memory at addr as 64 bits.

                FVARIABLE PRICE
                9.5e PRICE DF!
                PRICE DF@ F.  \ 9.5

            Floating-point numbers are always 64 bits in Ian's Forth, so DF! does the same thing as F!.

            See also: DF@, F!, SF!
            """
        ] =
            FloatStore(BitConverter.DoubleToInt64Bits),

        ["SF@", """
            ( addr -- ) ( F: -- r )

            Reads the 32-bit floating-point number that's stored in memory at addr.

                FVARIABLE PRICE
                9.5e PRICE SF!
                PRICE SF@ F.  \ 9.5

            Only use it for numbers that were stored by SF!, because F! stores them differently.

            See also: SF!, F@, DF@
            """
        ] =
            Address((state, address) => state.Floats.Push(BitConverter.Int32BitsToSingle((int)state.Memory[address]))),

        ["SF!", """
            ( addr -- ) ( F: r -- )

            Stores a floating-point number in memory at addr as 32 bits.
            That's less accurate than the 64 bits that F! uses.

                FVARIABLE PRICE
                9.95e PRICE SF!
                PRICE SF@ F.  \ 9.94999980926514

            It still takes up a whole cell, so it doesn't save any memory in Ian's Forth.

            See also: SF@, F!, DF!
            """
        ] =
            FloatStore(r => (uint)BitConverter.SingleToInt32Bits((float)r)),

        ["FLOATS", """
            ( n1 -- n2 )

            Changes a number of floating-point numbers into the distance between addresses that they cover.

                CREATE PRICES 10 FLOATS ALLOT
                9.5e PRICES 3 FLOATS + F!
                PRICES 3 FLOATS + F@ F.  \ 9.5

            A floating-point number takes up one address in Ian's Forth, so FLOATS doesn't change the number.
            Most other Forths are different, so use FLOATS to make programs work in both.

            See also: FLOAT+, CELLS
            """
        ] =
            Operator(a => a),

        ["FLOAT+", """
            ( addr1 -- addr2 )

            Changes the address of a floating-point number into the address of the next one.

                CREATE PRICES 2 FLOATS ALLOT
                9.5e PRICES FLOAT+ F!
                PRICES FLOAT+ F@ F.  \ 9.5

            A floating-point number takes up one address in Ian's Forth, so FLOAT+ does the same thing as 1+.

            See also: FLOATS, CELL+
            """
        ] =
            Operator(a => a + 1),

        ["DFLOATS", """
            ( n1 -- n2 )

            Changes a number of 64-bit floating-point numbers into the distance between addresses that they cover.

                CREATE PRICES 10 DFLOATS ALLOT

            A floating-point number takes up one address in Ian's Forth, so DFLOATS doesn't change the number.

            See also: DFLOAT+, FLOATS, DF!
            """
        ] =
            Operator(a => a),

        ["DFLOAT+", """
            ( addr1 -- addr2 )

            Changes the address of a 64-bit floating-point number into the address of the next one.

                CREATE PRICES 2 DFLOATS ALLOT
                9.5e PRICES DFLOAT+ DF!
                PRICES DFLOAT+ DF@ F.  \ 9.5

            A floating-point number takes up one address in Ian's Forth, so DFLOAT+ does the same thing as 1+.

            See also: DFLOATS, FLOAT+
            """
        ] =
            Operator(a => a + 1),

        ["SFLOATS", """
            ( n1 -- n2 )

            Changes a number of 32-bit floating-point numbers into the distance between addresses that they cover.

                CREATE PRICES 10 SFLOATS ALLOT

            A floating-point number takes up one address in Ian's Forth, so SFLOATS doesn't change the number.

            See also: SFLOAT+, FLOATS, SF!
            """
        ] =
            Operator(a => a),

        ["SFLOAT+", """
            ( addr1 -- addr2 )

            Changes the address of a 32-bit floating-point number into the address of the next one.

                CREATE PRICES 2 SFLOATS ALLOT
                9.5e PRICES SFLOAT+ SF!
                PRICES SFLOAT+ SF@ F.  \ 9.5

            A floating-point number takes up one address in Ian's Forth, so SFLOAT+ does the same thing as 1+.

            See also: SFLOATS, FLOAT+
            """
        ] =
            Operator(a => a + 1),

        ["FALIGN", """
            ( -- )

            Moves the next free address in memory forward to one where a floating-point number can be stored.

            A floating-point number can be stored at any address in Ian's Forth, so FALIGN does nothing.

            See also: FALIGNED, ALIGN
            """
        ] =
            new(_ => Result.Ok),

        ["FALIGNED", """
            ( addr1 -- addr2 )

            Leaves the first address, starting from addr1, where a floating-point number can be stored.

            A floating-point number can be stored at any address in Ian's Forth, so FALIGNED doesn't change the address.

            See also: FALIGN, ALIGNED
            """
        ] =
            Operator(a => a),

        ["DFALIGN", """
            ( -- )

            Moves the next free address in memory forward to one where a 64-bit floating-point number can be stored.

            A floating-point number can be stored at any address in Ian's Forth, so DFALIGN does nothing.

            See also: DFALIGNED, FALIGN
            """
        ] =
            new(_ => Result.Ok),

        ["DFALIGNED", """
            ( addr1 -- addr2 )

            Leaves the first address, starting from addr1, where a 64-bit floating-point number can be stored.

            A floating-point number can be stored at any address in Ian's Forth, so DFALIGNED doesn't change the address.

            See also: DFALIGN, FALIGNED
            """
        ] =
            Operator(a => a),

        ["SFALIGN", """
            ( -- )

            Moves the next free address in memory forward to one where a 32-bit floating-point number can be stored.

            A floating-point number can be stored at any address in Ian's Forth, so SFALIGN does nothing.

            See also: SFALIGNED, FALIGN
            """
        ] =
            new(_ => Result.Ok),

        ["SFALIGNED", """
            ( addr1 -- addr2 )

            Leaves the first address, starting from addr1, where a 32-bit floating-point number can be stored.

            A floating-point number can be stored at any address in Ian's Forth, so SFALIGNED doesn't change the address.

            See also: SFALIGN, FALIGNED
            """
        ] =
            Operator(a => a),

        // Float definitions
        ["FVARIABLE", """
            ( "name" -- )

            Makes a variable, which holds a floating-point number that you can change.
            The variable's name leaves its address, so use F! to store a number in it and F@ to read it.

                FVARIABLE PRICE
                9.5e PRICE F!
                PRICE F@ F.  \ 9.5

            It holds 0 to start with.

            See also: F@, F!, FVALUE, FCONSTANT, VARIABLE
            """
        ] =
            Defining((state, name) => {
                state.Define(name, new Created(state.Memory.Here) { Source = $"FVARIABLE {name}" });
                state.Memory.Add(0);
            }),

        ["FCONSTANT", """
            ( "name" -- ) ( F: r -- )

            Makes a word that always leaves the same floating-point number.

                1.0936e FCONSTANT YARDS/METER
                100e YARDS/METER F* F.  \ 109.36

            If you need to change the number later, use FVALUE or FVARIABLE.

            See also: FVALUE, FVARIABLE, CONSTANT, PI
            """
        ] =
            Defining((state, name) => {
                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                var value = state.Floats.Pop();
                state.Define(name, FloatConstant(value) with { Source = $"{Number.FormatScientific(value, 17, engineering: false)} FCONSTANT {name}" });
                return Result.Ok;
            }),

        ["FVALUE", """
            ( "name" -- ) ( F: r -- )

            Makes a word that leaves a floating-point number, which you can change with TO.

                9.5e FVALUE PRICE
                PRICE F.  \ 9.5
                12e TO PRICE
                PRICE F.  \ 12.

            Unlike a variable, you don't need F@ to read the number.

            See also: TO, FVARIABLE, FCONSTANT, VALUE
            """
        ] =
            Defining((state, name) => {
                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                state.Define(name, new FloatValue(state.Memory.Here) { Source = $"FVALUE {name}" });
                state.Memory.Add(BitConverter.DoubleToInt64Bits(state.Floats.Pop()));
                return Result.Ok;
            }),

        ["FLITERAL", """
            ( F: r -- )

            Takes a number off the floating-point stack while a definition is being written, and adds it to the definition.
            The number goes on the floating-point stack each time that the definition runs.

                : TAU ( F: -- r )  [ PI 2e F* ] FLITERAL ;
                TAU F.  \ 6.28318530717959

            It can only be used inside a definition.

            See also: LITERAL, [, FCONSTANT
            """
        ] =
            Compiling(state => {
                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                state.Compile(FloatLiteral(state.Floats.Pop()), Effect.PushFloat);
                return Result.Ok;
            }),
    };

    [Inline]
    private static Word FloatStore(Func<double, long> encode) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        var address = stateStack.Pop();

        if (!state.Memory.Contains(address)) {
            return Errors.Address();
        }

        if (state.Floats.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        state.Memory[address] = encode(state.Floats.Pop());
        return Result.Ok;
    });

    private static bool Near(double a, double b, double tolerance) => tolerance switch {
        > 0 => Math.Abs(a - b) < tolerance,
        0 => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b),
        _ => Math.Abs(a - b) < -tolerance * (Math.Abs(a) + Math.Abs(b)),
    };
}
