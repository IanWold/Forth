using System.Numerics;

namespace Forth;

public static partial class Words {
    private static WordSet BigWords() => new("Big integers") {
        ["BIG", """
            ( "digits" -- ) ( B: -- b )

            Reads the number that follows it, however many digits it has, and puts it on the big-integer stack.

                BIG 123456789012345678901234567890 B.  \ 123456789012345678901234567890

            Big integers have their own stack, as floating-point numbers do, and the words for them start with B.
            They can have up to 16777215 bits, which is about 5 million decimal digits, so they never wrap around the way numbers on the stack do:

                BIG 9223372036854775807 BIG 1 B+ B.  \ 9223372036854775808

            Arithmetic that would make a bigger number throws exception -11.

            The ok line shows the big-integer stack after B:, and shortens numbers with more than 20 digits.

            BIG reads the digits in the current number base, and a - in front makes the number negative.
            As with other numbers, #, $ or % in front means decimal, hexadecimal or binary, whatever the base is.
            It throws exception -24 if what follows isn't a number.

            Inside a definition, BIG adds the number to the definition, and the number goes on the big-integer stack each time the definition runs:

                : GOOGOL ( B: -- b )  BIG 10 100 B** ;
                GOOGOL B>S NIP .  \ 101

            BIG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BIG, S>B?, B., BIG>
            """
        ] =
            Immediate(state => {
                var token = state.Tokens.Next();
                if (token.IsEmpty) {
                    return new Error(Errors.EmptyName, "Requires a number.");
                }

                if (!Number.TryParse(token, state.Radix, out BigInteger value)) {
                    return Errors.Argument($"Unable to read {token} as a number.");
                }

                return Perform(
                    state,
                    bigState => {
                        bigState.Bigs.Push(value);
                        return Result.Ok;
                    },
                    Effect.None
                );
            }),

        [">BIG", """
            ( n -- ) ( B: -- b )

            Moves a number from the stack to the big-integer stack.

                5 >BIG BIG 10 B* B.  \ 50

            >BIG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BIG>, BIG
            """
        ] =
            Take((state, value) => state.Bigs.Push(value)),

        ["BIG>", """
            ( -- n ) ( B: b -- )

            Moves a number from the big-integer stack to the stack.

                BIG 42 BIG> .  \ 42

            It throws exception -11 if the number doesn't fit in a cell, which holds numbers from -9223372036854775808 to 9223372036854775807.
            The number stays on the big-integer stack when that happens.

            BIG> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BIG, B>S
            """
        ] =
            new(state => {
                var bigs = state.Bigs;
                if (bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                if (bigs.Peek() < long.MinValue || bigs.Peek() > long.MaxValue) {
                    return new Error(Errors.OutOfRange, "Requires a big integer that fits in a cell.");
                }

                state.Stack.Push((long)bigs.Pop());

                return Result.Ok;
            }),

        ["B.", """
            ( B: b -- )

            Prints a big integer in the current number base, followed by a space.

                BIG 2 100 B** B.  \ 1267650600228229401496703205376
                BIG 255 HEX B. DECIMAL  \ FF

            B. isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B>S, BIG, .
            """
        ] =
            new(state => {
                if (state.Bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                state.Output.Write($"{Number.Format(state.Bigs.Pop(), radix)} ");

                return Result.Ok;
            }),

        ["B>S", """
            ( B: b -- ) ( -- addr u )

            Leaves a big integer as a string, written in the current number base.

                BIG 2 64 B** B>S TYPE  \ 18446744073709551616

            It's the text that B. prints, without the space after it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            B>S isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>B?, B., N>S
            """
        ] =
            new(state => {
                if (state.Bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                if (state.Transient(Number.Format(state.Bigs.Peek(), radix), out var address, out var length) is Error error) {
                    return error;
                }

                state.Bigs.Pop();
                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["S>B?", """
            ( addr u -- flag ) ( B: -- b )

            Reads a big integer from a string, written in the current number base.
            It leaves -1 and puts the number on the big-integer stack if the whole string is a number, or leaves 0 and puts 0 there if it isn't.

                S" 123456789012345678901234567890" S>B? . B.  \ -1 123456789012345678901234567890
                S" 12x" S>B? . B.  \ 0 0

            It reads numbers the way BIG does, so a - in front makes the number negative, and #, $ or % in front means decimal, hexadecimal or binary.
            Use it to read big integers from a file or from what the user types, where BIG can't reach them.

            S>B? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B>S, BIG, S>N?
            """
        ] =
            Text((state, text) => {
                var isNumber = Number.TryParse(text, state.Radix, out BigInteger value);

                state.Bigs.Push(value);
                state.Stack.Push(Flag(isNumber));

                return Result.Ok;
            }),

        ["B+", """
            ( B: b1 b2 -- b3 )

            Adds the top two big integers.

                BIG 99999999999999999999 BIG 1 B+ B.  \ 100000000000000000000

            B+ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B-, B*, +
            """
        ] =
            BigOperator((a, b) => a + b),

        ["B-", """
            ( B: b1 b2 -- b3 )

            Subtracts the top big integer from the one below it.

                BIG 10 BIG 3 B- B.  \ 7

            B- isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B+, BNEGATE, -
            """
        ] =
            BigOperator((a, b) => a - b),

        ["B*", """
            ( B: b1 b2 -- b3 )

            Multiplies the top two big integers.

                BIG 123456789 BIG 987654321 B* B.  \ 121932631112635269

            B* isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B/, B**, *
            """
        ] =
            BigOperator((a, b) => a * b),

        ["B/", """
            ( B: b1 b2 -- b3 )

            Divides b1 by b2, and leaves the whole part of the result.
            It rounds toward zero, as / does.

                BIG 7 BIG 2 B/ B.  \ 3
                BIG -7 BIG 2 B/ B.  \ -3

            It throws exception -10 if b2 is 0, and leaves both numbers where they are.

            B/ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BMOD, B*, /
            """
        ] =
            BigDividing(BigInteger.Divide),

        ["BMOD", """
            ( B: b1 b2 -- b3 )

            Divides b1 by b2, and leaves the remainder.
            The remainder has the same sign as b1, so B/ and BMOD agree with each other, as / and MOD do.

                BIG 7 BIG 3 BMOD B.  \ 1
                BIG -7 BIG 3 BMOD B.  \ -1

            It throws exception -10 if b2 is 0, and leaves both numbers where they are.

            BMOD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B/, MOD
            """
        ] =
            BigDividing(BigInteger.Remainder),

        ["BNEGATE", """
            ( B: b1 -- b2 )

            Changes the sign of a big integer.

                BIG 5 BNEGATE B.  \ -5

            BNEGATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BABS, NEGATE
            """
        ] =
            BigOperator(a => -a),

        ["BABS", """
            ( B: b1 -- b2 )

            Leaves the size of a big integer, without its sign.

                BIG -5 BABS B.  \ 5

            BABS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BNEGATE, ABS
            """
        ] =
            BigOperator(BigInteger.Abs),

        ["BGCD", """
            ( B: b1 b2 -- b3 )

            Leaves the greatest common divisor of two big integers, which is the largest number that divides both of them.

                BIG 12 BIG 18 BGCD B.  \ 6

            It's never negative, and it's 0 only if both numbers are 0.

            BGCD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BMOD, B/
            """
        ] =
            BigOperator(BigInteger.GreatestCommonDivisor),

        ["BSQRT", """
            ( B: b1 -- b2 )

            Leaves the square root of a big integer, rounded down to a whole number.

                BIG 17 BSQRT B.  \ 4
                BIG 2 200 B** BSQRT B.  \ 1267650600228229401496703205376

            It throws exception -24 if the number is negative, and leaves it where it is.

            BSQRT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B**, FSQRT
            """
        ] =
            new(state => {
                var bigs = state.Bigs;
                if (bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                if (bigs.Peek().Sign < 0) {
                    return Errors.Argument("Requires a big integer that isn't negative.");
                }

                var square = bigs.Pop();

                if (square < 2) {
                    bigs.Push(square);
                    return Result.Ok;
                }

                var root = BigInteger.One << (int)((square.GetBitLength() + 1) / 2);

                while (true) {
                    var next = (root + square / root) >> 1;

                    if (next >= root) {
                        break;
                    }

                    root = next;
                }

                bigs.Push(root);

                return Result.Ok;
            }),

        ["B**", """
            ( u -- ) ( B: b1 -- b2 )

            Raises a big integer to the power u.

                BIG 2 100 B** B.  \ 1267650600228229401496703205376
                BIG -3 3 B** B.  \ -27

            Any number to the power 0 is 1.
            It throws exception -24 if u is above 2147483647, and exception -11 if the result would have more than 16777215 bits.
            It checks that before it starts, so it doesn't spend a long time on a number it can't keep.

            B** isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B*, BSQRT, F**
            """
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var bigs = state.Bigs;
                if (bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                var power = state.Stack.Pop();

                if (power is < 0 or > int.MaxValue) {
                    return Errors.Argument("Requires a power from 0 to 2147483647.");
                }

                var number = bigs.Peek();

                if (power * BigInteger.Log(BigInteger.Abs(number), 2) > Number.MaxBigBits + 1) {
                    return TooBig();
                }

                return ReplaceBigs(bigs, 1, BigInteger.Pow(number, (int)power));
            }),

        ["B=", """
            ( -- flag ) ( B: b1 b2 -- )

            Leaves -1 if the top two big integers are equal, or 0 if they aren't.

                BIG 5 BIG 5 B= .  \ -1
                BIG 5 BIG 6 B= .  \ 0

            B= isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B<, B0=, =
            """
        ] =
            BigComparison((a, b) => a == b),

        ["B<", """
            ( -- flag ) ( B: b1 b2 -- )

            Leaves -1 if b1 is less than b2, or 0 if it isn't.

                BIG 2 BIG 3 B< .  \ -1
                BIG 3 BIG 2 B< .  \ 0

            B< isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B=, B0=, <
            """
        ] =
            BigComparison((a, b) => a < b),

        ["B0=", """
            ( -- flag ) ( B: b -- )

            Leaves -1 if the top big integer is 0, or 0 if it isn't.

                BIG 0 B0= .  \ -1
                BIG 7 B0= .  \ 0

            B0= isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B=, 0=
            """
        ] =
            new(state => {
                if (state.Bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                state.Stack.Push(Flag(state.Bigs.Pop().IsZero));

                return Result.Ok;
            }),

        ["BDUP", """
            ( B: b -- b b )

            Copies the top big integer.

                BIG 3 BDUP B* B.  \ 9

            BDUP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BOVER, BDROP, DUP
            """
        ] =
            Bigs(1, bigs => bigs.Push(bigs.Peek())),

        ["BDROP", """
            ( B: b -- )

            Removes the top big integer.

                BIG 1 BIG 2 BDROP B.  \ 1

            BDROP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BDUP, BDEPTH, DROP
            """
        ] =
            Bigs(1, bigs => bigs.Pop()),

        ["BSWAP", """
            ( B: b1 b2 -- b2 b1 )

            Swaps the top two big integers.

                BIG 1 BIG 2 BSWAP B. B.  \ 1 2

            BSWAP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BOVER, BROT, SWAP
            """
        ] =
            Bigs(2, bigs => {
                var b = bigs.Pop();
                var a = bigs.Pop();

                bigs.Push(b);
                bigs.Push(a);
            }),

        ["BOVER", """
            ( B: b1 b2 -- b1 b2 b1 )

            Copies the second big integer to the top.

                BIG 1 BIG 2 BOVER B. B. B.  \ 1 2 1

            BOVER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BDUP, BSWAP, OVER
            """
        ] =
            Bigs(2, bigs => bigs.Push(bigs.PeekAt(1))),

        ["BROT", """
            ( B: b1 b2 b3 -- b2 b3 b1 )

            Moves the third big integer to the top.

                BIG 1 BIG 2 BIG 3 BROT B. B. B.  \ 1 3 2

            BROT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BSWAP, BOVER, ROT
            """
        ] =
            Bigs(3, bigs => {
                var c = bigs.Pop();
                var b = bigs.Pop();
                var a = bigs.Pop();

                bigs.Push(b);
                bigs.Push(c);
                bigs.Push(a);
            }),

        ["BDEPTH", """
            ( -- n )

            Counts the numbers on the big-integer stack.

                BIG 1 BIG 2 BDEPTH .  \ 2

            BDEPTH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BDROP, DEPTH, FDEPTH
            """
        ] =
            new(state => {
                state.Stack.Push(state.Bigs.Count);
                return Result.Ok;
            }),
    };

    private static Word Bigs(int depth, Action<Stack<BigInteger>> action) => new(state => {
        if (state.Bigs.Count < depth) {
            return Errors.BigsUnderflow(depth);
        }

        action(state.Bigs);

        return Result.Ok;
    });

    private static Word BigOperator(Func<BigInteger, BigInteger> operation) =>
        Bigs(1, bigs => bigs.Push(operation(bigs.Pop())));

    private static Word BigOperator(Func<BigInteger, BigInteger, BigInteger> operation) => new(state => {
        var bigs = state.Bigs;
        if (bigs.Count < 2) {
            return Errors.BigsUnderflow(2);
        }

        return ReplaceBigs(bigs, 2, operation(bigs.PeekAt(1), bigs.Peek()));
    });

    private static Word BigDividing(Func<BigInteger, BigInteger, BigInteger> operation) => new(state => {
        var bigs = state.Bigs;
        if (bigs.Count < 2) {
            return Errors.BigsUnderflow(2);
        }

        if (bigs.Peek().IsZero) {
            return DivisionByZero();
        }

        return ReplaceBigs(bigs, 2, operation(bigs.PeekAt(1), bigs.Peek()));
    });

    private static Result ReplaceBigs(Stack<BigInteger> bigs, int count, BigInteger result) {
        if (result.GetBitLength() > Number.MaxBigBits) {
            return TooBig();
        }

        for (var index = 0; index < count; index++) {
            bigs.Pop();
        }

        bigs.Push(result);

        return Result.Ok;
    }

    private static Error TooBig() =>
        new(Errors.OutOfRange, $"Requires a result of at most {Number.MaxBigBits} bits.");

    private static Word BigComparison(Func<BigInteger, BigInteger, bool> comparison) => new(state => {
        var bigs = state.Bigs;
        if (bigs.Count < 2) {
            return Errors.BigsUnderflow(2);
        }

        var b = bigs.Pop();

        state.Stack.Push(Flag(comparison(bigs.Pop(), b)));

        return Result.Ok;
    });
}
