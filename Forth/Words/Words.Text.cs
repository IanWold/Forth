using System.Text;

namespace Forth;

public static partial class Words {
    private static WordSet TextWords() => new("Text") {
        ["N>S", """
            ( n -- addr u )

            Leaves the number as a string, written in the current BASE.

                42 N>S TYPE  \ 42
                255 HEX N>S DECIMAL TYPE  \ FF

            It's the text that . prints, without the space after it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            N>S isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>N?, FORMAT, ., <#
            """
        ] =
            Take((state, value) => {
                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                var address = state.Transient(Number.Format(value, radix), out var length);

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["S>N?", """
            ( addr u -- n flag )

            Reads a number from the string, written in the current BASE.
            It leaves the number and -1 if the whole string is a number, or 0 and 0 if it isn't.

                S" 42" S>N? . .  \ -1 42
                S" 4x2" S>N? . .  \ 0 0

            It reads numbers the way the interpreter does.
            A - in front makes the number negative, and #, $ or % in front means that it's in decimal, hexadecimal or binary, whatever BASE is.
            A character between two ' marks gives the character's code.

                S" $FF" S>N? DROP .  \ 255
                S" 'A'" S>N? DROP .  \ 65

            Spaces before or after the number make it fail, so use TRIM first if there might be some.
            A number with a . in it, such as 1.5, isn't a single-cell number, so it fails too.

            S>N? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: N>S, >NUMBER, TRIM, BASE
            """
        ] =
            Text((state, text) => {
                var isCell = Number.TryParse(text, state.Radix, out var integer, out _) == NumberKind.Cell;

                state.Stack.Push(isCell ? (long)integer : 0, Flag(isCell));

                return Result.Ok;
            }),

        ["STRING-PREFIX?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves -1 if the first string starts with the second one, or 0 if it doesn't.

                S" hello.fth" S" hello" STRING-PREFIX? .  \ -1
                S" hello.fth" S" .fth" STRING-PREFIX? .  \ 0

            Capital letters are different from small ones.
            Every string starts with an empty string.

            STRING-PREFIX? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STRING-SUFFIX?, SEARCH, COMPARE
            """
        ] =
            Regions((state, text, textLength, prefix, prefixLength) => {
                var memory = state.Memory;

                state.Stack.Push(Flag(memory.Span(text, textLength).StartsWith(memory.Span(prefix, prefixLength))));

                return Result.Ok;
            }),

        ["STRING-SUFFIX?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves -1 if the first string ends with the second one, or 0 if it doesn't.

                S" hello.fth" S" .fth" STRING-SUFFIX? .  \ -1
                S" hello.fth" S" hello" STRING-SUFFIX? .  \ 0

            Capital letters are different from small ones.
            Every string ends with an empty string.

            STRING-SUFFIX? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STRING-PREFIX?, SEARCH, COMPARE
            """
        ] =
            Regions((state, text, textLength, suffix, suffixLength) => {
                var memory = state.Memory;

                state.Stack.Push(Flag(memory.Span(text, textLength).EndsWith(memory.Span(suffix, suffixLength))));

                return Result.Ok;
            }),

        ["TRIM", """
            ( addr1 u1 -- addr2 u2 )

            Removes the spaces from both ends of a string.

                S"   hello  " TRIM TYPE ." !"  \ hello!

            It also removes tabs, line breaks and the other characters that only make space.
            It leaves part of the same string rather than a copy, as -TRAILING does.

            TRIM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: -TRAILING, /STRING, SPLIT
            """
        ] =
            Region((state, address, length) => {
                static bool IsBlank(long code) =>
                    IsCharacter(code) && Rune.IsWhiteSpace(new Rune((int)code));

                var memory = state.Memory;
                var start = 0;

                while (start < length && IsBlank(memory[address + start])) {
                    start++;
                }

                while (length > start && IsBlank(memory[address + length - 1])) {
                    length--;
                }

                state.Stack.Push(address + start, length - start);

                return Result.Ok;
            }),

        ["UPPER", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string with its small letters changed to capitals.

                S" Hello, World" UPPER TYPE  \ HELLO, WORLD

            It changes letters from every language, such as é to É, and leaves everything else as it is.
            To compare two strings without caring about capitals, change both of them first:

                S" Yes" UPPER S" YES" COMPARE .  \ 0

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            UPPER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOWER, COMPARE
            """
        ] =
            Text((state, text) => {
                var address = state.Transient(text.ToUpperInvariant(), out var length);

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["LOWER", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string with its capital letters changed to small ones.

                S" Hello, World" LOWER TYPE  \ hello, world

            It changes letters from every language, such as É to é, and leaves everything else as it is.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            LOWER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UPPER, COMPARE
            """
        ] =
            Text((state, text) => {
                var address = state.Transient(text.ToLowerInvariant(), out var length);

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["SPLIT", """
            ( addr u char xt -- )

            Splits a string into pieces wherever the character is, and runs the word with the execution token xt on each piece.
            The word gets each piece as a string, so it takes ( addr u -- ).

                : .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
                S" red,green,,blue" ',' ' .PIECE SPLIT  \ [red] [green] [] [blue]

            The pieces don't include the character.
            Two of them in a row leave an empty piece in between, so there's always one more piece than there are characters that split them.
            Each piece is part of the same string rather than a copy.

            The word can also use what's under the string on the stack, so this counts the words in a sentence:

                : COUNT-PIECE ( n1 addr u -- n2 )  2DROP 1+ ;
                0 S" the cat sat" BL ' COUNT-PIECE SPLIT .  \ 3

            SPLIT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TRIM, SEARCH, EACH-LINE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var separator = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var memory = state.Memory;
                var start = 0L;

                for (var index = 0L; index <= length; index++) {
                    if (index < length && memory[address + index] != separator) {
                        continue;
                    }

                    stateStack.Push(address + start, index - start);

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }

                    start = index + 1;
                }

                return Result.Ok;
            }),

        ["FORMAT", """
            ( i*x addr u -- addr2 u2 )

            Fills in the placeholders in a string with numbers and strings from the stack, and leaves the result.

                3 10 S" %d of %d done" FORMAT TYPE  \ 3 of 10 done

            The placeholders are:

            - %d for a number, in decimal
            - %x for a number, in hexadecimal
            - %s for a string, as addr u
            - %f for a number from the float stack, as F. prints it
            - %% for a percent sign

            The first placeholder takes the deepest value, so the values go on the stack in the same order as their placeholders in the string:

                S" Ada" 36 S" %s is %d" FORMAT TYPE  \ Ada is 36
                255 255 S" %d is $%x" FORMAT TYPE  \ 255 is $FF
                1.5E0 S" %f%%" FORMAT TYPE  \ 1.5%

            %d and %x ignore BASE.
            %x treats the number as unsigned, so -1 is FFFFFFFFFFFFFFFF.
            %f uses PRECISION, as F. does.
            It throws exception -24 if a % in the string isn't followed by d, x, s, f or %.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            FORMAT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: N>S, TYPE, F., PRECISION
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var format = ReadText(state, address, length).ToString();
                var cellCount = 0;
                var floatCount = 0;

                for (var index = 0; index < format.Length; index++) {
                    if (format[index] != '%') {
                        continue;
                    }

                    switch (++index < format.Length ? format[index] : '\0') {
                        case 'd' or 'x':
                            cellCount++;
                            break;

                        case 's':
                            cellCount += 2;
                            break;

                        case 'f':
                            floatCount++;
                            break;

                        case '%':
                            break;

                        default:
                            return Errors.Argument("Requires d, x, s, f or % after each %.");
                    }
                }

                if (stateStack.Count < cellCount) {
                    return Errors.Underflow(cellCount + 2);
                }

                if (state.Floats.Count < floatCount) {
                    return Errors.FloatsUnderflow(floatCount);
                }

                var cells = new long[cellCount];
                for (var index = cellCount - 1; index >= 0; index--) {
                    cells[index] = stateStack.Pop();
                }

                var floats = new double[floatCount];
                for (var index = floatCount - 1; index >= 0; index--) {
                    floats[index] = state.Floats.Pop();
                }

                var text = new StringBuilder(format.Length);
                Span<char> digits = stackalloc char[Number.MaxLength];
                var cell = 0;
                var real = 0;

                for (var index = 0; index < format.Length; index++) {
                    if (format[index] != '%') {
                        text.Append(format[index]);
                        continue;
                    }

                    switch (format[++index]) {
                        case 'd':
                            text.Append(Number.Format(cells[cell++], 10, digits));
                            break;

                        case 'x':
                            text.Append(Number.Format((ulong)cells[cell++], negative: false, 16, digits));
                            break;

                        case 's':
                            var start = cells[cell++];
                            var size = cells[cell++];

                            if (!state.Memory.Contains(start, size)) {
                                return Errors.Range();
                            }

                            text.Append(ReadText(state, start, (int)size));
                            break;

                        case 'f':
                            text.Append(Number.FormatFixed(floats[real++], state.Precision));
                            break;

                        default:
                            text.Append('%');
                            break;
                    }
                }

                var result = state.Transient(text.ToString(), out var resultLength);

                stateStack.Push(result, resultLength);

                return Result.Ok;
            }),

        ["$!", """
            ( addr u $addr -- )

            Keeps a copy of the string in the variable at $addr, in place of what was there before.
            $@ gives it back.

                VARIABLE NAME
                S" Ada" NAME $!
                NAME $@ TYPE  \ Ada

            The copy is in memory reserved by ALLOCATE, so the string can be as long as you like, and the variable only holds its address.
            Give the memory back with $FREE when you've finished with the string.
            The variable has to hold 0, as a new VARIABLE does, or a string from $! or $+!.

            $! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $@, $+!, $FREE, VARIABLE
            """
        ] =
            new(state => StoreString(state, append: false)),

        ["$@", """
            ( $addr -- addr u )

            Leaves the string kept in the variable at $addr by $! or $+!.

                VARIABLE GREETING
                S" Hello" GREETING $!
                GREETING $@ TYPE  \ Hello

            It leaves an empty string if the variable holds 0, as a new VARIABLE does.
            The string stays where it is until the next $!, $+! or $FREE on the same variable.

            $@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $+!, $FREE
            """
        ] =
            Address((state, variable) => {
                if (GetStringBuffer(state, variable, out var buffer, out _) is Error error) {
                    return error;
                }

                state.Stack.Push(buffer == 0 ? 0 : buffer + 1, buffer == 0 ? 0 : state.Memory[buffer]);

                return Result.Ok;
            }),

        ["$+!", """
            ( addr u $addr -- )

            Adds a copy of the string to the end of the one kept in the variable at $addr.

                VARIABLE LIST
                S" one" LIST $!
                S" , two" LIST $+!
                LIST $@ TYPE  \ one, two

            If the variable holds 0, as a new VARIABLE does, it works like $!.
            It makes the memory bigger in large steps, so adding to a string many times is still quick.

            $+! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $@, $FREE
            """
        ] =
            new(state => StoreString(state, append: true)),

        ["$FREE", """
            ( $addr -- )

            Gives back the memory of the string kept in the variable at $addr, and sets the variable to 0, which is an empty string.

                VARIABLE NAME
                S" Ada" NAME $!
                NAME $FREE
                NAME $@ NIP .  \ 0

            It does nothing if the variable already holds 0.

            $FREE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $@, $+!, FREE
            """
        ] =
            Address((state, variable) => {
                if (GetStringBuffer(state, variable, out var buffer, out _) is Error error) {
                    return error;
                }

                if (buffer != 0) {
                    state.Memory.TryFree(buffer);
                    state.Memory[variable] = 0;
                }

                return Result.Ok;
            }),
    };

    private static Result StoreString(State state, bool append) {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var variable = stateStack.Pop();
        var memory = state.Memory;

        if (!memory.Contains(variable)) {
            return Errors.Address();
        }

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        if (GetStringBuffer(state, variable, out var buffer, out var size) is Error error) {
            return error;
        }

        var start = append && buffer != 0 ? memory[buffer] : 0;
        var needed = 1 + start + length;
        var text = memory.Span(address, length).ToArray();

        if (buffer == 0) {
            if (!memory.TryAllocate(Math.Max(needed, 16), out buffer)) {
                return Errors.Thrown(-59);
            }

            memory[variable] = buffer;
        }
        else if (size < needed && !memory.TryResize(buffer, Math.Max(needed, Math.Min(needed * 2, Memory.Limit)))) {
            return Errors.Thrown(-61);
        }

        memory[buffer] = start + length;
        
        text.CopyTo(memory.Span(buffer + 1 + start, length));

        return Result.Ok;
    }

    private static Result GetStringBuffer(State state, long variable, out long buffer, out long size) {
        var memory = state.Memory;
        buffer = memory[variable];
        size = 0;

        if (buffer == 0 || memory.TryGetSize(buffer, out size) && size > 0 && (ulong)memory[buffer] < (ulong)size) {
            return Result.Ok;
        }

        return new Error(Errors.InvalidAddress, "Requires a variable that holds 0 or a string from $! or $+!.");
    }
}
