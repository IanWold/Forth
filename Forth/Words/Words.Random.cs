namespace Forth;

public static partial class Words {
    private static WordSet RandomWords() => new("Random numbers") {
        ["RANDOM", """
            ( -- u )

            Leaves a random number, which can be any number that fits in a cell.

                42 SEED !  RANDOM U.  \ 13679457532755275413

            Use CHOOSE for a random number in a smaller range.
            The numbers are different each time that Ian's Forth starts, unless you store a number in SEED first.

            RANDOM isn't part of the Forth 2012 standard, and in Gforth it takes a number and works like CHOOSE.

            See also: CHOOSE, FRANDOM, SEED
            """
        ] =
            new(state => {
                state.Stack.Push((long)NextRandom(state));
                return Result.Ok;
            }),

        ["CHOOSE", """
            ( u1 -- u2 )

            Leaves a random number from 0 up to u1, not including u1 itself.

                : ROLL-DIE ( -- n )  6 CHOOSE 1+ ;
                42 SEED !  ROLL-DIE . ROLL-DIE . ROLL-DIE .  \ 5 1 2

            It leaves 0 if u1 is 0.

            CHOOSE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, FRANDOM, SHUFFLE, SEED
            """
        ] =
            Take((state, limit) => state.Stack.Push((long)Math.BigMul(NextRandom(state), (ulong)limit, out _))),

        ["FRANDOM", """
            ( F: -- r )

            Leaves a random floating-point number from 0 up to 1, not including 1 itself.

                42 SEED !  FRANDOM F.  \ 0.741564878771823

            Multiply it for a number in another range, so FRANDOM 6E F* is from 0 up to 6.
            It comes from the same generator as RANDOM and CHOOSE, so storing a number in SEED makes it the same each time.

            FRANDOM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FNORMAL, RANDOM, SEED
            """
        ] =
            new(state => {
                state.Floats.Push((NextRandom(state) >> 11) / 9007199254740992.0);
                return Result.Ok;
            }),

        ["FNORMAL", """
            ( F: -- r )

            Leaves a random floating-point number from the normal distribution with a mean of 0 and a standard deviation of 1, as Go's NormFloat64 does.

                42 SEED !  FNORMAL F.  \ 0.41471975043153

            Most of them are near 0: about two in three are from -1 to 1, and fewer than three in a thousand are beyond -3 or 3.
            Multiply and add to get another mean and standard deviation, such as for heights with a mean of 170 and a standard deviation of 8:

                : HEIGHT ( F: -- r )  FNORMAL 8E F* 170E F+ ;

            That suits simulations, and test data that looks like real measurements.
            It comes from the same generator as RANDOM and CHOOSE, so storing a number in SEED makes it the same each time.

            FNORMAL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FRANDOM, FSTDDEV, SEED
            """
        ] =
            new(state => {
                var radius = Math.Sqrt(-2 * Math.Log(((NextRandom(state) >> 11) + 1) / 9007199254740992.0));
                var angle = 2 * Math.PI * ((NextRandom(state) >> 11) / 9007199254740992.0);

                state.Floats.Push(radius * Math.Cos(angle));
                
                return Result.Ok;
            }),

        ["SHUFFLE", """
            ( addr u -- )

            Puts the u cells starting at addr in a random order, where every order is as likely as every other.

                CREATE CARDS  1 , 2 , 3 , 4 , 5 ,
                : .CARDS ( -- )  5 0 DO  CARDS I CELLS + ?  LOOP ;
                42 SEED !  CARDS 5 SHUFFLE  .CARDS  \ 2 3 5 1 4

            It works on a vector's items too, as SORT does.
            It comes from the same generator as RANDOM and CHOOSE, so storing a number in SEED makes the order the same each time.

            SHUFFLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CHOOSE, SORT, SEED
            """
        ] =
            Region((state, address, length) => {
                var cells = state.Memory.Span(address, length);

                for (var i = cells.Length - 1; i > 0; i--) {
                    var j = (int)Math.BigMul(NextRandom(state), (ulong)(i + 1), out _);

                    (cells[i], cells[j]) = (cells[j], cells[i]);
                }
            }),

        ["SEED", """
            ( -- addr )

            Leaves the address of the variable that RANDOM, CHOOSE, FRANDOM, FNORMAL and SHUFFLE use to make random numbers.
            Store a number in it to get the same random numbers each time:

                42 SEED !  100 CHOOSE .  \ 74
                42 SEED !  100 CHOOSE .  \ 74

            Ian's Forth stores a different number in it each time that it starts.
            Every random number changes what's in it.

            SEED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, CHOOSE, FRANDOM, SHUFFLE
            """
        ] =
            Constant(State.Seed),

        ["RANDOM-BYTES", """
            ( u -- addr u )

            Leaves u random bytes from the operating system's secure random number generator.

                16 RANDOM-BYTES >HEX NIP .  \ 32

            Use them for anything that has to be hard to guess, such as a token, a key, or a salt for PBKDF2-SHA256.
            RANDOM and CHOOSE are quicker, and SEED makes them repeat, which suits games and tests, but someone who sees a few of their numbers can work out the rest.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -24 if u is negative.

            RANDOM-BYTES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, UUID, >HEX, >BASE64URL
            """
        ] =
            Take((state, count) => {
                if (count < 0) {
                    return Errors.Argument($"Requires a count of at least 0, not {count}.");
                }

                if (count > Memory.Limit) {
                    return new Error(-59, $"Requires a string of at most {Memory.Limit} characters.");
                }

                var bytes = new byte[count];

                return Entropy.TryFill(bytes) ? PushBytes(state, bytes) : new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
            }),

        ["UUID", """
            ( -- addr u )

            Leaves a new random UUID, a name of 32 hexadecimal digits that no other thing will have, written in groups:

                UUID NIP .  \ 36

            It's version 4, which is random apart from the 4 that starts the third group.
            Use UUID7 for names that sort in the order that they were made, such as keys in a database.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            UUID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UUID7, RANDOM-BYTES
            """
        ] =
            new(state => {
                Span<byte> bytes = stackalloc byte[16];

                if (!Entropy.TryFill(bytes)) {
                    return new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
                }

                bytes[6] = (byte)(bytes[6] & 0x0F | 0x40);
                bytes[8] = (byte)(bytes[8] & 0x3F | 0x80);

                return PushText(state, new Guid(bytes, bigEndian: true).ToString());
            }),

        ["UUID7", """
            ( -- addr u )

            Leaves a new UUID of version 7, which starts with the time in milliseconds, so the names sort in the order they were made.
            That keeps a database's index in order when they're its keys.
            Each one sorts after the one before, even in the same millisecond:

                UUID7 UUID7 COMPARE .  \ -1

            The rest is random, so no other thing will have the same one.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            UUID7 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UUID, RANDOM-BYTES, NOW
            """
        ] =
            new(state => {
                Span<byte> bytes = stackalloc byte[16];

                if (!Entropy.TryFill(bytes)) {
                    return new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
                }

                var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                if (now > state.UuidTime) {
                    state.UuidTime = now;
                    state.UuidCounter = (bytes[6] << 8 | bytes[7]) & 0x7FF;
                }
                else if (++state.UuidCounter > 0xFFF) {
                    state.UuidTime++;
                    state.UuidCounter = 0;
                }

                for (var i = 0; i < 6; i++) {
                    bytes[i] = (byte)(state.UuidTime >> (40 - 8 * i));
                }

                bytes[6] = (byte)(0x70 | state.UuidCounter >> 8);
                bytes[7] = (byte)state.UuidCounter;
                bytes[8] = (byte)(bytes[8] & 0x3F | 0x80);

                return PushText(state, new Guid(bytes, bigEndian: true).ToString());
            }),
    };

    private static ulong NextRandom(State state) {
        ref var seed = ref state.Memory[State.Seed];
        var mixed = (ulong)(seed += unchecked((long)0x9E3779B97F4A7C15));

        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;

        return mixed ^ (mixed >> 31);
    }
}
