using System.Buffers.Binary;
using System.Numerics;
using System.Text;

namespace Forth;

public static partial class Words {
    private static WordSet CoreWords() => new("Core") {
        // Stack
        ["DROP", """
            ( x -- )

            Removes the top item from the stack.

                1 2 3 DROP .S  \ <2> 1 2

            Use it to discard a result you don't need.
            For example, /MOD leaves a remainder with the quotient on top of it, and this keeps only the remainder:

                17 5 /MOD DROP .  \ 2

            See also: NIP, 2DROP, CLEAR
            """
        ] =
            Require((s, _) => { }),

        ["DUP", """
            ( x -- x x )

            Copies the top item on the stack.

                5 DUP .S  \ <2> 5 5

            Most words remove the items they use, so copy an item first if you'll need it again.
            This squares a number by multiplying it by a copy of itself:

                : SQUARE ( n -- n*n )  DUP * ;
                7 SQUARE .  \ 49

            See also: ?DUP, OVER, 2DUP
            """
        ] =
            Require(1, s => s.Push(s.Peek())),

        ["?DUP", """
            ( x -- 0 | x x )

            Copies the top item on the stack, unless it's zero.

                5 ?DUP . .  \ 5 5
                0 ?DUP .  \ 0

            It's mostly used before IF, which removes the item it tests.
            With ?DUP, a nonzero item is still there for the code inside the IF, and a zero doesn't leave anything behind:

                : REPORT ( n -- )  ?DUP IF . ." errors" ELSE ." No errors" THEN ;
                3 REPORT  \ 3 errors
                0 REPORT  \ No errors

            See also: DUP, IF
            """
        ] =
            Require((s, d) => {
                s.Push(d);

                if (d != 0) {
                    s.Push(d);
                }
            }),

        ["SWAP", """
            ( x1 x2 -- x2 x1 )

            Swaps the top two items on the stack.

                1 2 SWAP .S  \ <2> 2 1

            Use it when two items are in the wrong order for the next word.
            This subtracts a number from 100, so it has to put the 100 underneath:

                : REMAINING ( n -- n )  100 SWAP - ;
                30 REMAINING .  \ 70

            See also: ROT, 2SWAP
            """
        ] =
            Require(2, s => (s[1], s[0]) = (s[0], s[1])),

        ["OVER", """
            ( x1 x2 -- x1 x2 x1 )

            Copies the second item on the stack to the top.

                1 2 OVER .S  \ <3> 1 2 1

            Use it when you need the second item now and again later.
            This raises a number by a percentage, so it needs the number twice: to work out the increase, and to add the increase to.

                : RAISE ( n percent -- n )  OVER * 100 / + ;
                200 15 RAISE .  \ 230

            See also: DUP, TUCK, PICK, 2OVER
            """
        ] =
            Require(2, s => s.Push(s.PeekAt(1))),

        ["ROT", """
            ( x1 x2 x3 -- x2 x3 x1 )

            Moves the third item on the stack to the top.

                1 2 3 ROT .S  \ <3> 2 3 1

            Use it to reach an item that's under two others.
            This multiplies a price by a quantity, with a fee between them on the stack, then adds the fee:

                : TOTAL ( price fee quantity -- total )  ROT * + ;
                5 2 3 TOTAL .  \ 17

            See also: -ROT, SWAP, ROLL
            """
        ] =
            Require(3, s => (s[2], s[1], s[0]) = (s[1], s[0], s[2])),

        ["-ROT", """
            ( x1 x2 x3 -- x3 x1 x2 )

            Moves the top item on the stack below the next two.
            It's the reverse of ROT.

                1 2 3 -ROT .S  \ <3> 3 1 2

            Use it to set the top item aside while you work with the two below it.
            This multiplies a price by a quantity, then adds a fee:

                : TOTAL ( price quantity fee -- total )  -ROT * + ;
                5 3 2 TOTAL .  \ 17

            -ROT isn't part of the Forth 2012 standard.
            ROT ROT does the same thing and works in every Forth.

            See also: ROT, TUCK
            """
        ] =
            Require(3, s => (s[2], s[1], s[0]) = (s[0], s[2], s[1])),

        ["NIP", """
            ( x1 x2 -- x2 )

            Removes the second item from the stack.

                1 2 NIP .S  \ <1> 2

            Use it to discard a result that has one you need on top of it.
            For example, /MOD leaves a remainder with the quotient on top, and this keeps only the quotient:

                17 5 /MOD NIP .  \ 3

            See also: DROP, TUCK
            """
        ] =
            Require(2, s => {
                var b = s.Pop();
                s[0] = b;
            }),

        ["TUCK", """
            ( x1 x2 -- x2 x1 x2 )

            Copies the top item on the stack and puts the copy below the second item.

                1 2 TUCK .S  \ <3> 2 1 2

            Use it to keep a copy of the top item out of the way of the next word.
            In the Fibonacci sequence, each number is the sum of the two before it.
            This adds the last two while keeping the last one for the next step:

                : STEP ( a b -- b a+b )  TUCK + ;
                CLEAR 1 1 STEP STEP STEP .S  \ <2> 3 5

            See also: OVER, NIP, -ROT
            """
        ] =
            Require((s, b, a) => s.Push(b, a, b)),

        ["2DROP", """
            ( x1 x2 -- )

            Removes the top two items from the stack.

                1 2 3 4 2DROP .S  \ <2> 1 2

            Use it to discard two items that belong together, such as the address and length of a string, or the two halves of a double-cell number.

            See also: DROP, CLEAR
            """
        ] =
            Require((s, _, _) => { }),

        ["2DUP", """
            ( x1 x2 -- x1 x2 x1 x2 )

            Copies the top two items on the stack.

                1 2 2DUP .S  \ <4> 1 2 1 2

            Use it when a word is about to remove two items that you'll need again, as comparisons do.
            This puts two numbers in order, smallest first:

                : SORT ( n1 n2 -- n1 n2 )  2DUP > IF SWAP THEN ;
                CLEAR 8 3 SORT .S  \ <2> 3 8

            See also: DUP, 2OVER
            """
        ] =
            Require(2, s => s.Push(s.PeekAt(1), s.Peek())),

        ["2SWAP", """
            ( x1 x2 x3 x4 -- x3 x4 x1 x2 )

            Swaps the top two pairs of items on the stack.
            The two items in each pair stay in the same order.

                1 2 3 4 2SWAP .S  \ <4> 3 4 1 2

            Use it with values that take up two items, such as strings.
            Here, TYPE would print the second string first without it:

                S" Hello, " S" world!" 2SWAP TYPE TYPE  \ Hello, world!

            See also: SWAP, 2ROT
            """
        ] =
            Require((s, d, c, b, a) => s.Push(c, d, a, b)),

        ["2OVER", """
            ( x1 x2 x3 x4 -- x1 x2 x3 x4 x1 x2 )

            Copies the second pair of items on the stack to the top.

                1 2 3 4 2OVER .S  \ <6> 1 2 3 4 1 2

            Use it with values that take up two items, such as strings and double-cell numbers, when you need the second one now and again later.

            See also: OVER, 2DUP
            """
        ] =
            Require((s, d, c, b, a) => s.Push(a, b, c, d, a, b)),

        ["PICK", """
            ( xu ... x1 x0 u -- xu ... x1 x0 xu )

            Copies an item from anywhere on the stack to the top.
            The number u says how far down the item is, counting from 0 and not including u itself.

                10 20 30 2 PICK .S  \ <4> 10 20 30 10

            0 PICK is the same as DUP, and 1 PICK is the same as OVER.

            It throws exception -4 if the stack doesn't have that many items, or -24 if u is negative.

            If you often need items that are deep in the stack, local variables may be easier to follow.

            See also: DUP, OVER, ROLL, {:
            """
        ] =
            Require((s, n) => {
                if (n < 0) {
                    return Errors.Argument("Requires a non-negative integer.");
                }

                if (n >= s.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                s.Push(s.PeekAt((int)n));

                return Result.Ok;
            }),

        ["ROLL", """
            ( xu ... x1 x0 u -- xu-1 ... x1 x0 xu )

            Moves an item from anywhere on the stack to the top.
            The number u says how far down the item is, counting from 0 and not including u itself.

                10 20 30 40 3 ROLL .S  \ <4> 20 30 40 10

            0 ROLL does nothing, 1 ROLL is the same as SWAP, and 2 ROLL is the same as ROT.

            It throws exception -4 if the stack doesn't have that many items, or -24 if u is negative.

            See also: SWAP, ROT, PICK
            """
        ] =
            Require((s, n) => {
                if (n < 0) {
                    return Errors.Argument("Requires a non-negative integer.");
                }

                if (n >= s.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                var depth = (int)n;
                Span<long> above = depth <= 64 ? stackalloc long[depth] : new long[depth];

                for (var i = 0; i < depth; i++) {
                    above[i] = s.Pop();
                }

                var target = s.Pop();

                for (var i = depth - 1; i >= 0; i--) {
                    s.Push(above[i]);
                }

                s.Push(target);

                return Result.Ok;
            }),

        ["DEPTH", """
            ( -- n )

            Counts the items on the stack, not including n itself.

                10 20 30 DEPTH .  \ 3

            Floating-point numbers have their own stack, which FDEPTH counts.

            See also: .S, CLEAR, FDEPTH
            """
        ] =
            Do(s => s.Push(s.Count)),

        ["CLEAR", """
            ( ... -- )

            Removes every item from the stack.

                1 2 3 CLEAR .S  \ <0>

            Floating-point numbers and big integers have their own stacks, which CLEAR leaves alone.

            CLEAR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DROP, DEPTH
            """
        ] =
            Do(s => s.Clear()),

        // Return stack
        [">R", """
            ( x -- ) ( R: -- x )

            Moves the top item on the stack to the return stack, which is a second stack for setting items aside.

            Use it to get an item out of the way while you work with the ones below it, then bring it back with R>.
            This adds 1 to the second item:

                : 1+UNDER ( n x -- n x )  >R 1+ R> ;
                5 10 1+UNDER .S  \ <2> 6 10

            Bring every item back before the end of the definition that set it aside.
            Many other Forths crash if you don't, because they also use the return stack to run definitions.

            See also: R>, R@, 2>R, N>R
            """
        ] =
            Take((state, value) => state.ReturnStack.Push(value)),

        ["R>", """
            ( -- x ) ( R: x -- )

            Moves the top item on the return stack back to the stack.

                10 20 >R 1+ R> .S  \ <2> 11 20

            It throws exception -6 if the return stack is empty.

            See also: >R, R@, 2R>, NR>
            """
        ] =
            FromReturnStack(1, (returns, s) => s.Push(returns.Pop())),

        ["R@", """
            ( -- x ) ( R: x -- x )

            Copies the top item on the return stack to the stack.

            Use it when you need an item that you've set aside with >R more than once.
            This multiplies two numbers by the same amount:

                : SCALE ( n1 n2 n3 -- n1*n3 n2*n3 )  >R R@ * SWAP R> * SWAP ;
                2 3 10 SCALE .S  \ <2> 20 30

            It throws exception -6 if the return stack is empty.

            See also: >R, R>, 2R@
            """
        ] =
            FromReturnStack(1, (returns, s) => s.Push(returns.Peek())),

        ["2>R", """
            ( x1 x2 -- ) ( R: -- x1 x2 )

            Moves the top two items on the stack to the return stack, keeping them in the same order.

                1 2 3 4 2>R + 2R> .S  \ <3> 3 3 4

            Use it with values that take up two items, such as strings and double-cell numbers.

            See also: 2R>, 2R@, >R
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var second = stateStack.Pop();

                state.ReturnStack.Push(stateStack.Pop(), second);

                return Result.Ok;
            }),

        ["2R>", """
            ( -- x1 x2 ) ( R: x1 x2 -- )

            Moves the top two items on the return stack back to the stack, keeping them in the same order.

                1 2 3 4 2>R + 2R> .S  \ <3> 3 3 4

            It throws exception -6 if the return stack doesn't have two items.

            See also: 2>R, 2R@, R>
            """
        ] =
            FromReturnStack(2, (returns, s) => {
                var second = returns.Pop();
                s.Push(returns.Pop(), second);
            }),

        ["2R@", """
            ( -- x1 x2 ) ( R: x1 x2 -- x1 x2 )

            Copies the top two items on the return stack to the stack, keeping them in the same order.

                10 20 2>R 2R@ + 2R> .S  \ <3> 30 10 20

            It throws exception -6 if the return stack doesn't have two items.

            See also: 2>R, 2R>, R@
            """
        ] =
            FromReturnStack(2, (returns, s) => {
                var second = returns.Pop();
                var first = returns.Peek();

                returns.Push(second);
                s.Push(first, second);
            }),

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

        [".S", """
            ( -- )

            Prints every item on the stack without removing any of them.
            The number of items comes first, and the top of the stack is on the right.

                10 20 30 .S  \ <3> 10 20 30

            Use it to see what a word has done to the stack, especially when something goes wrong.
            Floating-point numbers and big integers have their own stacks, which .S doesn't show.

            See also: ., DEPTH, CLEAR
            """
        ] =
            new(state => {
                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                state.Output.Write($"<{state.Stack.Count}> {string.Concat(state.Stack.Reverse().Select(value => Number.Format(value, radix) + " "))}");

                return Result.Ok;
            }),

        ["CR", """
            ( -- )

            Starts a new line of output.

                ." One" CR ." Two"
                \ One
                \ Two

            See also: SPACE, EMIT, ."
            """
        ] =
            Write(state => state.Output.WriteLine()),

        ["SPACE", """
            ( -- )

            Prints a space.

                ." Hello" SPACE ." world"  \ Hello world

            See also: SPACES, BL, CR
            """
        ] =
            Write(state => state.Output.Write(" ")),

        ["SPACES", """
            ( n -- )

            Prints n spaces, or nothing if n is zero or negative.

                ." a" 5 SPACES ." b"  \ a     b

            See also: SPACE, .R
            """
        ] =
            Take((state, n) => state.Output.WriteSpaces(n)),

        ["EMIT", """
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

        ["TYPE", """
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

        // Characters
        ["BL", """
            ( -- char )

            Leaves the code for a space, which is 32.

                BL .  \ 32

            Use it where a word needs a character, to make it clear that you mean a space.

            See also: CHAR, SPACE, WORD
            """
        ] =
            Constant(' '),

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

        // Strings
        ["S\"", """
            ( "text" -- addr u )

            Makes a string from the text that follows it, up to the next quotation mark.
            It leaves the address of the first character and the number of characters.

                S" Hello" TYPE  \ Hello

            Inside a definition, the string is permanent.
            Outside of one it's temporary: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE.

            See also: S\", C", TYPE, MOVE
            """
        ] =
            Immediate(state => StringLiteral(state, state.Tokens.ReadUntil('"', out _))),

        ["S\\\"", """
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
            """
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

        ["C\"", """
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

        ["COUNT", """
            ( addr1 -- addr2 u )

            Turns the address of a counted string into the address of its first character and its length.

                C" Hello" COUNT TYPE  \ Hello

            A counted string is stored in memory as its length, followed by its characters.

            See also: C", WORD, TYPE
            """
        ] =
            Address((state, address) => state.Stack.Push(address + 1, state.Memory[address])),

        // Parsing
        ["PARSE", """
            ( char "text" -- addr u )

            Reads the text that follows, up to the next char, and leaves it as a string.

                CHAR ; PARSE some text; TYPE  \ some text

            Use it to make words that read text from the program.
            This prints whatever comes before the next exclamation mark:

                : SHOUT ( "text" -- )  [CHAR] ! PARSE TYPE ." !!!" ;
                SHOUT Hello!  \ Hello!!!

            The string is only there until the next line is read, so copy it if you need it for longer.

            See also: PARSE-NAME, WORD, S"
            """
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
            The string is only there until the next line is read, so copy it if you need it for longer.

            See also: PARSE, CHAR, INCLUDE
            """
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

            The string is replaced the next time you use WORD.
            It throws exception -18 if the text is longer than 255 characters.

            PARSE and PARSE-NAME are usually easier to use, because most words don't want a counted string.

            See also: PARSE, PARSE-NAME, COUNT
            """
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
            """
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

        // Number formatting
        ["BASE", """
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

        ["DECIMAL", """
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

        ["HEX", """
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

        ["U.", """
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

        ["DEC.", """
            ( n -- )

            Prints a number in decimal, followed by a space, whatever the number base is.

                HEX FF DEC. DECIMAL  \ 255

            DEC. isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HEX., BIN., ., DECIMAL
            """
        ] =
            Take((state, value) => state.Output.Write($"{Number.Format(value, 10)} ")),

        ["HEX.", """
            ( u -- )

            Prints an unsigned number in hexadecimal with a $ in front, followed by a space, whatever the number base is.

                255 HEX.  \ $FF
                -1 HEX.  \ $FFFFFFFFFFFFFFFF

            With the $ in front, you can type the number back in as it is.

            HEX. isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DEC., BIN., U., HEX
            """
        ] =
            Take((state, value) => state.Output.Write($"${Number.Format((ulong)value, negative: false, 16, stackalloc char[Number.MaxLength])} ")),

        ["BIN.", """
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

        [".R", """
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

        ["U.R", """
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

            See also: #, #S, HOLD, SIGN, #>
            """
        ] =
            new(state => {
                state.Hold = State.HoldEnd;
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

        ["#S", """
            ( ud1 -- ud2 )

            Adds all the digits that are left to the text that's being built between <# and #>.
            It adds at least one digit, so zero is shown as 0, and ud2 is always zero.

                : .HASH ( n -- )  0 <# #S [CHAR] # HOLD #> TYPE ;
                42 .HASH  \ #42

            See also: #, <#, #>
            """
        ] =
            Converting(all: true),

        ["HOLD", """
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

        ["HOLDS", """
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

        ["SIGN", """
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

                state.Stack.Pop();
                state.Stack.Pop();
                state.Stack.Push(state.Hold, State.HoldEnd - state.Hold);

                return Result.Ok;
            }),

        // Input
        ["KEY", """
            ( -- char )

            Waits for a key to be pressed and leaves its character code.
            The character isn't shown on the screen.

                : WAIT-FOR-KEY ( -- )  ." Press any key" KEY DROP ;

            For keys that aren't characters, such as the arrow keys, use EKEY.

            If the input comes from a file or another program, KEY reads the next character from there.
            It throws exception -39 if there isn't one.

            Other tasks take turns while KEY waits.

            See also: KEY?, EKEY, ACCEPT, PAUSE
            """
        ] =
            new(state => state.Scheduler.AwaitKey(state.Input) is Error error ? error
                : state.Input.ReadKey() is int key ? Literal(key)(state)
                : new Error(Errors.EndOfFile, "End of input.")),

        ["ACCEPT", """
            ( addr u1 -- u2 )

            Waits for a line to be typed, and stores it in memory at addr.
            It stores up to u1 characters, ignoring any more, and u2 is the number that it stored.

            This asks for a name, then uses it:

                CREATE NAME 40 ALLOT
                : ASK ( -- )  ." What's your name? " NAME 40 ACCEPT ." Hello, " NAME SWAP TYPE ;

            If the input comes from a file or another program, ACCEPT reads the next line from there.
            It throws exception -39 if there isn't one.

            See also: KEY, REFILL, TYPE
            """
        ] =
            Region((state, address, capacity) => {
                if (state.Input.ReadLine() is not string line) {
                    return new Error(Errors.EndOfFile, "End of input.");
                }

                TryPlace(state, address, capacity, line, out var count);
                state.Stack.Push(count);

                return Result.Ok;
            }),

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

            <= isn't part of the Forth 2012 standard.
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

            >= isn't part of the Forth 2012 standard.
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

            See also: 0<>, NOT, =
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
        ["NOT", """
            ( x -- flag )

            Reverses a flag: true becomes false, and false becomes true.

                TRUE NOT .  \ 0
                FALSE NOT .  \ -1

            It does the same thing as 0=, so any number except 0 becomes false.
            To reverse every bit of a number, use INVERT.

            NOT isn't part of the Forth 2012 standard, and it reverses every bit in some other Forths, so use 0= in programs that need to run on them.

            See also: 0=, INVERT, AND, OR
            """
        ] =
            Predicate(a => a == 0),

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

            See also: NEGATE, 0=, NOT, AND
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

            ARSHIFT isn't part of the Forth 2012 standard, so other Forths may not have it.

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

            ROL isn't part of the Forth 2012 standard, so other Forths may not have it.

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

            ROR isn't part of the Forth 2012 standard, so other Forths may not have it.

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

            CTZ isn't part of the Forth 2012 standard, so other Forths may not have it.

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

        // Memory
        ["@", """
            ( addr -- x )

            Reads the number that's stored in memory at addr.
            It's usually pronounced "fetch".

                VARIABLE AGE
                30 AGE !
                AGE @ .  \ 30

            It throws exception -9 if addr is outside your program's memory.

            See also: !, VARIABLE, 2@, C@, F@
            """
        ] =
            Fetching((state, address) => state.Memory[address]),

        ["!", """
            ( x addr -- )

            Stores a number in memory at addr, replacing what was there.
            It's usually pronounced "store".

                VARIABLE AGE
                30 AGE !
                AGE @ .  \ 30

            It throws exception -9 if addr is outside your program's memory.

            See also: @, +!, VARIABLE, 2!, F!
            """
        ] =
            Address((state, address, value) => state.Memory[address] = value),

        ["+!", """
            ( n addr -- )

            Adds a number to the one that's stored in memory at addr.

                VARIABLE SCORE
                10 SCORE +!
                5 SCORE +!
                SCORE @ .  \ 15

            It throws exception -9 if addr is outside your program's memory.

            See also: !, @, +
            """
        ] =
            Address((state, address, value) => state.Memory[address] += value),

        ["C@", """
            ( addr -- char )

            Reads the character that's stored in memory at addr.

                S" Hello" DROP C@ EMIT  \ H

            A character takes up a whole cell in Ian's Forth, so C@ does the same thing as @.
            They're different in most other Forths, so use C@ for characters and @ for numbers.

            It throws exception -9 if addr is outside your program's memory.

            See also: C!, @, COUNT
            """
        ] =
            Fetching((state, address) => state.Memory[address]),

        ["C!", """
            ( char addr -- )

            Stores a character in memory at addr, replacing what was there.

                S" Hello" PAD SWAP MOVE
                CHAR J PAD C!
                PAD 5 TYPE  \ Jello

            A character takes up a whole cell in Ian's Forth, so C! does the same thing as !.
            They're different in most other Forths, so use C! for characters and ! for numbers.

            It throws exception -9 if addr is outside your program's memory.

            See also: C@, C,, !
            """
        ] =
            Address((state, address, value) => state.Memory[address] = value),

        ["2@", """
            ( addr -- x1 x2 )

            Reads two items that are stored next to each other in memory.
            The item at addr becomes the top one, and the one after it goes below that.

                2VARIABLE POINT
                3 4 POINT 2!
                POINT 2@ .S  \ <2> 3 4

            Use it with values that take up two items, such as double-cell numbers.
            It throws exception -9 if either address is outside your program's memory.

            See also: 2!, 2VARIABLE, @
            """
        ] =
            Cells(2, (state, address) => {
                state.Stack.Push(state.Memory[address + 1]);
                state.Stack.Push(state.Memory[address]);
                return Result.Ok;
            }),

        ["2!", """
            ( x1 x2 addr -- )

            Stores two items next to each other in memory.
            The top item x2 is stored at addr, and x1 is stored after it.

                2VARIABLE POINT
                3 4 POINT 2!
                POINT 2@ .S  \ <2> 3 4

            Use it with values that take up two items, such as double-cell numbers.
            It throws exception -9 if either address is outside your program's memory.

            See also: 2@, 2VARIABLE, !
            """
        ] =
            Cells(2, (state, address) => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(3);
                }

                state.Memory[address] = state.Stack.Pop();
                state.Memory[address + 1] = state.Stack.Pop();

                return Result.Ok;
            }),

        ["HERE", """
            ( -- addr )

            Leaves the address of the next free cell in your program's memory.
            That's where words such as , and ALLOT reserve memory.

                HERE 10 , 20 , 30 ,
                1 CELLS + @ .  \ 20

            See also: ALLOT, UNUSED, CREATE, ,
            """
        ] =
            new(state => {
                state.Stack.Push(state.Memory.Here);
                return Result.Ok;
            }),

        ["UNUSED", """
            ( -- u )

            Leaves the number of cells of memory that are still free for your program to use.

                UNUSED 100 ALLOT UNUSED - .  \ 100

            This doesn't include the memory that ALLOCATE uses.

            See also: HERE, ALLOT
            """
        ] =
            new(state => {
                state.Stack.Push(Memory.Limit - state.Memory.Here);
                return Result.Ok;
            }),

        ["ALLOT", """
            ( n -- )

            Reserves the next n cells of your program's memory.
            It's often used after CREATE, to give the memory a name:

                CREATE SCORES 10 CELLS ALLOT
                95 SCORES !
                SCORES @ .  \ 95

            The new cells contain 0.
            A negative number gives back memory that was reserved most recently.

            It throws exception -8 if there isn't enough memory, or -24 if you give back more than was reserved.

            See also: CREATE, HERE, BUFFER:, ALLOCATE
            """
        ] =
            Take((state, n) =>
                state.Memory.TryAllot(n)
                ? Result.Ok
                : n < 0
                    ? Errors.Argument("Cannot release more memory than was allotted.")
                    : new Error(Errors.DictionaryOverflow, "Not enough memory.")),

        [",", """
            ( x -- )

            Reserves the next cell of your program's memory and stores a number in it.

            Use it after CREATE to make a table:

                CREATE PRIMES 2 , 3 , 5 , 7 , 11 ,
                PRIMES 3 CELLS + @ .  \ 7

            See also: CREATE, ALLOT, HERE, C,
            """
        ] =
            Take((state, value) => state.Memory.Add(value)),

        ["C,", """
            ( char -- )

            Reserves the next cell of your program's memory and stores a character in it.

                CREATE WORDS-START 'H' C, 'i' C,
                WORDS-START 2 TYPE  \ Hi

            A character takes up a whole cell in Ian's Forth, so C, does the same thing as , does.
            They're different in most other Forths, so use C, for characters and , for numbers.

            See also: ,, C!, ALLOT
            """
        ] =
            Take((state, value) => state.Memory.Add(value)),

        ["CELLS", """
            ( n1 -- n2 )

            Changes a number of cells into the distance between addresses that they cover.

                CREATE SCORES 10 CELLS ALLOT
                95 SCORES 3 CELLS + !
                SCORES 3 CELLS + @ .  \ 95

            Each address in Ian's Forth holds a whole cell, so CELLS doesn't change the number.
            In most other Forths each address holds a byte, so use CELLS to make programs work in both.

            See also: CELL+, CHARS, ALLOT
            """
        ] =
            Operator(a => a),

        ["CELL+", """
            ( addr1 -- addr2 )

            Changes the address of a cell into the address of the next one.

                CREATE PAIR 10 , 20 ,
                PAIR CELL+ @ .  \ 20

            Each address in Ian's Forth holds a whole cell, so CELL+ does the same thing as 1+.
            In most other Forths each address holds a byte, so use CELL+ to make programs work in both.

            See also: CELLS, CHAR+, 1+
            """
        ] =
            Operator(a => a + 1),

        ["CHARS", """
            ( n1 -- n2 )

            Changes a number of characters into the distance between addresses that they cover.

                CREATE NAME 40 CHARS ALLOT

            A character takes up one address in Ian's Forth, so CHARS doesn't change the number.

            See also: CHAR+, CELLS
            """
        ] =
            Operator(a => a),

        ["CHAR+", """
            ( addr1 -- addr2 )

            Changes the address of a character into the address of the next one.

                S" Hello" DROP CHAR+ C@ EMIT  \ e

            A character takes up one address in Ian's Forth, so CHAR+ does the same thing as 1+.

            See also: CHARS, CELL+, XCHAR+
            """
        ] =
            Operator(a => a + 1),

        ["ALIGN", """
            ( -- )

            Moves the next free address in memory forward to one where a number can be stored.

            A number can be stored at any address in Ian's Forth, so ALIGN does nothing.
            Some other Forths need it between a word that stores characters, such as C, and one that stores numbers.

            See also: ALIGNED, HERE, C,
            """
        ] =
            new(_ => Result.Ok),

        ["ALIGNED", """
            ( addr1 -- addr2 )

            Leaves the first address, starting from addr1, where a number can be stored.

            A number can be stored at any address in Ian's Forth, so ALIGNED doesn't change the address.

            See also: ALIGN, CELLS
            """
        ] =
            Operator(a => a),

        ["MOVE", """
            ( addr1 addr2 u -- )

            Copies u cells of memory from addr1 to addr2.

            Use it to keep a copy of a string:

                CREATE NAME 40 ALLOT
                S" Ada" NAME SWAP MOVE
                NAME 3 TYPE  \ Ada

            It works even if the two places overlap.
            It throws exception -9 if either place is outside your program's memory.

            See also: CMOVE, FILL, S"
            """
        ] =
            Copying((memory, source, target, length) => memory.Span(source, length).CopyTo(memory.Span(target, length))),

        ["CMOVE", """
            ( addr1 addr2 u -- )

            Copies u characters in memory from addr1 to addr2, one at a time, starting with the first.

            This is different from MOVE if the two places overlap, because it can copy characters that it has already copied.
            That makes it possible to repeat a pattern:

                S" ab" PAD SWAP MOVE
                PAD PAD 2 + 8 CMOVE
                PAD 10 TYPE  \ ababababab

            It throws exception -9 if either place is outside your program's memory.

            See also: CMOVE>, MOVE
            """
        ] =
            Copying((memory, source, target, length) => {
                for (var i = 0; i < length; i++) {
                    memory[target + i] = memory[source + i];
                }
            }),

        ["CMOVE>", """
            ( addr1 addr2 u -- )

            Copies u characters in memory from addr1 to addr2, one at a time, starting with the last.

            Use it to move characters to a higher address that overlaps where they are now:

                S" ello" PAD SWAP MOVE
                PAD PAD 1+ 4 CMOVE>
                CHAR H PAD C!
                PAD 5 TYPE  \ Hello

            MOVE handles overlapping places by itself, so it's usually easier to use.
            It throws exception -9 if either place is outside your program's memory.

            See also: CMOVE, MOVE
            """
        ] =
            Copying((memory, source, target, length) => {
                for (var i = length - 1; i >= 0; i--) {
                    memory[target + i] = memory[source + i];
                }
            }),

        ["FILL", """
            ( addr u char -- )

            Stores the same character in each of the u cells of memory that start at addr.

                PAD 5 CHAR - FILL
                PAD 5 TYPE  \ -----

            It throws exception -9 if any of the cells are outside your program's memory.

            See also: ERASE, BLANK, MOVE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var value = state.Stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                state.Memory.Span(address, length).Fill(value);

                return Result.Ok;
            }),

        ["ERASE", """
            ( addr u -- )

            Stores 0 in each of the u cells of memory that start at addr.

                CREATE SCORES 1 , 2 , 3 ,
                SCORES 3 ERASE
                SCORES @ .  \ 0

            It throws exception -9 if any of the cells are outside your program's memory.

            See also: FILL, BLANK
            """
        ] =
            Region((state, address, length) => state.Memory.Span(address, length).Fill(0)),

        ["BLANK", """
            ( addr u -- )

            Stores a space in each of the u cells of memory that start at addr.

                CREATE NAME 40 ALLOT
                NAME 40 BLANK
                NAME C@ .  \ 32

            It throws exception -9 if any of the cells are outside your program's memory.

            See also: FILL, ERASE, -TRAILING
            """
        ] =
            Region((state, address, length) => state.Memory.Span(address, length).Fill(' ')),

        ["PAD", """
            ( -- addr )

            Leaves the address of 256 cells of memory that you can use for anything temporary.

                S" Hello" PAD SWAP MOVE
                PAD 5 TYPE  \ Hello

            None of the built-in words change what's there.

            See also: ALLOT, BUFFER:, ALLOCATE
            """
        ] =
            Constant(State.Pad),
    };

    [Inline]
    private static Word FromReturnStack(int count, Action<Stack<long>, Stack<long>> take) => new(state => {
        if (state.ReturnStack.Count < count) {
            return Errors.ReturnUnderflow(count);
        }

        take(state.ReturnStack, state.Stack);

        return Result.Ok;
    });

    [Inline]
    private static Word Copying(Action<Memory, long, long, int> copy) => new(state => {
        var stateStack = state.Stack;

        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var length = stateStack.Pop();
        var target = stateStack.Pop();
        var source = stateStack.Pop();

        if (!state.Memory.Contains(source, length) || !state.Memory.Contains(target, length)) {
            return Errors.Range();
        }

        copy(state.Memory, source, target, (int)length);

        return Result.Ok;
    });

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

        if (state.Hold == State.HoldBuffer) {
            return new Error(Errors.PicturedOverflow, "Pictured output is too long.");
        }

        state.Memory[--state.Hold] = character;

        return Result.Ok;
    }

    private static Result StringLiteral(State state, ReadOnlySpan<char> text) {
        if (!state.IsCompiling) {
            if (state.Transient(text, out var address, out var count) is Error error) {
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
