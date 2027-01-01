using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet OutputWords() => new("Output") {
        // Output
        [".", """
            ( n -- )

            Prints a number, followed by a space.

                2 3 + .  \ 5

            Printing a number removes it from the stack.
            To keep it, copy it first with DUP, or use .S to see the whole stack instead.

            Numbers are printed in the current number base, which is 10 unless you change it:

                255 HEX . DECIMAL  \ FF

            See also: U., .R, D., F., .S
            """
        ] =
            Take((state, value) => PrintNumber(state, value, unsigned: false)),

        [".s", """
            ( -- )

            Prints every item on the stack without removing any of them.
            The number of items comes first, and the top of the stack is on the right.

                10 20 30 .S  \ <3> 10 20 30

            Use it to see what a word has done to the stack, especially when something goes wrong.
            Floating-point numbers and big integers have their own stacks, which .S doesn't show.

            See also: ., DEPTH, CLEARSTACK
            """
        ] =
            new(state => {
                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                state.Output.Write($"<{state.Stack.Count}> {string.Concat(state.Stack.Reverse().Select(value => Number.Format(value, radix) + " "))}");

                return Result.Ok;
            }),

        ["cr", """
            ( -- )

            Starts a new line of output.

                ." One" CR ." Two"
                \ One
                \ Two

            See also: SPACE, EMIT, ."
            """
        ] =
            Write(state => state.Output.WriteLine()),

        ["fresh-line", """
            ( -- )

            Starts a new line of output, unless the output is already at the start of one.

                ." One" FRESH-LINE FRESH-LINE ." Two"
                \ One
                \ Two

            Use it before printing something that takes whole lines, such as a table or a drawing, so it starts on a line of its own without leaving an empty line before it.
            DRAW and PLOT start that way.

            FRESH-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CR, DRAW
            """
        ] =
            Write(state => state.Output.EndLine()),

        ["space", """
            ( -- )

            Prints a space.

                ." Hello" SPACE ." world"  \ Hello world

            See also: SPACES, BL, CR
            """
        ] =
            Write(state => state.Output.Write(" ")),

        ["spaces", """
            ( n -- )

            Prints n spaces, or nothing if n is zero or negative.

                ." a" 5 SPACES ." b"  \ a     b

            See also: SPACE, .R
            """
        ] =
            Take((state, n) => state.Output.WriteSpaces(n)),

        ["emit", """
            ( char -- )

            Prints the character with the given code.

                65 EMIT  \ A
                'B' EMIT  \ B

            The codes are Unicode, so EMIT can print any character that your terminal can show.
            It throws exception -24 if the code isn't a valid character.

            See also: TYPE, CHAR, KEY
            """
        ] =
            Take((state, c) => {
                if (!IsCharacter(c)) {
                    return Errors.Argument("Requires a valid character code.");
                }

                Span<char> buffer = stackalloc char[2];

                state.Output.Write(buffer[..new Rune((int)c).EncodeToUtf16(buffer)]);

                return Result.Ok;
            }),

        ["emit?", """
            ( -- flag )

            Tests whether a character can be printed right away.

                EMIT? .  \ -1

            It's always true in Ian's Forth.

            See also: EMIT, KEY?
            """
        ] =
            Constant(Flag(true)),

        [".\"", """
            ( "text" -- )

            Prints the text that follows it, up to the next quotation mark.

                ." Hello, world!"  \ Hello, world!

            The space after ." isn't printed, because it only separates the word from the text.

            Inside a definition, it prints the text each time the definition runs:

                : GREET ( -- )  ." Hello!" ;
                GREET  \ Hello!

            See also: .(, S", TYPE
            """
        ] =
            Immediate(state => {
                var text = state.Tokens.ReadUntil('"', out _).ToString();

                if (state.IsCompiling) {
                    state.Compile(
                        state => {
                            state.Output.Write(text);
                            return Result.Ok;
                        },
                        Effect.None
                    );
                }
                else {
                    state.Output.Write(text);
                }
            }),

        [".(", """
            ( "text" -- )

            Prints the text that follows it, up to the next closing parenthesis.

                .( Loading the game)  \ Loading the game

            Unlike .", it prints the text right away even inside a definition, so it's useful for messages while a program loads.

            See also: .", TYPE
            """
        ] =
            Immediate(state => state.Output.Write(state.Tokens.ReadUntil(')', out _))),

        ["type", """
            ( addr u -- )

            Prints a string.
            The string is the u characters in memory that start at addr.

                S" Hello" TYPE  \ Hello

            It throws exception -9 if any of the characters are outside your program's memory, or -24 if any of them aren't valid.

            See also: S", EMIT, COUNT, ."
            """
        ] =
            Region((state, address, length) => {
                foreach (var code in state.Memory.Span(address, length)) {
                    if (!IsCharacter(code)) {
                        return Errors.Argument("Requires valid character codes.");
                    }
                }

                state.Output.Write(ReadText(state, address, length));

                return Result.Ok;
            }),

        ["bl", """
            ( -- char )

            Leaves the code for a space, which is 32.

                BL .  \ 32

            Use it where a word needs a character, to make it clear that you mean a space.

            See also: CHAR, SPACE, WORD
            """
        ] =
            Constant(' '),

        // Number formatting
        ["base", """
            ( -- addr )

            Leaves the address where the current number base is stored.
            Numbers are read and printed in this base, which starts as 10 and can be from 2 to 36.

                5 2 BASE ! . DECIMAL  \ 101

            The base stays changed until you change it again, so finish with DECIMAL.

            To write a single number in another base, put a symbol in front of it instead: # for decimal, $ for hexadecimal or % for binary.

                $FF .  \ 255
                %101 .  \ 5

            See also: DECIMAL, HEX
            """
        ] =
            Constant(State.Base),

        ["decimal", """
            ( -- )

            Sets the number base to 10, so that numbers are read and printed in decimal.

                HEX FF DECIMAL .  \ 255

            See also: HEX, BASE
            """
        ] =
            new(state => {
                state.Memory[State.Base] = 10;
                return Result.Ok;
            }),

        ["hex", """
            ( -- )

            Sets the number base to 16, so that numbers are read and printed in hexadecimal.

                255 HEX . DECIMAL  \ FF

            Remember to change it back with DECIMAL, or the numbers you type later may not mean what you expect.
            To write just one number in hexadecimal, put $ in front of it, as in $FF.

            See also: DECIMAL, BASE
            """
        ] =
            new(state => {
                state.Memory[State.Base] = 16;
                return Result.Ok;
            }),

        ["u.", """
            ( u -- )

            Prints an unsigned number, followed by a space.

                42 U.  \ 42
                -1 U.  \ 18446744073709551615

            An unsigned number is never negative.
            Numbers that . would print as negative are instead very large.

            See also: ., U.R, U<
            """
        ] =
            Take((state, value) => PrintNumber(state, value, unsigned: true)),

        ["dec.", """
            ( n -- )

            Prints a number in decimal, followed by a space, whatever the number base is.

                HEX FF DEC. DECIMAL  \ 255

            DEC. is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HEX., BIN., ., DECIMAL
            """
        ] =
            Take((state, value) => state.Output.Write($"{Number.Format(value, 10)} ")),

        ["hex.", """
            ( u -- )

            Prints an unsigned number in hexadecimal with a $ in front, followed by a space, whatever the number base is.

                255 HEX.  \ $FF
                -1 HEX.  \ $FFFFFFFFFFFFFFFF

            With the $ in front, you can type the number back in as it is.

            HEX. is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DEC., BIN., U., HEX
            """
        ] =
            Take((state, value) => state.Output.Write($"${Number.Format((ulong)value, negative: false, 16, stackalloc char[Number.MaxLength])} ")),

        ["bin.", """
            ( u -- )

            Prints an unsigned number in binary with a % in front, followed by a space, whatever the number base is.

                5 BIN.  \ %101
                $F0 BIN.  \ %11110000

            With the % in front, you can type the number back in as it is.

            BIN. isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HEX., DEC., U.
            """
        ] =
            Take((state, value) => state.Output.Write($"%{Number.Format((ulong)value, negative: false, 2, stackalloc char[Number.MaxLength])} ")),

        [".r", """
            ( n1 n2 -- )

            Prints n1 at the right of a column that's n2 characters wide.
            Use it to line up numbers.

                ." [" 42 5 .R ." ]"  \ [   42]

            There's no space after the number.
            If the number is wider than the column, all of it is still printed.

            See also: U.R, D.R, ., SPACES
            """
        ] =
            Aligned(unsigned: false),

        ["u.r", """
            ( u n -- )

            Prints an unsigned number at the right of a column that's n characters wide.

                ." [" 42 5 U.R ." ]"  \ [   42]

            There's no space after the number.
            If the number is wider than the column, all of it is still printed.

            See also: .R, U.
            """
        ] =
            Aligned(unsigned: true),

        ["<#", """
            ( -- )

            Starts turning a number into text, so that you can choose how it looks.

            The words between <# and #> build the text from right to left, starting with the number's last digit.
            They work on an unsigned double-cell number, so put a 0 on top of an ordinary number first.
            This prints a number of cents as dollars:

                : .DOLLARS ( n -- )  0 <# # # [CHAR] . HOLD #S [CHAR] $ HOLD #> TYPE ;
                1250 .DOLLARS  \ $12.50

            In that example, # # adds the last two digits, HOLD adds the point, #S adds the rest of the digits, and HOLD adds the dollar sign.

            The text can be up to 256 characters long.
            Each task builds its own, so a task can PAUSE between <# and #>.

            See also: #, #S, HOLD, SIGN, #>
            """
        ] =
            new(state => {
                state.Job.Held = 0;
                return Result.Ok;
            }),

        ["#", """
            ( ud1 -- ud2 )

            Adds one digit to the text that's being built between <# and #>.
            The digit is the last one of ud1, and ud2 is the number without it.

            This prints a number with at least three digits:

                : .CODE ( n -- )  0 <# # # # #> TYPE ;
                7 .CODE  \ 007

            The digits are in the current number base.

            See also: #S, <#, #>, BASE
            """
        ] =
            Converting(all: false),

        ["#s", """
            ( ud1 -- ud2 )

            Adds all the digits that are left to the text that's being built between <# and #>.
            It adds at least one digit, so zero is shown as 0, and ud2 is always zero.

                : .HASH ( n -- )  0 <# #S [CHAR] # HOLD #> TYPE ;
                42 .HASH  \ #42

            See also: #, <#, #>
            """
        ] =
            Converting(all: true),

        ["hold", """
            ( char -- )

            Adds a character to the text that's being built between <# and #>.

            The text is built from right to left, so the character goes in front of what's already there.
            This prints a number of tenths:

                : .TENTHS ( n -- )  0 <# # [CHAR] . HOLD #S #> TYPE ;
                125 .TENTHS  \ 12.5

            It throws exception -17 if the text gets longer than 256 characters.

            See also: HOLDS, XHOLD, SIGN, <#
            """
        ] =
            Take(Hold),

        ["holds", """
            ( addr u -- )

            Adds a string to the text that's being built between <# and #>.

            The text is built from right to left, so the string goes in front of what's already there.

                : .KG ( n -- )  0 <# S"  kg" HOLDS #S #> TYPE ;
                70 .KG  \ 70 kg

            It throws exception -17 if the text gets longer than 256 characters.

            See also: HOLD, <#
            """
        ] =
            Region((state, address, length) => {
                for (var i = length - 1; i >= 0; i--) {
                    if (Hold(state, state.Memory[address + i]) is Error error) {
                        return error;
                    }
                }

                return Result.Ok;
            }),

        ["sign", """
            ( n -- )

            Adds a minus sign to the text that's being built between <# and #>, if n is negative.

            The other words that build the text only work on numbers that aren't negative, so keep the original number for SIGN and give them its absolute value:

                : .NUMBER ( n -- )  DUP ABS 0 <# #S ROT SIGN #> TYPE ;
                -42 .NUMBER  \ -42

            See also: HOLD, <#, ABS
            """
        ] =
            Take((state, n) => n < 0 ? Hold(state, '-') : Result.Ok),

        ["#>", """
            ( ud -- addr u )

            Finishes turning a number into text, and leaves the text as a string.
            It removes whatever is left of the number, which is usually zero.

                42 0 <# #S #> TYPE  \ 42

            The string is replaced the next time you use <#.

            See also: <#, #S, TYPE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var held = state.Job.Held;

                state.Stack.Pop();
                state.Stack.Pop();
                state.Stack.Push(state.Pictured + State.BufferSize - held, held);

                return Result.Ok;
            }),
    };

    private static Word Aligned(bool unsigned) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var width = stateStack.Pop();
        var value = stateStack.Pop();

        return PrintNumber(state, value, unsigned, width);
    });

    private static Word Converting(bool all) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var high = stateStack.Pop();
        var low = stateStack.Pop();

        if (!TryGetRadix(state, out var radix)) {
            return Errors.Radix();
        }

        var value = DoubleCell(low, high);

        do {
            (value, var digit) = value > ulong.MaxValue ? UInt128.DivRem(value, (uint)radix) : radix == 10 ? Math.DivRem((ulong)value, 10) : Math.DivRem((ulong)value, (uint)radix);

            if (Hold(state, Number.Digit((int)digit)) is Error error) {
                return error;
            }
        } while (all && value != 0);

        PushDoubleCell(stateStack, value);

        return Result.Ok;
    });

    private static Result PrintNumber(State state, long value, bool unsigned, long? width = null) {
        if (!TryGetRadix(state, out var radix)) {
            return Errors.Radix();
        }

        Span<char> buffer = stackalloc char[Number.MaxLength];

        return PrintText(state, unsigned ? Number.Format((ulong)value, negative: false, radix, buffer) : Number.Format(value, radix, buffer), width);
    }

    private static Result PrintText(State state, ReadOnlySpan<char> text, long? width) {
        if (width is null) {
            Span<char> buffer = stackalloc char[text.Length + 1];

            text.CopyTo(buffer);
            buffer[^1] = ' ';

            state.Output.Write(buffer);

            return Result.Ok;
        }

        if (width > text.Length) {
            state.Output.WriteSpaces(width.Value - text.Length);
        }

        state.Output.Write(text);

        return Result.Ok;
    }

    private static Result Hold(State state, long character) {
        if (!IsCharacter(character)) {
            return Errors.Argument("Requires a valid character code.");
        }

        var job = state.Job;

        if (job.Held == State.BufferSize) {
            return new Error(Errors.PicturedOverflow, "Pictured output is too long.");
        }

        state.Memory[state.Pictured + State.BufferSize - ++job.Held] = character;

        return Result.Ok;
    }
}
