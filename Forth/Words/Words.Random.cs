namespace Forth;

internal static partial class Words {
    private static WordSet RandomWords() => new("Random numbers") {
        ["rnd", """
            ( -- u )

            Leaves a random number, which can be any number that fits in a cell.

                42 SEED!  RND U.  \ 13679457532755275413

            Use RANDOM for a random number in a smaller range.
            The numbers are different each time that Ian's Forth starts, unless you set the seed with SEED! first.

            RND is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, FRANDOM, SEED!
            """
        ] =
            new(state => {
                state.Stack.Push((long)NextRandom(state));
                return Result.Ok;
            }),

        ["random", """
            ( u1 -- u2 )

            Leaves a random number from 0 up to u1, not including u1 itself.

                : ROLL-DIE ( -- n )  6 RANDOM 1+ ;
                42 SEED!  ROLL-DIE . ROLL-DIE . ROLL-DIE .  \ 5 1 2

            It leaves 0 if u1 is 0.

            RANDOM is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RND, FRANDOM, SHUFFLE, SEED!
            """
        ] =
            Take((state, limit) => state.Stack.Push((long)Math.BigMul(NextRandom(state), (ulong)limit, out _))),

        ["frandom", """
            ( F: -- r )

            Leaves a random floating-point number from 0 up to 1, not including 1 itself.

                42 SEED!  FRANDOM F.  \ 0.741564878771823

            Multiply it for a number in another range, so FRANDOM 6E F* is from 0 up to 6.
            It comes from the same generator as RND and RANDOM, so setting the seed with SEED! makes it the same each time.

            FRANDOM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FNORMAL, RANDOM, SEED!
            """
        ] =
            new(state => {
                state.Floats.Push((NextRandom(state) >> 11) / 9007199254740992.0);
                return Result.Ok;
            }),

        ["fnormal", """
            ( F: -- r )

            Leaves a random floating-point number from the normal distribution with a mean of 0 and a standard deviation of 1, as Go's NormFloat64 does.

                42 SEED!  FNORMAL F.  \ 0.41471975043153

            Most of them are near 0: about two in three are from -1 to 1, and fewer than three in a thousand are beyond -3 or 3.
            Multiply and add to get another mean and standard deviation, such as for heights with a mean of 170 and a standard deviation of 8:

                : HEIGHT ( F: -- r )  FNORMAL 8E F* 170E F+ ;

            That suits simulations, and test data that looks like real measurements.
            It comes from the same generator as RND and RANDOM, so setting the seed with SEED! makes it the same each time.

            FNORMAL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FRANDOM, FSTDDEV, SEED!
            """
        ] =
            new(state => {
                var radius = Math.Sqrt(-2 * Math.Log(((NextRandom(state) >> 11) + 1) / 9007199254740992.0));
                var angle = 2 * Math.PI * ((NextRandom(state) >> 11) / 9007199254740992.0);

                state.Floats.Push(radius * Math.Cos(angle));
                
                return Result.Ok;
            }),

        ["shuffle", """
            ( addr u -- )

            Puts the u cells starting at addr in a random order, where every order is as likely as every other.

                CREATE CARDS  1 , 2 , 3 , 4 , 5 ,
                : .CARDS ( -- )  5 0 DO  CARDS I CELLS + ?  LOOP ;
                42 SEED!  CARDS 5 SHUFFLE  .CARDS  \ 2 3 5 1 4

            It works on a vector's items too, as SORT does.
            It comes from the same generator as RND and RANDOM, so setting the seed with SEED! makes the order the same each time.

            SHUFFLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, SORT, SEED!
            """
        ] =
            Region((state, address, length) => {
                var cells = state.Memory.Span(address, length);

                for (var i = cells.Length - 1; i > 0; i--) {
                    var j = (int)Math.BigMul(NextRandom(state), (ulong)(i + 1), out _);

                    (cells[i], cells[j]) = (cells[j], cells[i]);
                }
            }),

        ["seed!", """
            ( x -- )

            Sets the seed, the number that RND, RANDOM, FRANDOM, FNORMAL and SHUFFLE use to make random numbers.
            It's different each time that Ian's Forth starts.
            Set it to get the same random numbers each time:

                42 SEED!  100 RANDOM .  \ 74
                42 SEED!  100 RANDOM .  \ 74

            Every random number changes it.

            SEED! is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RND, RANDOM, FRANDOM, SHUFFLE
            """
        ] =
            Take((state, seed) => state.Memory[State.Seed] = seed),

        ["random-bytes", """
            ( u -- addr u )

            Leaves u random bytes from the operating system's secure random number generator.

                16 RANDOM-BYTES >HEX NIP .  \ 32

            Use them for anything that has to be hard to guess, such as a token, a key, or a salt for PBKDF2-SHA256.
            RND and RANDOM are quicker, and SEED! makes them repeat, which suits games and tests, but someone who sees a few of their numbers can work out the rest.
            It throws exception -24 if u is negative.

            RANDOM-BYTES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RND, UUID, >HEX, >BASE64URL
            """,
            Lifetime.ShortLived()
        ] =
            Take((state, count) => {
                if (count < 0) {
                    return Errors.Argument($"Requires a count of at least 0, not {count}.");
                }

                if (count > Memory.Limit) {
                    return Errors.TooLong();
                }

                var bytes = new byte[count];

                return Entropy.TryFill(bytes) ? PushBytes(state, bytes) : new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
            }),

        ["uuid", """
            ( -- addr u )

            Leaves a new random UUID, a name of 32 hexadecimal digits that no other thing will have, written in groups:

                UUID NIP .  \ 36

            It's version 4, which is random apart from the 4 that starts the third group.
            Use UUID7 for names that sort in the order that they were made, such as keys in a database.

            UUID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UUID7, RANDOM-BYTES
            """,
            Lifetime.ShortLived()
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

        ["uuid7", """
            ( -- addr u )

            Leaves a new UUID of version 7, which starts with the time in milliseconds, so the names sort in the order they were made.
            That keeps a database's index in order when they're its keys.
            Each one sorts after the one before, even in the same millisecond, as comparing two shows, with the first copied by SAVE-MEM since it's short-lived:

                UUID7 SAVE-MEM OVER FREE-LATER DROP  UUID7 COMPARE .  \ -1

            The rest is random, so no other thing will have the same one.

            UUID7 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UUID, RANDOM-BYTES, NOW
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                Span<byte> bytes = stackalloc byte[16];

                if (!Entropy.TryFill(bytes)) {
                    return new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
                }

                var microseconds = Clock.Microseconds(state.Job.Clock);
                var now = microseconds / 1000 - (microseconds % 1000 < 0 ? 1 : 0);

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

        ["s>uuid?", """
            ( addr1 u1 -- addr2 u2 flag )

            Reads a UUID written the way UUID and UUID7 write them, and leaves its 16 bytes and -1, or 0 0 0 if the string isn't one.

                UUID S>UUID? . NIP .  \ -1 16
                S" not-a-uuid" S>UUID? . . .  \ 0 0 0

            It takes 36 characters: 32 hexadecimal digits, in either case, in groups of 8, 4, 4, 4 and 12 with a - between each, and nothing else, so TRIM one that might have spaces around it.
            It doesn't check the version, so it reads any UUID, including the nil UUID, which is all zeros.
            The bytes suit a binary format or a database's 16-byte key, and they're the same whichever case the UUID was written in:

                S" 0190A4F2-7C1E-7A3B-9D44-5E6F7A8B9C0D" S>UUID? DROP >HEX TYPE  \ 0190a4f27c1e7a3b9d445e6f7a8b9c0d

            S>UUID? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UUID, UUID7, >HEX, TRIM
            """,
            Lifetime.ShortLived("The string of bytes")
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                Span<byte> bytes = stackalloc byte[16];
                var valid = length == 36;
                var digits = 0;

                for (var i = 0; valid && i < text.Length; i++) {
                    if (i is 8 or 13 or 18 or 23) {
                        valid = text[i] == '-';
                    }
                    else if (HexDigit(text[i]) is var digit and >= 0) {
                        bytes[digits / 2] = (byte)(bytes[digits / 2] << 4 | (int)digit);
                        digits++;
                    }
                    else {
                        valid = false;
                    }
                }

                if (!valid) {
                    state.Stack.Push(0, 0, 0);
                    return Result.Ok;
                }

                if (PushBytes(state, bytes) is Error error) {
                    return error;
                }

                state.Stack.Push(-1);

                return Result.Ok;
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
