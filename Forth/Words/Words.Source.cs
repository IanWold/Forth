using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet SourceWords() => new("Input source") {
        // Input source
        ["SOURCE", """
            ( -- addr u )

            Leaves the line of text that Ian's Forth is reading, as a string.

                SOURCE TYPE  \ SOURCE TYPE

            With >IN, which says how far along the line Ian's Forth has read, you can look at the text that's coming up.

            See also: >IN, SOURCE-ID, PARSE
            """
        ] =
            new(state => {
                state.Stack.Push(state.SourceAddress(), state.Tokens.Length);
                return Result.Ok;
            }),

        [">IN", """
            ( -- addr )

            Leaves the address of a cell that says how far along the line Ian's Forth has read.
            It's a number of characters from the start of the line, and changing it moves Ian's Forth to another part of the line.

            This skips the rest of the line by moving to the end of it:

                : IGNORE ( -- )  SOURCE NIP >IN ! ;
                1 . IGNORE 2 . 3 .  \ 1

            See also: SOURCE, PARSE, SAVE-INPUT
            """
        ] =
            Constant(State.In),

        ["SOURCE-ID", """
            ( -- 0 | -1 | fileid )

            Leaves a number that says where the text that Ian's Forth is reading comes from:

            - 0 is the prompt, or a block
            - -1 is a string that's being run by EVALUATE
            - any other number is the file id of a file

                SOURCE-ID .  \ 0
                S" SOURCE-ID ." EVALUATE  \ -1

            See also: SOURCE, BLK, EVALUATE, INCLUDE-FILE
            """
        ] =
            new(state => {
                state.Stack.Push(state.Source.Id);
                return Result.Ok;
            }),

        ["EVALUATE", """
            ( i*x addr u -- j*x )

            Runs a string as if you had typed it.
            The code in the string can take items from the stack and leave others.

                S" 2 3 + ." EVALUATE  \ 5

            Each task reads its strings with a text interpreter of its own, so a task that waits partway through a string, as PAUSE does, carries on from the same place.
            What it reads and defines doesn't get mixed with what other tasks are reading or defining at the same time.

            See also: INCLUDED, LOAD, SOURCE-ID
            """
        ] =
            Region((state, address, length) => Interpreter.Evaluate(state, ReadText(state, address, length).ToString(), address)),

        ["REFILL", """
            ( -- flag )

            Reads the next line of text, so that a word can carry on reading from it.
            It leaves -1 if there was a line to read, or 0 if there wasn't.

            Use it in words that read more than one line, such as ones that skip over part of a program.
            At the prompt, it waits for you to type a line.
            It always leaves 0 in a string that's being run by EVALUATE.

            See also: SOURCE, ACCEPT, PARSE
            """
        ] =
            new(state => {
                state.Stack.Push(Flag(state.Refill()));
                return Result.Ok;
            }),

        ["SAVE-INPUT", """
            ( -- x1 ... xn n )

            Leaves numbers that say which part of the program Ian's Forth is reading, so that RESTORE-INPUT can go back there.
            The number on top says how many others there are.

                SAVE-INPUT DEPTH .  \ 4

            See also: RESTORE-INPUT, >IN, SOURCE
            """
        ] =
            new(state => {
                state.Stack.Push(state.Sources.Count, state.Source.Line, state.Memory[State.In], 3);
                return Result.Ok;
            }),

        ["RESTORE-INPUT", """
            ( x1 ... xn n -- flag )

            Goes back to the part of the program that was saved by SAVE-INPUT.
            It leaves 0 if that worked, or -1 if it didn't.

            It can go back to another place in the same file, block or line, but it can't go from one file to another.

            See also: SAVE-INPUT, >IN
            """
        ] =
            Take((state, count) => {
                if (count < 0 || count > state.Stack.Count) {
                    return Errors.Underflow((int)Math.Min(count + 1, int.MaxValue));
                }

                Span<long> saved = stackalloc long[(int)Math.Min(count, 16)];
                for (var i = 0L; i < count; i++) {
                    var value = state.Stack.Pop();
                    if (i < saved.Length) {
                        saved[(int)i] = value;
                    }
                }

                var source = state.Source;
                var restored = count == 3 && saved[2] == state.Sources.Count && source.TrySeek(saved[1]);
                if (restored) {
                    state.Tokens.Reset(source, saved[0]);
                }

                state.Stack.Push(Flag(!restored));
                return Result.Ok;
            }),

        // Parsing
        ["CHAR", """
            ( "name" -- char )

            Leaves the code of the first character of the text that follows it.

                CHAR A .  \ 65

            Inside a definition, CHAR reads the text when the definition runs, not when you write it, so use [CHAR] there.

            You can also write a character between single quotes, which works anywhere:

                'A' .  \ 65

            See also: [CHAR], EMIT
            """
        ] =
            new(state => ReadCharacter(state, out var character) is Error error ? error : Literal(character)(state)),

        ["[CHAR]", """
            ( -- char )

            Leaves the code of the first character of the text that follows it in a definition.

                : STAR ( -- )  [CHAR] * EMIT ;
                STAR  \ *

            It can only be used inside a definition, and CHAR does the same thing outside of one.

            See also: CHAR, EMIT
            """
        ] =
            Compiling(state => {
                if (ReadCharacter(state, out var character) is Error error) {
                    return error;
                }

                state.Compile(Literal(character), Effect.Push);

                return Result.Ok;
            }),

        ["PARSE", """
            ( char "text" -- addr u )

            Reads the text that follows, up to the next char, and leaves it as a string.

                CHAR ; PARSE some text; TYPE  \ some text

            Use it to make words that read text from the program.
            This prints whatever comes before the next exclamation mark:

                : SHOUT ( "text" -- )  [CHAR] ! PARSE TYPE ." !!!" ;
                SHOUT Hello!  \ Hello!!!

            Copy it with SAVE-MEM if you need it for longer.

            See also: PARSE-NAME, WORD, S"
            """,
            Lifetime.Owner("The string", "part of the line being read", "the next line is read")
        ] =
            Delimited((state, delimiter) => {
                state.Tokens.ReadUntil(delimiter, out _);
                state.Stack.Push(state.SourceAddress() + state.Tokens.RuneStart, state.Tokens.RuneLength);

                return Result.Ok;
            }),

        ["PARSE-NAME", """
            ( "name" -- addr u )

            Reads the next word of text, up to a space, and leaves it as a string.
            It skips any spaces before the word.

                PARSE-NAME hello TYPE  \ hello

            If there's no more text on the line, the length is 0.
            Copy it with SAVE-MEM if you need it for longer.

            See also: PARSE, CHAR, INCLUDE
            """,
            Lifetime.Owner("The string", "part of the line being read", "the next line is read")
        ] =
            new(state => {
                state.Tokens.Next();
                state.Stack.Push(state.SourceAddress() + state.Tokens.RuneStart, state.Tokens.RuneLength);

                return Result.Ok;
            }),

        ["WORD", """
            ( char "text" -- addr )

            Reads the text that follows, up to the next char, and leaves it as a counted string.
            It skips any of that character that come before the text.

                BL WORD hello COUNT TYPE  \ hello

            It throws exception -18 if the text is longer than 255 characters.

            PARSE and PARSE-NAME are usually easier to use, because most words don't want a counted string.

            See also: PARSE, PARSE-NAME, COUNT
            """,
            Lifetime.Owner("The string", "WORD's", "the next time you use WORD")
        ] =
            Delimited((state, delimiter) => {
                var text = delimiter == ' ' ? state.Tokens.Next() : state.Tokens.Next(delimiter);

                if (!TryPlace(state, State.ParseBuffer + 1, State.BufferSize - 1, text, out var length)) {
                    return new Error(Errors.ParsedOverflow, "Parsed text is too long.");
                }

                state.Memory[State.ParseBuffer] = length;

                if (length < State.BufferSize - 1) {
                    state.Memory[State.ParseBuffer + length + 1] = ' ';
                }

                state.Stack.Push(State.ParseBuffer);

                return Result.Ok;
            }),

        [">NUMBER", """
            ( ud1 addr1 u1 -- ud2 addr2 u2 )

            Turns the digits at the start of a string into a number.
            It stops at the first character that isn't a digit, and leaves what's left of the string.

                0 0 S" 42apples" >NUMBER TYPE  \ apples
                D.  \ 42

            The digits are added to the end of ud1, which is usually 0 to start with.
            Both ud1 and ud2 are double-cell numbers, so they take up two items each.
            Digits are read in the current number base.

            See also: >FLOAT, BASE, EVALUATE
            """,
            Lifetime.View()
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                var valid = TryPopRegion(state, out var address, out var length);
                var high = stateStack.Pop();
                var low = stateStack.Pop();

                if (!valid) {
                    return Errors.Range();
                }

                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                var value = DoubleCell(low, high);
                var converted = 0;

                while (converted < length && Number.TryGetDigit(state.Memory[address + converted], radix, out var digit)) {
                    value = value * (uint)radix + (uint)digit;
                    converted++;
                }

                PushDoubleCell(stateStack, value);
                stateStack.Push(address + converted, length - converted);

                return Result.Ok;
            }),

        // Comments
        ["(", """
            ( "text" -- )

            Starts a comment, which ends at the next closing parenthesis.
            Comments are ignored, so you can use them to explain your program.

                : SQUARE ( n -- n*n )  DUP * ;

            The space after ( is required, because ( is a word.
            In a file, or a block of a template, the comment can go on for several lines.

            See also: \
            """
        ] =
            Immediate(state => {
                var line = state.Source.Line;
                var column = state.TokenStart + 1;
                var text = state.Tokens.ReadUntil(')', out var closed);

                if (closed) {
                    Checker.Note(state, text);
                }

                while (!closed && state.Source is FileSource or TemplateSource) {
                    if (!state.Refill()) {
                        return new Error(Errors.EndOfFile, "Unclosed comment.") { Opened = (line, column) };
                    }

                    state.Tokens.ReadUntil(')', out closed);
                }

                return Result.Ok;
            }),

        ["\\", """
            ( "text" -- )

            Starts a comment, which goes up to the end of the line.
            Comments are ignored, so you can use them to explain your program.

            In these examples, the comments show what gets printed:

                2 3 + .  \ 5

            The space after \ is required, because \ is a word.
            In a block, where there are no separate lines, the comment goes up to the next multiple of 64 characters.

            See also: (
            """
        ] =
            Immediate(SkipLine),

        // Conditional compilation
        ["[IF]", """
            ( flag -- )

            Runs the code that follows only if the flag is true.
            The code goes up to [THEN], or up to [ELSE] if there's other code to run when the flag is false.

            Unlike IF, you can use it outside of definitions.
            It's useful for defining a word only if it doesn't already exist:

                [UNDEFINED] SQUARE [IF] : SQUARE ( n -- n*n )  DUP * ; [THEN]
                7 SQUARE .  \ 49

            The code can be several lines long, and can contain other [IF]s.
            In a file, an [IF] that skips to the end of the file without finding its [ELSE] or [THEN] is an error, at the line where the [IF] is.

            See also: [ELSE], [THEN], [DEFINED], [UNDEFINED], IF
            """
        ] =
            Immediate(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                return state.Stack.Pop() == 0 ? Skip(state, toElse: true) : Result.Ok;
            }),

        ["[ELSE]", """
            ( -- )

            Goes between [IF] and [THEN], to separate the code that runs if the flag is true from the code that runs if it's false.

                5 10 > [IF] .( Big) [ELSE] .( Small) [THEN]  \ Small

            See also: [IF], [THEN]
            """
        ] =
            Immediate(state => Skip(state, toElse: false)),

        ["[THEN]", """
            ( -- )

            Marks the end of the code that's controlled by [IF].

                15 10 > [IF] .( Big) [THEN]  \ Big

            See also: [IF], [ELSE]
            """
        ] =
            Immediate(_ => Result.Ok),

        ["[DEFINED]", """
            ( "name" -- flag )

            Tests whether there's a word with the name that follows.
            It leaves -1 if there is, or 0 if there isn't.

                [DEFINED] DUP .  \ -1
                [DEFINED] SQUARE .  \ 0

            It's often used with [IF], to make a program work in different Forths.

            See also: [UNDEFINED], [IF], FIND
            """
        ] =
            Immediate(state => Defined(state, defined: true)),

        ["[UNDEFINED]", """
            ( "name" -- flag )

            Tests whether there's no word with the name that follows.
            It leaves -1 if there isn't one, or 0 if there is.

                [UNDEFINED] DUP .  \ 0
                [UNDEFINED] SQUARE .  \ -1

            It's often used with [IF], to define a word only if it doesn't already exist.

            See also: [DEFINED], [IF], FIND
            """
        ] =
            Immediate(state => Defined(state, defined: false)),
    };

    private static Result Skip(State state, bool toElse) {
        var depth = 0;
        var line = state.Source.Line;
        var column = state.TokenStart + 1;

        while (true) {
            var token = state.Tokens.Next();
            if (token.IsEmpty) {
                if (!state.Refill()) {
                    return state.Source is FileSource
                        ? new Error(Errors.Conditional, $"Unclosed {(toElse ? "[IF]" : "[ELSE]")}.") { Opened = (line, column) }
                        : Result.Ok;
                }

                continue;
            }

            if (token.Equals("[IF]", StringComparison.OrdinalIgnoreCase)) {
                depth++;
            }
            else if (token.Equals("[ELSE]", StringComparison.OrdinalIgnoreCase)) {
                if (depth == 0 && toElse) {
                    return Result.Ok;
                }
            }
            else if (token.Equals("[THEN]", StringComparison.OrdinalIgnoreCase)) {
                if (depth-- == 0) {
                    return Result.Ok;
                }
            }
        }
    }

    private static Result Defined(State state, bool defined) {
        var name = state.Tokens.Next();
        if (name.IsEmpty) {
            return Errors.Name();
        }

        state.Stack.Push(Flag(state.TryFind(name, out _) == defined));
        return Result.Ok;
    }

    private static void SkipLine(State state) {
        if (state.Source.Block > 0) {
            state.Memory[State.In] = Math.Min((state.Memory[State.In] / Blocks.LineLength + 1) * Blocks.LineLength, state.Tokens.Length);
        }
        else {
            state.Tokens.SkipLine();
        }
    }

    private static Result ReadCharacter(State state, out long character) {
        character = 0;

        var token = state.Tokens.Next();
        if (token.IsEmpty) {
            return new Error(Errors.EmptyName, "Requires a character.");
        }

        Rune.DecodeFromUtf16(token, out var rune, out _);

        character = rune.Value;

        return Result.Ok;
    }
}
