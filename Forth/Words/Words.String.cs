using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet StringWords() => new("Strings") {
        // Strings
        ["s\"", """
            ( "text" -- addr u )

            Makes a string from the text that follows it, up to the next quotation mark.
            It leaves the address of the first character and the number of characters.

                S" Hello" TYPE  \ Hello

            Inside a definition, the string is permanent instead.
            To keep one from outside a definition for longer, copy it with SAVE-MEM.

            See also: S\", C", TYPE, MOVE
            """,
            Lifetime.Literal()
        ] =
            Immediate(state => StringLiteral(state, state.Tokens.ReadUntil('"', out _))),

        ["s\\\"", """
            ( "text" -- addr u )

            Makes a string, like S", from text that can contain special characters.
            A backslash in the text means that the next character is special:

            - \n is a new line
            - \t is a tab
            - \q or \" is a quotation mark
            - \\ is a backslash
            - \x followed by two hexadecimal digits is the character with that code
            - \a is a bell
            - \b is a backspace
            - \e is an escape
            - \f is a form feed
            - \l is a line feed
            - \m is a carriage return and a line feed
            - \r is a carriage return
            - \v is a vertical tab
            - \z is a character with the code 0

                S\" Say \"hello\"" TYPE  \ Say "hello"

            It throws exception -259 if a backslash is followed by anything else.

            See also: S", TYPE
            """,
            Lifetime.Literal()
        ] =
            Immediate(state => {
                var raw = state.Tokens.ReadUntil('"', '\\', out _);
                var text = new StringBuilder(raw.Length);

                for (var i = 0; i < raw.Length; i++) {
                    if (raw[i] != '\\') {
                        text.Append(raw[i]);
                        continue;
                    }

                    if (++i == raw.Length) {
                        return new Error(Errors.InvalidEscape, "Incomplete escape.");
                    }

                    if (raw[i] == 'x') {
                        if (i + 2 >= raw.Length || !byte.TryParse(raw.Slice(i + 1, 2), System.Globalization.NumberStyles.AllowHexSpecifier, null, out var code)) {
                            return new Error(Errors.InvalidEscape, "\\x requires two hex digits.");
                        }

                        text.Append((char)code);

                        i += 2;

                        continue;
                    }

                    var escaped = raw[i] switch {
                        'a' => "\a",
                        'b' => "\b",
                        'e' => "\u001b",
                        'f' => "\f",
                        'l' or 'n' => "\n",
                        'm' => "\r\n",
                        'q' or '"' => "\"",
                        'r' => "\r",
                        't' => "\t",
                        'v' => "\v",
                        'z' => "\0",
                        '\\' => "\\",
                        _ => null,
                    };

                    if (escaped is null) {
                        return new Error(Errors.InvalidEscape, $"Unknown escape \\{raw[i]}.");
                    }

                    text.Append(escaped);
                }

                return StringLiteral(state, text.ToString());
            }),

        ["c\"", """
            ( "text" -- addr )

            Makes a counted string from the text that follows it, up to the next quotation mark.
            A counted string is stored in memory as its length, followed by its characters.

                C" Hello" COUNT TYPE  \ Hello

            Most words that use strings want an address and a length instead, which S" leaves.

            See also: S", COUNT, FIND
            """
        ] =
            Immediate(state => {
                var address = state.Memory.Here;

                state.Memory.Add(0);
                state.Memory[address] = Append(state, state.Tokens.ReadUntil('"', out _));

                return Perform(state, Literal(address), Effect.Push);
            }),

        ["count", """
            ( addr1 -- addr2 u )

            Turns the address of a counted string into the address of its first character and its length.

                C" Hello" COUNT TYPE  \ Hello

            A counted string is stored in memory as its length, followed by its characters.

            See also: C", WORD, TYPE
            """,
            Lifetime.View("The string", "the counted string it was given")
        ] =
            Address((state, address) => state.Stack.Push(address + 1, state.Memory[address])),

        ["compare", """
            ( addr1 u1 addr2 u2 -- n )

            Compares two strings.
            It leaves 0 if they're the same, -1 if the first one comes before the second, or 1 if it comes after.

                S" apple" S" apple" COMPARE .  \ 0
                S" apple" S" banana" COMPARE .  \ -1

            Capital letters are different from small ones, and come before them.
            If one string is the start of the other, the shorter one comes first.

            See also: STR=, SEARCH, =, S"
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                var memory = state.Memory;
                var one = memory.Span(first, firstLength);
                var other = memory.Span(second, secondLength);
                var common = one.CommonPrefixLength(other);

                state.Stack.Push(common < firstLength && common < secondLength ? one[common].CompareTo(other[common]) : firstLength.CompareTo(secondLength));
                return Result.Ok;
            }),

        ["str=", """
            ( addr1 u1 addr2 u2 -- flag )

            Tests whether two strings are the same.
            It leaves -1 if they are, or 0 if they aren't.

                S" apple" S" apple" STR= .  \ -1
                S" apple" S" Apple" STR= .  \ 0

            Capital letters are different from small ones.
            Use COMPARE to put strings in order, and CAPSCOMPARE to ignore case.

            STR= is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            COMPARE 0= does the same thing and works in every Forth.

            See also: COMPARE, STRING-PREFIX?, SEARCH
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                var memory = state.Memory;

                state.Stack.Push(Flag(memory.Span(first, firstLength).SequenceEqual(memory.Span(second, secondLength))));
                return Result.Ok;
            }),

        ["search", """
            ( addr1 u1 addr2 u2 -- addr3 u3 flag )

            Looks for the second string inside the first one.
            If it's there, it leaves the part of the first string that starts with it, and -1.
            If it isn't, it leaves the whole first string, and 0.

                S" the cat sat" S" cat" SEARCH . TYPE  \ -1 cat sat
                S" the cat sat" S" dog" SEARCH . TYPE  \ 0 the cat sat

            Capital letters are different from small ones.

            See also: COMPARE, /STRING
            """,
            Lifetime.View("The string", "the first one it was given")
        ] =
            Regions((state, text, textLength, pattern, patternLength) => {
                var memory = state.Memory;
                var haystack = memory.Span(text, textLength);
                var needle = memory.Span(pattern, patternLength);
                var index = patternLength == 0 ? 0 : -1;

                for (var i = 0; index < 0 && i <= textLength - patternLength; i++) {
                    if (haystack[i] == needle[0] && haystack[i + patternLength - 1] == needle[^1] && haystack.Slice(i, patternLength).SequenceEqual(needle)) {
                        index = i;
                    }
                }

                if (index < 0) {
                    state.Stack.Push(text, textLength, Flag(false));
                }
                else {
                    state.Stack.Push(text + index, textLength - index, Flag(true));
                }

                return Result.Ok;
            }),

        ["-trailing", """
            ( addr u1 -- addr u2 )

            Removes any spaces from the end of a string.

                S" hello   " -TRAILING TYPE ." !"  \ hello!

            See also: BLANK, /STRING
            """,
            Lifetime.View()
        ] =
            Region((state, address, length) => {
                while (length > 0 && state.Memory[address + length - 1] == ' ') {
                    length--;
                }

                state.Stack.Push(address, length);
                return Result.Ok;
            }),

        ["/string", """
            ( addr1 u1 n -- addr2 u2 )

            Removes n characters from the start of a string.

                S" hello" 2 /STRING TYPE  \ llo

            It doesn't check how long the string is, so don't remove more characters than there are, or use SLICE, which checks.

            See also: SLICE, -TRAILING, +X/STRING, SEARCH
            """,
            Lifetime.View()
        ] =
            Require((s, n, length, address) => s.Push(address + n, length - n)),

        ["slice", """
            ( addr1 u1 u2 u3 -- addr2 u3 )

            Leaves the u3 characters of the string that start at index u2, counting from 0.

                S" weather station" 8 7 SLICE TYPE  \ station

            It throws exception -39 if they go past the end of the string, rather than leave characters that come after it, and -24 if a number is negative.
            That makes it the safe way to take a field from bytes read from a file or a socket, with BE@ or FBE@ reading the field:

                S" 0000012c00c8" HEX> 4 2 SLICE BE@ .  \ 200
                S" 0000012c" HEX> 2 4 ' SLICE CATCH .  2DROP 2DROP  \ -39

            SLICE isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's SAFE/STRING checks /STRING's count in a similar way, but shortens the count to fit rather than throw.

            See also: /STRING, BE@, FBE@, SEARCH
            """,
            Lifetime.View()
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                var count = stateStack.Pop();
                var index = stateStack.Pop();
                var length = stateStack.Pop();
                var address = stateStack.Pop();

                if (length < 0 || index < 0 || count < 0) {
                    return Errors.Argument($"Requires a length, an index and a count of at least 0, not {length}, {index} and {count}.");
                }

                if (index > length || count > length - index) {
                    return new Error(Errors.EndOfFile, $"Requires {count} {(count == 1 ? "character" : "characters")} from index {index}, but the string ends at index {length}.");
                }

                stateStack.Push(address + index, count);

                return Result.Ok;
            }),

        ["sliteral", """
            ( addr u -- )

            Takes a string off the stack while a definition is being written, and adds a copy of it to the definition.
            The copy goes on the stack each time that the definition runs.

                : GREETING ( -- addr u )  [ S" Hello" ] SLITERAL ;
                GREETING TYPE  \ Hello

            Use S" instead if you know the text when you write the definition.
            It can only be used inside a definition.

            See also: LITERAL, S", [
            """
        ] =
            Compiling(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var start = state.Memory.Here;
                foreach (var code in state.Memory.Span(address, length).ToArray()) {
                    state.Memory.Add(code);
                }

                state.Compile(Literal(start, length), Effect.PushPair);
                return Result.Ok;
            }),

        ["replaces", """
            ( addr1 u1 addr2 u2 -- )

            Sets the text that SUBSTITUTE puts in place of a name.
            The first string is the text, and the second is the name.

                S" Ada" S" name" REPLACES
                S" Hello, %name%!" PAD 256 SUBSTITUTE DROP TYPE  \ Hello, Ada!

            Capital letters and small ones are the same in the name.
            If the name already has text, the new text replaces it.

            See also: SUBSTITUTE, UNESCAPE
            """
        ] =
            Regions((state, text, textLength, name, nameLength) => {
                state.Replacements[ReadText(state, name, nameLength).ToString()] = ReadText(state, text, textLength).ToString();
                return Result.Ok;
            }),

        ["substitute", """
            ( addr1 u1 addr2 u2 -- addr2 u3 n )

            Copies a string to another place in memory, and replaces any names in it.
            A name goes between two % signs, and REPLACES sets the text that replaces it.

                S" Ada" S" name" REPLACES
                S" Hello, %name%!" PAD 256 SUBSTITUTE . TYPE  \ 1 Hello, Ada!

            The copy is stored at addr2, where there's room for u2 characters.
            It leaves the copy as a string, with the number of names that it replaced on top.
            If there isn't enough room, the string is empty and the number is -78.

            Names that haven't been set don't change, and %% becomes a single %.

            See also: REPLACES, UNESCAPE
            """,
            Lifetime.View("The string", "the buffer it was given")
        ] =
            Regions((state, source, sourceLength, target, capacity) => {
                var text = ReadText(state, source, sourceLength).ToString();
                var result = new StringBuilder();
                var count = 0;

                for (var i = 0; i < text.Length; i++) {
                    if (text[i] != '%') {
                        result.Append(text[i]);
                        continue;
                    }

                    if (i + 1 < text.Length && text[i + 1] == '%') {
                        result.Append('%');
                        i++;
                        continue;
                    }

                    var end = text.IndexOf('%', i + 1);
                    if (end < 0) {
                        result.Append(text, i, text.Length - i);
                        break;
                    }

                    var name = text[(i + 1)..end];
                    if (state.Replacements.TryGetValue(name, out var replacement)) {
                        result.Append(replacement);
                        count++;
                    }
                    else {
                        result.Append(text, i, end - i + 1);
                    }

                    i = end;
                }

                var output = result.ToString();
                if (!TryPlace(state, target, capacity, output, out var length)) {
                    state.Stack.Push(target, 0, -78);
                    return Result.Ok;
                }

                state.Stack.Push(target, length, count);
                return Result.Ok;
            }),

        ["unescape", """
            ( addr1 u1 addr2 -- addr2 u2 )

            Copies a string to another place in memory, and doubles any % signs in it.
            That stops SUBSTITUTE from treating them as part of a name.

                S" 50% off" PAD UNESCAPE TYPE  \ 50%% off

            The copy is stored at addr2, and there needs to be room for it.
            It can be up to twice as long as the original.

            See also: SUBSTITUTE, REPLACES
            """,
            Lifetime.View("The string", "the buffer it was given")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var target = stateStack.Pop();
                if (!TryPopRegion(state, out var source, out var length)) {
                    return Errors.Range();
                }

                var escaped = new List<long>(length);
                foreach (var code in state.Memory.Span(source, length)) {
                    escaped.Add(code);
                    if (code == '%') {
                        escaped.Add(code);
                    }
                }

                if (!state.Memory.Contains(target, escaped.Count)) {
                    return Errors.Range();
                }

                escaped.CopyTo(state.Memory.Span(target, escaped.Count));
                stateStack.Push(target, escaped.Count);
                return Result.Ok;
            }),

        // Extended characters
        ["xc-size", """
            ( xchar -- u )

            Leaves the amount of memory that a character takes up.

                'A' XC-SIZE .  \ 1

            Every character takes up one cell in Ian's Forth, so it's always 1.
            In some other Forths, characters outside the basic English ones take up more.

            See also: X-SIZE, XC-WIDTH
            """
        ] =
            Require((s, _) => s.Push(1)),

        ["x-size", """
            ( addr u1 -- u2 )

            Leaves the amount of memory that the first character of a string takes up, or 0 if the string is empty.

                S" Hello" X-SIZE .  \ 1

            Every character takes up one cell in Ian's Forth, so it's always 1 unless the string is empty.

            See also: XC-SIZE, X-WIDTH
            """
        ] =
            Require((s, length, _) => s.Push(length > 0 ? 1 : 0)),

        ["xc-width", """
            ( xchar -- n )

            Leaves the number of columns that a character takes up on the screen.

                'A' XC-WIDTH .  \ 1
                CHAR 中 XC-WIDTH .  \ 2

            Wide characters, such as Chinese, Japanese and Korean ones and many emoji, take up two columns, and every other character takes up one.

            See also: X-WIDTH, XC-SIZE
            """
        ] =
            Take((state, code) => state.Stack.Push(IsCharacter(code) ? Output.Columns((int)code) : 1)),

        ["x-width", """
            ( addr u -- n )

            Leaves the number of columns that a string takes up on the screen.

                S" Hello" X-WIDTH .  \ 5
                S" 中文" X-WIDTH .  \ 4

            Wide characters, such as Chinese, Japanese and Korean ones and many emoji, take up two columns, and an accent that combines with the letter before it takes up none.
            FORMAT and TABULATE count columns the same way, so text with wide characters still lines up.

            See also: XC-WIDTH, X-SIZE, FORMAT
            """
        ] =
            Region((state, address, length) => state.Stack.Push(Output.Columns(ReadText(state, address, length)))),

        ["xchar+", """
            ( addr1 -- addr2 )

            Changes the address of a character into the address of the next one.

                S" Hello" DROP XCHAR+ C@ EMIT  \ e

            Every character takes up one cell in Ian's Forth, so XCHAR+ does the same thing as CHAR+.
            In some other Forths characters can be different sizes, and only XCHAR+ handles that.

            See also: XCHAR-, CHAR+, XC@+
            """
        ] =
            Operator(a => a + 1),

        ["xchar-", """
            ( addr1 -- addr2 )

            Changes the address of a character into the address of the one before it.

                S" Hello" DROP 4 + XCHAR- C@ EMIT  \ l

            Every character takes up one cell in Ian's Forth, so XCHAR- does the same thing as 1-.

            See also: XCHAR+, X\STRING-
            """
        ] =
            Operator(a => a - 1),

        ["+x/string", """
            ( addr1 u1 -- addr2 u2 )

            Removes the first character of a string.

                S" hello" +X/STRING TYPE  \ ello

            It doesn't check how long the string is, so make sure that it isn't empty.

            See also: X\STRING-, /STRING
            """,
            Lifetime.View()
        ] =
            Require((s, length, address) => s.Push(address + 1, length - 1)),

        ["x\\string-", """
            ( addr u1 -- addr u2 )

            Removes the last character of a string.

                S" hello" X\STRING- TYPE  \ hell

            It doesn't check how long the string is, so make sure that it isn't empty.

            See also: +X/STRING, -TRAILING
            """,
            Lifetime.View()
        ] =
            Require((s, length, address) => s.Push(address, length - 1)),

        ["-trailing-garbage", """
            ( addr u1 -- addr u2 )

            Removes the last character of a string if only part of it is there.

                S" hello" -TRAILING-GARBAGE TYPE  \ hello

            Every character takes up one cell in Ian's Forth, so there can't be only part of one, and the string never changes.

            See also: X\STRING-, -TRAILING
            """,
            Lifetime.View()
        ] =
            Require((s, length, address) => s.Push(address, length)),

        ["xc@+", """
            ( addr1 -- addr2 xchar )

            Reads the character that's stored in memory at addr1, and leaves the address of the next one below it.

                S" Hello" DROP XC@+ EMIT XC@+ EMIT  \ He

            It throws exception -9 if addr1 is outside your program's memory.

            See also: XC!+, XCHAR+, C@
            """
        ] =
            Address((state, address) => state.Stack.Push(address + 1, state.Memory[address])),

        ["xc!+", """
            ( xchar addr1 -- addr2 )

            Stores a character in memory at addr1, and leaves the address where the next one goes.

                'H' PAD XC!+ 'i' SWAP XC!+ DROP
                PAD 2 TYPE  \ Hi

            It throws exception -9 if addr1 is outside your program's memory.

            See also: XC!+?, XC@+, C!
            """
        ] =
            Address((state, address, code) => {
                state.Memory[address] = code;
                state.Stack.Push(address + 1);
            }),

        ["xc!+?", """
            ( xchar addr1 u1 -- addr2 u2 flag )

            Stores a character in memory at addr1, if there's room.

            The number u1 says how much room there is.
            If there's enough, it leaves the address where the next character goes, how much room is left, and -1.
            If there isn't, it leaves the same address and amount of room, and 0.

                'H' PAD 1 XC!+? . . DROP  \ -1 0
                PAD 1 TYPE  \ H

            See also: XC!+, XC-SIZE
            """,
            Lifetime.View("The string", "the buffer it was given")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var length = stateStack.Pop();
                var address = stateStack.Pop();
                var code = stateStack.Pop();
                if (length < 1) {
                    stateStack.Push(address, length, Flag(false));
                    return Result.Ok;
                }

                if (!state.Memory.Contains(address)) {
                    return Errors.Address();
                }

                state.Memory[address] = code;
                stateStack.Push(address + 1, length - 1, Flag(true));
                return Result.Ok;
            }),

        ["xc,", """
            ( xchar -- )

            Reserves the next cell of your program's memory and stores a character in it.

                CREATE GREETING 'H' XC, 'i' XC,
                GREETING 2 TYPE  \ Hi

            See also: C,, XC!+, ALLOT
            """
        ] =
            Take((state, code) => state.Memory.Add(code)),

        ["xhold", """
            ( xchar -- )

            Adds a character to the text that's being built between <# and #>.

                : .CENTS ( n -- )  0 <# 'c' XHOLD #S #> TYPE ;
                42 .CENTS  \ 42c

            It does the same thing as HOLD in Ian's Forth.
            In some other Forths, only XHOLD works with characters outside the basic English ones.

            See also: HOLD, <#
            """
        ] =
            Take(Hold),
    };

    private static Result StringLiteral(State state, ReadOnlySpan<char> text) {
        if (!state.IsCompiling) {
            if (state.Literal(text, out var address, out var count) is Error error) {
                return error;
            }

            state.Stack.Push(address, count);
            return Result.Ok;
        }

        var start = state.Memory.Here;
        var length = Append(state, text);

        state.Compile(Literal(start, length), Effect.PushPair);

        return Result.Ok;
    }
}
