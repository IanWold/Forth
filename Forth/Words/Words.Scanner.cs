using System.Text.RegularExpressions;

namespace Forth;

internal static partial class Words {
    private static WordSet ScannerWords() => new("Scanner") {
        ["scanner", """
            ( addr u -- scanner )

            Copies the string into a scanner, and leaves its address.
            A scanner keeps a position in its text, which starts at 0, and SCAN? reads what a regular expression matches there and moves past it:

                S" width=80" SCANNER VALUE SC
                S" \w+" SC SCAN? . 0 GROUP TYPE  \ -1 width
                S" =" SC SCAN? .  \ -1
                SC SCAN-REST TYPE  \ 80

            So a parser can read its text one token at a time, in time that grows with the length of the text.
            MATCH? on the rest of the text would take time that grows with the square of its length, because it copies the rest every time.
            SCAN-POS and SCAN-SEEK read and set the position, so a parser can go back and try something else, and SCAN-LINE tells where the position is, for error messages.

            The address is a handle: it holds the scanner's own copy of the text, which SCAN-REST leaves part of, and only the words that work on scanners can use it.
            Giving it back gives back its text too.

            SCANNER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN?, SCAN-REST, SCAN-POS, SCAN-SEEK, SCAN-END?, SCAN-LINE, MATCH?, FREE
            """,
            Lifetime.Caller("The scanner", "free")
        ] =
            Region((state, address, length) => {
                var text = ReadText(state, address, length).ToString();
                var memory = state.Memory;

                if (!memory.TryAllocate(length, out var scanner)) {
                    return Errors.Unallocated(length);
                }

                memory.Span(address, length).CopyTo(memory.Span(scanner, length));
                memory.Attach(scanner, new Scanner(text, length));
                memory.Hand(scanner);
                state.Stack.Push(scanner);

                return Result.Ok;
            }),
        ["scanner-execute", """
            ( i*x addr u xt -- j*x )

            Makes a scanner over a copy of the string, as SCANNER does, runs the word with the execution token xt with the scanner on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x scanner -- j*x ).

                : DIGITS ( scanner -- u )  S" \d+" 2 PICK SCAN? DROP  SCAN-POS ;
                S" 123abc" ' DIGITS SCANNER-EXECUTE .  \ 3

            The strings that SCAN-REST leaves are part of the scanner, so they last only until xt ends, and so do the ones that GROUP leaves after SCAN?, which also end at this task's next MATCH?, SCAN? or EACH-MATCH.

            SCANNER-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCANNER, SCAN?, SCOPE-EXECUTE
            """,
            Lifetime.Lent("scanner", "freed")
        ] =
            Scoped("scanner", Releasing("scanner-execute", "free"), ior: false),

        ["scan?", """
            ( addr u scanner -- flag )

            Leaves true if the pattern in the string matches the text of the scanner at its position, and moves the position past the match.
            Otherwise it leaves false, and the position stays where it was.

                S" 12 + 345" SCANNER VALUE SC
                S" \d+" SC SCAN? . SC SCAN-POS .  \ -1 2
                S" \d+" SC SCAN? . SC SCAN-POS .  \ 0 2

            The match has to start right at the position, so it never skips ahead to a match further on.
            Like MATCH?, it remembers the match, and GROUP gives its text and the text of its captures:

                S" \s*([-+*/])\s*" SC SCAN? DROP 1 GROUP TYPE  \ +

            The pattern is a regular expression, written as MATCH? explains.
            A pattern that can match nothing, such as \s*, always leaves true, and doesn't move the position if there's nothing to match.
            A match that ends halfway through a character above U+FFFF, as . on its own can, moves past the whole character.
            ^ only matches at the start of the text, but lookbehinds and \b see the text before the position, so \b works on the first character there.

            It throws exception -268 if the pattern isn't valid, and -269 if it isn't given a scanner.

            SCAN? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCANNER, GROUP, SCAN-REST, SCAN-SEEK, MATCH?
            """
        ] =
            Scanning(3, (state, scanner, handle) => {
                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                Match match;

                try {
                    match = Compile(state, ReadText(state, address, length).ToString(), anchored: true).Match(scanner.Text, scanner.Index);
                }
                catch (RegexMatchTimeoutException exception) {
                    return TimedOut(state, exception);
                }
                catch (ArgumentException exception) {
                    return new Error(Errors.InvalidPattern, exception.Message);
                }

                if (match.Success) {
                    scanner.Advance(match.Length);
                }

                state.Job.LastMatch = new Matched(match, handle, scanner.Text, scanner.Length);
                state.Stack.Push(Flag(match.Success));

                return Result.Ok;
            }),

        ["scan-rest", """
            ( scanner -- addr u )

            Leaves the text of the scanner from its position to the end.

                S" key: value" SCANNER VALUE SC
                S" \w+:\s*" SC SCAN? DROP
                SC SCAN-REST TYPE  \ value

            It throws exception -269 if it isn't given a scanner.

            SCAN-REST isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN?, SCAN-POS, SCANNER
            """,
            Lifetime.Owner("The string", "part of the scanner's own copy of the text", "you give back the scanner")
        ] =
            Scanning(1, (state, scanner, handle) => {
                state.Stack.Push(handle + scanner.Position, scanner.Length - scanner.Position);

                return Result.Ok;
            }),

        ["scan-pos", """
            ( scanner -- u )

            Leaves the position of the scanner: how many characters of its text it has gone past.

                S" let x = 1" SCANNER VALUE SC
                S" let\s+" SC SCAN? DROP
                SC SCAN-POS .  \ 4

            A parser that tries one way of reading the text, and then another, keeps the position from before the first, and gives it to SCAN-SEEK to go back.
            It throws exception -269 if it isn't given a scanner.

            SCAN-POS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-SEEK, SCAN-LINE, SCAN-REST
            """
        ] =
            Scanning(1, (state, scanner, _) => {
                state.Stack.Push(scanner.Position);

                return Result.Ok;
            }),

        ["scan-seek", """
            ( u scanner -- )

            Moves the position of the scanner to u, counted in characters from the start of its text.

                S" 3.14" SCANNER VALUE SC
                SC SCAN-POS  S" \d+\." SC SCAN? .  \ -1
                SC SCAN-SEEK  SC SCAN-REST TYPE  \ 3.14

            0 is the start, and the length of the text is the end, where SCAN-END? leaves true.
            It throws exception -24 if u is past the end of the text, and -269 if it isn't given a scanner.

            SCAN-SEEK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-POS, SCAN-END?, SCANNER
            """
        ] =
            Scanning(2, (state, scanner, _) => {
                var position = state.Stack.Pop();

                if ((ulong)position > (ulong)scanner.Length) {
                    return Errors.Argument($"Requires a position from 0 to {scanner.Length}.");
                }

                scanner.Seek(position);

                return Result.Ok;
            }),

        ["scan-end?", """
            ( scanner -- flag )

            Leaves true if the scanner has reached the end of its text, or false if there's more.

                S" 42" SCANNER VALUE SC
                SC SCAN-END? .  \ 0
                S" \d+" SC SCAN? DROP
                SC SCAN-END? .  \ -1

            A parser checks it once it has finished, so that text it didn't understand at the end is an error rather than ignored.
            It throws exception -269 if it isn't given a scanner.

            SCAN-END? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-REST, SCAN-POS, SCANNER
            """
        ] =
            Scanning(1, (state, scanner, _) => {
                state.Stack.Push(Flag(scanner.Position == scanner.Length));

                return Result.Ok;
            }),

        ["scan-line", """
            ( scanner -- u1 u2 )

            Leaves the line u1 and the column u2 of the position of the scanner, both counting from 1, for messages that say where something in the text is wrong.

                S\" a = 1\nb = ?" SCANNER VALUE SC
                S" [^?]*" SC SCAN? DROP
                SC SCAN-LINE SWAP . .  \ 2 5

            A line ends at each line feed, so lines that end with a carriage return and a line feed, as on Windows, count the same.
            Each character counts as one column, a tab included.
            It counts on from where it counted the last time, so it's quick to use for every token, as long as the position only moves forward.
            It throws exception -269 if it isn't given a scanner.

            SCAN-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-POS, SCANNER
            """
        ] =
            Scanning(1, (state, scanner, _) => {
                var (line, column) = scanner.Locate();

                state.Stack.Push(line, column);

                return Result.Ok;
            }),
    };

    [Inline]
    private static Word Scanning(int depth, Func<State, Scanner, long, Result> action) => new(state => {
        if (state.Stack.Count < depth) {
            return Errors.Underflow(depth);
        }

        var handle = state.Stack.Pop();

        return state.Memory.TryGetHandle<Scanner>(handle, out var scanner) ? action(state, scanner, handle) : new Error(Errors.InvalidHandle, "Requires a scanner from scanner.");
    });
}
