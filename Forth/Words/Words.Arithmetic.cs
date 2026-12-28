using System.Buffers.Binary;
using System.Numerics;

namespace Forth;

internal static partial class Words {
    private static WordSet ArithmeticWords() => new("Arithmetic") {
        // Constants
        ["TRUE", """
            ( -- flag )

            Leaves the number that means true, which is -1.

                TRUE .  \ -1

            This is what comparisons leave when they're true.
            Words that test a flag, such as IF, count any number except 0 as true.

            See also: FALSE, IF, 0<>
            """
        ] =
            Constant(Flag(true)),

        ["FALSE", """
            ( -- flag )

            Leaves the number that means false, which is 0.

                FALSE .  \ 0

            See also: TRUE, IF, 0=
            """
        ] =
            Constant(Flag(false)),

        // Arithmetic
        ["+", """
            ( n1 n2 -- n3 )

            Adds two numbers.

                2 3 + .  \ 5

            Numbers are 64 bits, and a result that's too big wraps around to the other end of the range.

            See also: -, 1+, +!, D+, F+
            """
        ] =
            Operator((a, b) => a + b),

        ["-", """
            ( n1 n2 -- n3 )

            Subtracts the top number on the stack from the one below it.

                10 3 - .  \ 7

            See also: +, 1-, NEGATE, D-, F-
            """
        ] =
            Operator((a, b) => a - b),

        ["*", """
            ( n1 n2 -- n3 )

            Multiplies two numbers.

                6 7 * .  \ 42

            Numbers are 64 bits, and a result that's too big loses its highest digits.
            M* keeps all of them.

            See also: /, */, M*, 2*, F*
            """
        ] =
            Operator((a, b) => a * b),

        ["/", """
            ( n1 n2 -- n3 )

            Divides the second number on the stack by the top one, and leaves the whole part of the result.

                17 5 / .  \ 3

            The result is rounded toward zero, so negative results are rounded up:

                -17 5 / .  \ -3

            It throws exception -10 if n2 is 0.

            See also: MOD, /MOD, */, F/, FM/MOD
            """
        ] =
            Dividing(Quotient),

        ["MOD", """
            ( n1 n2 -- n3 )

            Divides the second number on the stack by the top one, and leaves the remainder.

                17 5 MOD .  \ 2

            The remainder has the same sign as n1:

                -17 5 MOD .  \ -2

            It throws exception -10 if n2 is 0.

            See also: /, /MOD, FM/MOD
            """
        ] =
            Dividing(Remainder),

        ["1+", """
            ( n1 -- n2 )

            Adds 1 to a number.

                5 1+ .  \ 6

            See also: 1-, +, CELL+
            """
        ] =
            Operator(a => a + 1),

        ["1-", """
            ( n1 -- n2 )

            Subtracts 1 from a number.

                5 1- .  \ 4

            See also: 1+, -
            """
        ] =
            Operator(a => a - 1),

        ["UNDER+", """
            ( n1 x n2 -- n3 x )

            Adds n2 to the item below x.

                5 10 1 UNDER+ .S 2DROP  \ <2> 6 10

            Use it to add to a total or a count that's under the item you're working with.
            This adds a price to a total and counts it, keeping the count on top:

                : ADD ( total count price -- total2 count2 )  UNDER+ 1+ ;
                0 0  250 ADD  199 ADD  .S  \ <2> 449 2

            UNDER+ is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            ROT + SWAP does the same thing and works in every Forth.

            See also: +, +!, >R
            """
        ] =
            Require(3, s => {
                var n = s.Pop();
                s[1] += n;
            }),

        ["2*", """
            ( n1 -- n2 )

            Doubles a number.

                5 2* .  \ 10

            See also: 2/, LSHIFT, D2*
            """
        ] =
            Operator(a => a << 1),

        ["2/", """
            ( n1 -- n2 )

            Halves a number.

                10 2/ .  \ 5

            The result is rounded down, which is different from 2 / for negative numbers:

                -7 2/ .  \ -4
                -7 2 / .  \ -3

            See also: 2*, RSHIFT, /, D2/
            """
        ] =
            Operator(a => a >> 1),

        ["NEGATE", """
            ( n1 -- n2 )

            Changes the sign of a number.

                5 NEGATE .  \ -5
                -5 NEGATE .  \ 5

            See also: ABS, INVERT, DNEGATE, FNEGATE
            """
        ] =
            Operator(a => -a),

        ["ABS", """
            ( n -- u )

            Leaves the absolute value of a number, which is the number without its sign.

                -5 ABS .  \ 5
                5 ABS .  \ 5

            See also: NEGATE, DABS, FABS
            """
        ] =
            Operator(a => a < 0 ? -a : a),

        ["MIN", """
            ( n1 n2 -- n3 )

            Leaves the smaller of two numbers.

                3 8 MIN .  \ 3

            Use it to stop a number from going above a limit.

            See also: MAX, CLAMP, DMIN, FMIN
            """
        ] =
            Operator(Math.Min),

        ["MAX", """
            ( n1 n2 -- n3 )

            Leaves the larger of two numbers.

                3 8 MAX .  \ 8

            Use it to stop a number from going below a limit.

            See also: MIN, CLAMP, DMAX, FMAX
            """
        ] =
            Operator(Math.Max),

        ["/MOD", """
            ( n1 n2 -- n3 n4 )

            Divides the second number on the stack by the top one, and leaves both the remainder n3 and the quotient n4.

                17 5 /MOD .S  \ <2> 2 3

            This turns a number of minutes into hours and minutes:

                : .TIME ( n -- )  60 /MOD . ." hours " . ." minutes" ;
                200 .TIME  \ 3 hours 20 minutes

            It throws exception -10 if n2 is 0.

            See also: /, MOD, */MOD, FM/MOD
            """
        ] =
            Require((s, b, a) => {
                if (b == 0) {
                    return DivisionByZero();
                }

                s.Push(Remainder(a, b), Quotient(a, b));

                return Result.Ok;
            }),

        ["*/", """
            ( n1 n2 n3 -- n4 )

            Multiplies n1 by n2, then divides by n3.

            Use it to multiply by a fraction.
            This finds 15% of 200:

                200 15 100 */ .  \ 30

            The result of the multiplication can be bigger than an ordinary number, so this is safer than using * and then /.
            It throws exception -10 if n3 is 0.

            See also: */MOD, *, /, M*/
            """
        ] =
            Require((s, c, b, a) => {
                if (c == 0) {
                    return DivisionByZero();
                }

                var high = Math.BigMul(a, b, out var low);

                s.Push(high == low >> 63 ? Quotient(low, c) : (long)((Int128)a * b / c));

                return Result.Ok;
            }),

        ["*/MOD", """
            ( n1 n2 n3 -- n4 n5 )

            Multiplies n1 by n2, then divides by n3, and leaves both the remainder n4 and the quotient n5.

                10 7 4 */MOD .S  \ <2> 2 17

            The result of the multiplication can be bigger than an ordinary number, so this is safer than using * and then /MOD.
            It throws exception -10 if n3 is 0.

            See also: */, /MOD
            """
        ] =
            Require((s, c, b, a) => {
                if (c == 0) {
                    return DivisionByZero();
                }

                var high = Math.BigMul(a, b, out var low);
                if (high == low >> 63) {
                    s.Push(Remainder(low, c), Quotient(low, c));
                    return Result.Ok;
                }

                var product = (Int128)a * b;

                s.Push((long)(product % c), (long)(product / c));

                return Result.Ok;
            }),

        // Comparison
        ["=", """
            ( x1 x2 -- flag )

            Tests whether two items are equal.
            It leaves -1 if they are, or 0 if they aren't.

                3 3 = .  \ -1
                3 4 = .  \ 0

            To compare strings, use COMPARE.

            See also: <>, 0=, D=, F=, COMPARE
            """
        ] =
            Predicate((a, b) => a == b),

        ["<>", """
            ( x1 x2 -- flag )

            Tests whether two items are different.
            It leaves -1 if they are, or 0 if they're equal.

                3 4 <> .  \ -1
                3 3 <> .  \ 0

            See also: =, 0<>, F<>
            """
        ] =
            Predicate((a, b) => a != b),

        ["<", """
            ( n1 n2 -- flag )

            Tests whether the second number on the stack is less than the top one.
            It leaves -1 if it is, or 0 if it isn't.

                3 5 < .  \ -1
                5 3 < .  \ 0

            See also: >, <=, U<, 0<, WITHIN
            """
        ] =
            Predicate((a, b) => a < b),

        [">", """
            ( n1 n2 -- flag )

            Tests whether the second number on the stack is greater than the top one.
            It leaves -1 if it is, or 0 if it isn't.

                5 3 > .  \ -1
                3 5 > .  \ 0

            See also: <, >=, U>, 0>
            """
        ] =
            Predicate((a, b) => a > b),

        ["<=", """
            ( n1 n2 -- flag )

            Tests whether the second number on the stack is less than or equal to the top one.
            It leaves -1 if it is, or 0 if it isn't.

                3 5 <= .  \ -1
                5 5 <= .  \ -1

            <= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            > 0= does the same thing and works in every Forth.

            See also: >=, <, =
            """
        ] =
            Predicate((a, b) => a <= b),

        [">=", """
            ( n1 n2 -- flag )

            Tests whether the second number on the stack is greater than or equal to the top one.
            It leaves -1 if it is, or 0 if it isn't.

                5 3 >= .  \ -1
                5 5 >= .  \ -1

            >= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            < 0= does the same thing and works in every Forth.

            See also: <=, >, =
            """
        ] =
            Predicate((a, b) => a >= b),

        ["U<", """
            ( u1 u2 -- flag )

            Tests whether the second number on the stack is less than the top one, when both are unsigned.
            It leaves -1 if it is, or 0 if it isn't.

                3 5 U< .  \ -1

            Unsigned numbers are never negative, so a number that's negative for < is very large for U<:

                -1 5 U< .  \ 0

            See also: U>, <, U., WITHIN
            """
        ] =
            Predicate((a, b) => (ulong)a < (ulong)b),

        ["U>", """
            ( u1 u2 -- flag )

            Tests whether the second number on the stack is greater than the top one, when both are unsigned.
            It leaves -1 if it is, or 0 if it isn't.

                5 3 U> .  \ -1

            Unsigned numbers are never negative, so a number that's negative for > is very large for U>:

                -1 5 U> .  \ -1

            See also: U<, >, U.
            """
        ] =
            Predicate((a, b) => (ulong)a > (ulong)b),

        ["0=", """
            ( x -- flag )

            Tests whether an item is zero.
            It leaves -1 if it is, or 0 if it isn't.

                0 0= .  \ -1
                5 0= .  \ 0

            Zero means false, so this also reverses a flag.
            This tests that 3 is not less than 5:

                3 5 < 0= .  \ 0

            See also: 0<>, INVERT, =
            """
        ] =
            Predicate(a => a == 0),

        ["0<>", """
            ( x -- flag )

            Tests whether an item is anything other than zero.
            It leaves -1 if it is, or 0 if the item is zero.

                5 0<> .  \ -1
                0 0<> .  \ 0

            Use it to turn any number into a proper flag.

            See also: 0=, <>, TRUE
            """
        ] =
            Predicate(a => a != 0),

        ["0<", """
            ( n -- flag )

            Tests whether a number is negative.
            It leaves -1 if it is, or 0 if it isn't.

                -5 0< .  \ -1
                5 0< .  \ 0

            See also: 0>, 0=, <
            """
        ] =
            Predicate(a => a < 0),

        ["0>", """
            ( n -- flag )

            Tests whether a number is greater than zero.
            It leaves -1 if it is, or 0 if it isn't.

                5 0> .  \ -1
                0 0> .  \ 0

            See also: 0<, 0=, >
            """
        ] =
            Predicate(a => a > 0),

        // Logic
        ["AND", """
            ( x1 x2 -- x3 )

            Combines two numbers, keeping only the bits that are set in both of them.

                %1100 %1010 AND .  \ 8

            With flags, the result is true if both are true:

                5 3 > 5 10 < AND .  \ -1

            See also: OR, XOR, INVERT
            """
        ] =
            Operator((a, b) => a & b),

        ["OR", """
            ( x1 x2 -- x3 )

            Combines two numbers, keeping the bits that are set in either of them.

                %1100 %1010 OR .  \ 14

            With flags, the result is true if at least one is true:

                5 10 > 5 3 > OR .  \ -1

            See also: AND, XOR, INVERT
            """
        ] =
            Operator((a, b) => a | b),

        ["XOR", """
            ( x1 x2 -- x3 )

            Combines two numbers, keeping the bits that are set in one of them but not in both.

                %1100 %1010 XOR .  \ 6

            With flags, the result is true if exactly one is true:

                TRUE TRUE XOR .  \ 0

            See also: AND, OR, INVERT
            """
        ] =
            Operator((a, b) => a ^ b),

        ["INVERT", """
            ( x1 -- x2 )

            Reverses every bit of a number.

                0 INVERT .  \ -1
                5 INVERT .  \ -6

            To change the sign of a number, use NEGATE.
            To reverse a flag that might be a number other than 0 and -1, use 0=.

            See also: NEGATE, 0=, AND
            """
        ] =
            Operator(a => ~a),

        ["LSHIFT", """
            ( x1 u -- x2 )

            Moves the bits of a number u places to the left, filling in with zeros.
            Each place doubles the number.

                1 4 LSHIFT .  \ 16

            It throws exception -24 if u isn't from 0 to 63.

            See also: RSHIFT, 2*
            """
        ] =
            Shift((a, n) => a << n),

        ["RSHIFT", """
            ( x1 u -- x2 )

            Moves the bits of a number u places to the right, filling in with zeros.
            Each place halves the number, as long as it isn't negative.

                16 2 RSHIFT .  \ 4

            To halve a negative number, use 2/ instead.
            It throws exception -24 if u isn't from 0 to 63.

            See also: LSHIFT, 2/
            """
        ] =
            Shift((a, n) => (long)((ulong)a >> n)),

        ["ARSHIFT", """
            ( n1 u -- n2 )

            Moves the bits of a number u places to the right, filling in with copies of its sign bit, so a negative number stays negative.
            Each place halves the number, rounding down.

                -16 2 ARSHIFT .  \ -4
                16 2 ARSHIFT .  \ 4

            RSHIFT fills in with zeros instead, which makes a negative number very large.
            It throws exception -24 if u isn't from 0 to 63.

            ARSHIFT is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RSHIFT, 2/, LSHIFT
            """
        ] =
            Shift((a, n) => a >> n),

        ["ROL", """
            ( x1 u -- x2 )

            Moves the bits of a number u places to the left, and puts the bits that fall off the top back in at the bottom.

                1 4 ROL .  \ 16
                $8000000000000001 1 ROL .  \ 3

            It throws exception -24 if u isn't from 0 to 63.

            ROL is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ROR, LSHIFT
            """
        ] =
            Shift((a, n) => (long)BitOperations.RotateLeft((ulong)a, n)),

        ["ROR", """
            ( x1 u -- x2 )

            Moves the bits of a number u places to the right, and puts the bits that fall off the bottom back in at the top.

                16 4 ROR .  \ 1
                1 1 ROR HEX.  \ $8000000000000000

            It throws exception -24 if u isn't from 0 to 63.

            ROR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ROL, RSHIFT
            """
        ] =
            Shift((a, n) => (long)BitOperations.RotateRight((ulong)a, n)),

        ["POPCOUNT", """
            ( x -- n )

            Counts the bits of a number that are 1.

                7 POPCOUNT .  \ 3
                -1 POPCOUNT .  \ 64

            POPCOUNT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLZ, CTZ, AND
            """
        ] =
            Operator(a => BitOperations.PopCount((ulong)a)),

        ["CLZ", """
            ( x -- n )

            Counts the bits that are 0 at the top of a number, above its highest bit that's 1.

                1 CLZ .  \ 63
                -1 CLZ .  \ 0

            It leaves 64 for 0, which has no bits that are 1.
            64 minus CLZ is how many bits it takes to write a number that isn't negative:

                255 CLZ 64 SWAP - .  \ 8

            CLZ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CTZ, POPCOUNT
            """
        ] =
            Operator(a => BitOperations.LeadingZeroCount((ulong)a)),

        ["CTZ", """
            ( x -- n )

            Counts the bits that are 0 at the bottom of a number, below its lowest bit that's 1.

                8 CTZ .  \ 3
                12 CTZ .  \ 2

            It leaves 64 for 0, which has no bits that are 1.
            For any other number, it's how many times the number can be halved before it's odd.

            CTZ is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLZ, POPCOUNT
            """
        ] =
            Operator(a => BitOperations.TrailingZeroCount((ulong)a)),

        ["BYTE-SWAP", """
            ( x1 -- x2 )

            Reverses the order of the 8 bytes in a number, so that its lowest byte becomes its highest.

                $0102030405060708 BYTE-SWAP HEX.  \ $807060504030201

            It's for numbers from files and other computers that keep their bytes in the opposite order.

            BYTE-SWAP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ROL, ROR, RSHIFT
            """
        ] =
            Operator(a => BinaryPrimitives.ReverseEndianness(a)),

        // Utilities
        ["CLAMP", """
            ( n1 n2 n3 -- n4 )

            Keeps n1 within a range, from n2 to n3.
            A number below the range becomes n2, and a number above it becomes n3.

                15 0 10 CLAMP .  \ 10
                -5 0 10 CLAMP .  \ 0
                7 0 10 CLAMP .  \ 7

            It throws exception -24 if n2 is greater than n3.

            CLAMP isn't part of the Forth 2012 standard.
            ROT MIN MAX does the same thing and works in every Forth.

            See also: MIN, MAX, WITHIN
            """
        ] =
            Require((s, max, min, x) => {
                if (min > max) {
                    return Errors.Argument("Requires min <= max.");
                }

                s.Push(Math.Clamp(x, min, max));

                return Result.Ok;
            }),

        ["WITHIN", """
            ( n1 n2 n3 -- flag )

            Tests whether n1 is in a range that starts at n2 and ends just before n3.
            It leaves -1 if it is, or 0 if it isn't.

                5 1 10 WITHIN .  \ -1
                10 1 10 WITHIN .  \ 0

            It works for both signed and unsigned numbers.

            See also: CLAMP, <, U<
            """
        ] =
            Require((s, high, low, x) => s.Push(Flag((ulong)(x - low) < (ulong)(high - low)))),
    };
}
