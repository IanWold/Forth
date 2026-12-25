using System.Numerics;

namespace Forth;

internal static partial class Words {
    private const int MaxModPowBits = 65536;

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
            ( -- addr u ) ( B: b -- )

            Leaves a big integer as a string, written in the current number base.

                BIG 2 64 B** B>S TYPE  \ 18446744073709551616

            It's the text that B. prints, without the space after it.
            To keep it for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            B>S isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>B?, B., N>S
            """,
            Lifetime.ShortLived()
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

        ["B>BYTES", """
            ( -- addr u ) ( B: b -- )

            Leaves a big integer as bytes, the most significant first, in as few bytes as it takes.

                BIG 65535 B>BYTES >HEX TYPE  \ ffff
                BIG 2 64 B** B>BYTES NIP .  \ 9

            That's how cryptography such as RSA writes big numbers, so the bytes can go to >HEX, >BASE64 or SHA256.
            0 is a single byte of 0.
            It throws exception -24 if the number is negative, and leaves it where it is.

            B>BYTES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BYTES>B, B>S, >HEX, BE@
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                if (state.Bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                if (state.Bigs.Peek().Sign < 0) {
                    return Errors.Argument("Requires a big integer that isn't negative.");
                }

                if (PushBytes(state, state.Bigs.Peek().ToByteArray(isUnsigned: true, isBigEndian: true)) is Error error) {
                    return error;
                }

                state.Bigs.Pop();

                return Result.Ok;
            }),

        ["BYTES>B", """
            ( addr u -- ) ( B: -- b )

            Reads bytes as a big integer, the most significant first, as B>BYTES writes them.

                S" 0100" HEX> BYTES>B B.  \ 256
                S" abc" SHA256 BYTES>B  BIG 1000 BMOD B.  \ 965

            The second example makes a number from a hash, which is how a signature starts.
            No bytes make 0.
            It throws exception -12 if a character is above 255, since it isn't a byte, and exception -11 if the number would have more than 16777215 bits.

            BYTES>B isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B>BYTES, S>B?, HEX>, BE@
            """
        ] =
            Region((state, address, length) => {
                if (ReadBytes(state, address, length, out var bytes) is Error error) {
                    return error;
                }

                var number = new BigInteger(bytes, isUnsigned: true, isBigEndian: true);

                if (number.GetBitLength() > Number.MaxBigBits) {
                    return TooBig();
                }

                state.Bigs.Push(number);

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

            See also: BMODINV, BPRIME?, BMOD, B/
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

            See also: B*, B**MOD, BSQRT, F**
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

        ["B**MOD", """
            ( B: b1 b2 b3 -- b4 )

            Raises b1 to the power b2, modulo b3: it leaves the remainder of b1 to the power b2 divided by b3.

                BIG 4 BIG 13 BIG 497 B**MOD B.  \ 445

            It works out the remainder without making the whole power, so it's quick even when the numbers have hundreds of digits, as they do in cryptography.
            The result is from 0 to one less than b3, even when b1 is negative, as with Python's pow(b1, b2, b3):

                BIG -2 BIG 3 BIG 5 B**MOD B.  \ 2

            It throws exception -24 if b3 isn't above 0 or b2 is negative, or if any of the three numbers has more than 65,536 bits, and leaves all three numbers where they are.
            The limit keeps one B**MOD to a few minutes at most, since the time grows about sevenfold each time the numbers double in length, and above 8,192 bits TIMEOUT-EXECUTE and Ctrl+C stop it partway.
            For a negative power, find the inverse with BMODINV first.

            B**MOD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BMODINV, B**, BMOD
            """
        ] =
            new(state => {
                var bigs = state.Bigs;
                if (bigs.Count < 3) {
                    return Errors.BigsUnderflow(3);
                }

                var modulus = bigs.Peek();

                if (modulus.Sign <= 0) {
                    return Errors.Argument("Requires a modulus above 0.");
                }

                var power = bigs.PeekAt(1);

                if (power.Sign < 0) {
                    return Errors.Argument("Requires a power that isn't negative.");
                }

                var number = bigs.PeekAt(2);
                var bits = Math.Max(Math.Max(number.GetBitLength(), power.GetBitLength()), modulus.GetBitLength());

                if (bits > MaxModPowBits) {
                    return Errors.Argument($"Requires numbers of at most {MaxModPowBits} bits, not {bits}.");
                }

                BigInteger result;

                if (bits <= 8192) {
                    result = BigInteger.ModPow(number, power, modulus);
                }
                else {
                    var start = number % modulus;
                    var digits = power.ToByteArray(isUnsigned: true);

                    result = BigInteger.One % modulus;

                    for (var bit = power.GetBitLength() - 1; bit >= 0; bit--) {
                        result = result * result % modulus;

                        if ((digits[bit >> 3] >> (int)(bit & 7) & 1) != 0) {
                            result = result * start % modulus;
                        }

                        if ((bit & 15) == 0 && state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }
                    }
                }

                return ReplaceBigs(bigs, 3, result.Sign < 0 ? result + modulus : result);
            }),

        ["BMODINV", """
            ( B: b1 b2 -- b3 )

            Leaves the inverse of b1 modulo b2: the number from 0 to one less than b2 that leaves 1 when it's multiplied by b1 and divided by b2.

                BIG 3 BIG 11 BMODINV B.  \ 4

            3 times 4 is 12, which leaves 1 when it's divided by 11.
            It's the same as Python's pow(b1, -1, b2), and RSA uses it to make a private key from a public one.

            It throws exception -24 if b2 isn't above 0, or if b1 has no inverse, which happens when BGCD of the two is more than 1, and leaves both numbers where they are.

            BMODINV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: B**MOD, BGCD, BMOD
            """
        ] =
            new(state => {
                var bigs = state.Bigs;
                if (bigs.Count < 2) {
                    return Errors.BigsUnderflow(2);
                }

                var modulus = bigs.Peek();

                if (modulus.Sign <= 0) {
                    return Errors.Argument("Requires a modulus above 0.");
                }

                var (a, b) = (BigInteger.Remainder(bigs.PeekAt(1), modulus), modulus);
                var (inverse, next) = (BigInteger.One, BigInteger.Zero);

                if (a.Sign < 0) {
                    a += modulus;
                }

                while (!b.IsZero) {
                    var quotient = BigInteger.DivRem(a, b, out var remainder);

                    (a, b) = (b, remainder);
                    (inverse, next) = (next, inverse - quotient * next);
                }

                if (!a.IsOne) {
                    return Errors.Argument("Requires numbers whose greatest common divisor is 1, since there's no inverse otherwise.");
                }

                return ReplaceBigs(bigs, 2, inverse.Sign < 0 ? inverse + modulus : inverse);
            }),

        ["BPRIME?", """
            ( -- flag ) ( B: b -- )

            Leaves true if the big integer is a prime number, which is above 1 and divided by no number but 1 and itself, or false if it isn't.

                BIG 2 127 B** BIG 1 B- BPRIME? .  \ -1
                BIG 561 BPRIME? .  \ 0

            It uses the Miller-Rabin test with the first 13 primes, which is quick even for numbers with hundreds of digits.
            It's always right for numbers below 3317044064679887385961981.
            Above that, a number that isn't prime could pass, but only one made to fool the test, so it suits the random numbers that cryptography looks for primes among.

            BPRIME? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BGCD, B**MOD
            """
        ] =
            new(state => {
                if (state.Bigs.Count < 1) {
                    return Errors.BigsUnderflow(1);
                }

                var number = state.Bigs.Pop();
                ReadOnlySpan<int> bases = [2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41];
                var prime = number > 1;

                foreach (var divisor in bases) {
                    if (prime && number % divisor == 0) {
                        prime = number == divisor;
                        state.Stack.Push(Flag(prime));

                        return Result.Ok;
                    }
                }

                var odd = number - 1;
                var twos = 0;

                while (prime && odd.IsEven) {
                    odd >>= 1;
                    twos++;
                }

                foreach (var witness in bases) {
                    if (!prime) {
                        break;
                    }

                    var x = BigInteger.ModPow(witness, odd, number);

                    if (x.IsOne || x == number - 1) {
                        continue;
                    }

                    prime = false;

                    for (var square = 1; square < twos && !prime; square++) {
                        x = x * x % number;
                        prime = x == number - 1;
                    }
                }

                state.Stack.Push(Flag(prime));

                return Result.Ok;
            }),

        ["BAND", """
            ( B: b1 b2 -- b3 )

            Leaves the bits that are set in both of the top two big integers, as AND does for numbers on the stack.

                BIG %1100 BIG %1010 BAND  2 BASE ! B. DECIMAL  \ 1000

            A negative number has bits set all the way up, as in two's complement, so BIG -1 has every bit set.

            BAND isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BOR, BXOR, BINVERT, AND
            """
        ] =
            BigOperator((a, b) => a & b),

        ["BOR", """
            ( B: b1 b2 -- b3 )

            Leaves the bits that are set in either of the top two big integers, as OR does for numbers on the stack.

                BIG %1100 BIG %1010 BOR  2 BASE ! B. DECIMAL  \ 1110

            BOR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BAND, BXOR, OR
            """
        ] =
            BigOperator((a, b) => a | b),

        ["BXOR", """
            ( B: b1 b2 -- b3 )

            Leaves the bits that are set in one of the top two big integers but not the other, as XOR does for numbers on the stack.

                BIG %1100 BIG %1010 BXOR  2 BASE ! B. DECIMAL  \ 110

            BXOR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BAND, BOR, XOR
            """
        ] =
            BigOperator((a, b) => a ^ b),

        ["BINVERT", """
            ( B: b1 -- b2 )

            Flips every bit of a big integer, as INVERT does for a number on the stack.

                BIG 5 BINVERT B.  \ -6

            A negative number has bits set all the way up, as in two's complement, so the result is the same as BNEGATE and then subtracting 1.

            BINVERT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BAND, BNEGATE, INVERT
            """
        ] =
            BigOperator(a => ~a),

        ["BLSHIFT", """
            ( u -- ) ( B: b1 -- b2 )

            Moves the bits of a big integer u places to the left, which multiplies it by 2 to the power u.

                BIG 1 100 BLSHIFT B.  \ 1267650600228229401496703205376

            Unlike LSHIFT, it doesn't lose the bits that go past the top.
            It throws exception -24 if u is negative, and exception -11 if the result would have more than 16777215 bits.

            BLSHIFT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BRSHIFT, B**, LSHIFT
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

                var shift = state.Stack.Pop();

                if (shift < 0) {
                    return Errors.Argument($"Requires a shift of at least 0, not {shift}.");
                }

                var number = bigs.Peek();

                if (number.IsZero) {
                    return Result.Ok;
                }

                if (number.GetBitLength() + shift > Number.MaxBigBits) {
                    return TooBig();
                }

                return ReplaceBigs(bigs, 1, number << (int)shift);
            }),

        ["BRSHIFT", """
            ( u -- ) ( B: b1 -- b2 )

            Moves the bits of a big integer u places to the right, which divides it by 2 to the power u and rounds down.

                BIG 1000 3 BRSHIFT B.  \ 125
                BIG -7 1 BRSHIFT B.  \ -4

            A negative number rounds toward negative infinity, as it does with ARSHIFT, so -7 becomes -4 where B/ would leave -3.
            It throws exception -24 if u is negative.

            BRSHIFT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BLSHIFT, B/, ARSHIFT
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

                var shift = state.Stack.Pop();

                if (shift < 0) {
                    return Errors.Argument($"Requires a shift of at least 0, not {shift}.");
                }

                bigs.Push(bigs.Pop() >> (int)Math.Min(shift, int.MaxValue));

                return Result.Ok;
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

    [Inline]
    private static Word Bigs(int depth, Action<Stack<BigInteger>> action) => new(state => {
        if (state.Bigs.Count < depth) {
            return Errors.BigsUnderflow(depth);
        }

        action(state.Bigs);

        return Result.Ok;
    });

    [Inline]
    private static Word BigOperator(Func<BigInteger, BigInteger> operation) => new(state => {
        var bigs = state.Bigs;
        if (bigs.Count < 1) {
            return Errors.BigsUnderflow(1);
        }

        bigs.Push(operation(bigs.Pop()));

        return Result.Ok;
    });

    [Inline]
    private static Word BigOperator(Func<BigInteger, BigInteger, BigInteger> operation) => new(state => {
        var bigs = state.Bigs;
        if (bigs.Count < 2) {
            return Errors.BigsUnderflow(2);
        }

        return ReplaceBigs(bigs, 2, operation(bigs.PeekAt(1), bigs.Peek()));
    });

    [Inline]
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

    [Inline]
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
