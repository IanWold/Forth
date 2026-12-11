using System.Text;

namespace Forth;

public static partial class Words {
    private static WordSet ToolWords() => new("Tools") {
        // Tools
        ["?", """
            ( addr -- )

            Prints the number that's stored in memory at addr, followed by a space.

                VARIABLE AGE
                30 AGE !
                AGE ?  \ 30

            It throws exception -9 if addr is outside your program's memory.

            See also: @, ., DUMP
            """
        ] =
            Address((state, address) => PrintNumber(state, state.Memory[address], unsigned: false)),

        ["DUMP", """
            ( addr u -- )

            Prints the u cells of memory that start at addr.
            Each line shows an address, and then up to four cells.

                S" Hello" PAD SWAP MOVE
                PAD 5 DUMP
                \ 0: 72 101 108 108
                \ 4: 111

            The numbers are in the current number base.
            It throws exception -9 if any of the cells are outside your program's memory.

            See also: ?, .S, TYPE
            """
        ] =
            Region((state, address, length) => {
                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                for (var row = 0; row < length; row += 4) {
                    var line = new StringBuilder($"{Number.Format(address + row, radix)}:");
                    var count = Math.Min(4, length - row);

                    foreach (var value in state.Memory.Span(address + row, count)) {
                        line.Append(' ').Append(Number.Format(value, radix));
                    }

                    state.Output.WriteLine(line.ToString());
                }

                return Result.Ok;
            }),

        ["HELP", """
            ( "name" -- )

            Explains a word.
            HELP DUP explains DUP, for example.

            The first line of the explanation shows what the word does to the stack.
            On the left of the dashes are the items it takes, and on the right are the items it leaves.
            The top of the stack is the last item on each side, so ( x1 x2 -- x2 x1 ) swaps the top two items.
            An item in quotes, like "name" above, isn't on the stack: it's text that you type after the word.
            Items after F: are on the floating-point stack, and items after R: are on the return stack.

            The letters show what kind of item each one is:

            - x is any item.
            - n is a number, and u is a number that's never negative.
            - d and ud are double-cell numbers, which take up two items each.
            - r is a floating-point number.
            - char is the code of a character.
            - flag is -1 for true or 0 for false.
            - addr is an address in memory, and a string is an addr with its length u.
            - xt is an execution token, which is a number that stands for a word.
            - ior is 0 if something worked, or an exception number if it didn't.

            In the examples, the text after \ shows what gets printed.

            For a word that you've defined, HELP shows the definition:

                : SQUARE ( n -- n*n )  DUP * ;
                HELP SQUARE  \ : SQUARE ( n -- n*n )  DUP * ;

            You can also get help from the command line, as in ians-forth --help dup.
            Put quotes around names that contain characters like > and *, which mean something else there.

            HELP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SEE, WORDS
            """
        ] =
            new(state => Find(state, word => {
                state.Output.WriteWrapped(word.Help);
                return Result.Ok;
            })),

        ["SEE", """
            ( "name" -- )

            Shows how a word was defined.

                : SQUARE ( n -- n*n )  DUP * ;
                SEE SQUARE  \ : SQUARE ( n -- n*n )  DUP * ;

            Built-in words don't have a definition to show, so use HELP to find out about them.

            See also: HELP, WORDS
            """
        ] =
            new(state => Find(state, word => {
                state.Output.WriteLine(word.Source ?? $"{word.Name} is built in.");
                return Result.Ok;
            })),

        ["WORDS", """
            ( -- )

            Prints the names of all the words that you can use, in alphabetical order.

            If you've added other word lists to the search order, it only prints the words in the first one.

            See also: HELP, SEE, ORDER
            """
        ] =
            new(state => {
                if (state.Order is [var first, ..]) {
                    state.Output.WriteLine(string.Join(" ", state.Contents(first).Select(word => word.Name).Order(StringComparer.OrdinalIgnoreCase)));
                }

                return Result.Ok;
            }),

        ["N>R", """
            ( xn ... x1 n -- ) ( R: -- xn ... x1 n )

            Moves the top n items on the stack to the return stack, along with the number n.

                1 2 3 2 N>R .S  \ <1> 1
                NR> .S  \ <4> 1 2 3 2

            Use NR> to bring them back, in the same order.

            See also: NR>, >R, 2>R
            """
        ] =
            Take((state, n) => {
                if (n < 0 || n > state.Stack.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                Span<long> items = n <= 64 ? stackalloc long[(int)n] : new long[n];

                for (var i = 0; i < n; i++) {
                    items[i] = state.Stack.Pop();
                }

                for (var i = (int)n - 1; i >= 0; i--) {
                    state.ReturnStack.Push(items[i]);
                }

                state.ReturnStack.Push(n);
            
                return Result.Ok;
            }),

        ["NR>", """
            ( -- xn ... x1 n ) ( R: xn ... x1 n -- )

            Brings back the items that N>R moved to the return stack, along with how many there were.

                1 2 3 2 N>R .S  \ <1> 1
                NR> .S  \ <4> 1 2 3 2

            It throws exception -6 if the items aren't there.

            See also: N>R, R>, 2R>
            """
        ] =
            new(state => {
                var returns = state.ReturnStack;

                if (returns.Count < 1 || returns.Peek() < 0 || returns.Peek() >= returns.Count) {
                    return Errors.ReturnUnderflow(1);
                }

                var n = returns.Pop();
                Span<long> items = n <= 64 ? stackalloc long[(int)n] : new long[n];

                for (var i = 0; i < n; i++) {
                    items[i] = returns.Pop();
                }

                for (var i = (int)n - 1; i >= 0; i--) {
                    state.Stack.Push(items[i]);
                }

                state.Stack.Push(n);

                return Result.Ok;
            }),

        ["SYNONYM", """
            ( "name1" "name2" -- )

            Makes a new word name1 that does the same thing as the word name2.

                SYNONYM PRINT .
                5 PRINT  \ 5

            See also: :, DEFER
            """
        ] =
            Defining((state, name) => Find(state, word => {
                state.Define(name, word with { Source = $"SYNONYM {name} {word.Name}" });
                return Result.Ok;
            })),

        ["NAME>STRING", """
            ( nt -- addr u )

            Leaves the name of a word as a string.
            The word is the one with the name token nt, which is a number that TRAVERSE-WORDLIST leaves.

                : .NAME ( nt -- flag )  NAME>STRING TYPE FALSE ;
                ' .NAME FORTH-WORDLIST TRAVERSE-WORDLIST  \ .NAME

            See also: TRAVERSE-WORDLIST, NAME>INTERPRET, NAME>COMPILE
            """
        ] =
            Resolving((state, word) => {
                state.Stack.Push(state.NameAddress(word), word.Name.EnumerateRunes().Count());
                return Result.Ok;
            }),

        ["NAME>INTERPRET", """
            ( nt -- xt )

            Leaves the execution token of a word, for running it.
            The word is the one with the name token nt, which is a number that TRAVERSE-WORDLIST leaves.

                : RUN ( nt -- flag )  NAME>INTERPRET EXECUTE FALSE ;
                : HI ( -- )  ." Hello" ;
                ' RUN FORTH-WORDLIST TRAVERSE-WORDLIST  \ Hello

            See also: TRAVERSE-WORDLIST, NAME>STRING, NAME>COMPILE, EXECUTE
            """
        ] =
            Resolving((state, word) => {
                state.Stack.Push(state.ExecutionToken(word));
                return Result.Ok;
            }),

        ["NAME>COMPILE", """
            ( nt -- x xt )

            Leaves two items that add a word to the definition that's being written.
            Using EXECUTE on xt adds the word, or runs it if it's immediate.
            The word is the one with the name token nt, which is a number that TRAVERSE-WORDLIST leaves.

                : ADD-WORD ( nt -- )  NAME>COMPILE EXECUTE ;

            See also: TRAVERSE-WORDLIST, NAME>INTERPRET, COMPILE,, IMMEDIATE
            """
        ] =
            Resolving((state, word) => {
                state.Stack.Push(state.ExecutionToken(word), state.ExecutionToken(Dictionary[word.Immediate ? "EXECUTE" : "COMPILE,"]));
                return Result.Ok;
            }),

        ["TRAVERSE-WORDLIST", """
            ( xt wid -- )

            Runs a word once for each of the words in a word list, starting with the newest.

            Each time, the word with the execution token xt gets a name token, which is a number that stands for one of the words in the list.
            It has to leave a flag, which is true to go on to the next word or false to stop.

                WORDLIST CONSTANT SHAPES
                SHAPES SET-CURRENT : CIRCLE ; : SQUARE ; FORTH-WORDLIST SET-CURRENT
                : .NAME ( nt -- flag )  NAME>STRING TYPE SPACE TRUE ;
                ' .NAME SHAPES TRAVERSE-WORDLIST  \ SQUARE CIRCLE

            It includes words that have been replaced by newer ones with the same name.

            See also: NAME>STRING, NAME>INTERPRET, NAME>COMPILE, WORDS, WORDLIST
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var id = stateStack.Pop();
                var token = stateStack.Pop();

                if (!state.TryGetWordList(id, out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                foreach (var word in state.Contents(list, hidden: true).ToList()) {
                    stateStack.Push(state.ExecutionToken(word));

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }

                    if (stateStack.Count < 1) {
                        return Errors.Underflow(1);
                    }

                    if (stateStack.Pop() == 0) {
                        break;
                    }
                }

                return Result.Ok;
            }),

        ["ENVIRONMENT?", """
            ( addr u -- 0 | ... -1 )

            Looks up a fact about Ian's Forth.
            If it knows about what the string asks for, it leaves the answer and -1.
            If it doesn't, it only leaves 0.

                S" MAX-N" ENVIRONMENT? . .  \ -1 9223372036854775807

            These are the ones that it knows about:

            - /COUNTED-STRING is the longest that a counted string can be.
            - /HOLD is how many characters fit between <# and #>.
            - /PAD is how many cells there are at PAD.
            - ADDRESS-UNIT-BITS is how many bits are stored at each address.
            - FLOORED is true if / rounds down, or false if it rounds toward zero.
            - MAX-CHAR is the largest character code.
            - MAX-N and MAX-U are the largest ordinary number and unsigned number.
            - MAX-D and MAX-UD are the largest double-cell number and unsigned double-cell number.
            - MAX-FLOAT is the largest floating-point number.
            - STACK-CELLS, RETURN-STACK-CELLS and FLOATING-STACK are how many items programs can expect to fit on each stack.
            - #LOCALS is how many local variables a definition can have.
            - WORDLISTS is how many word lists can be in the search order.

            Programs written for older Forths might also ask whether a set of words is available, such as FLOATING or FILE-EXT.

            See also: [DEFINED], UNUSED
            """
        ] =
            Text((state, query) => {
                object[] values = query.ToUpperInvariant() switch {
                    "/COUNTED-STRING" => [255],
                    "/HOLD" => [State.BufferSize],
                    "/PAD" => [State.BufferSize],
                    "ADDRESS-UNIT-BITS" => [64],
                    "FLOORED" => [Flag(false)],
                    "MAX-CHAR" => [0x10FFFF],
                    "MAX-D" => [-1L, long.MaxValue],
                    "MAX-N" => [long.MaxValue],
                    "MAX-U" => [-1L],
                    "MAX-UD" => [-1L, -1L],
                    "RETURN-STACK-CELLS" => [1 << 20],
                    "STACK-CELLS" => [1 << 20],
                    "FLOATING-STACK" => [1 << 20],
                    "MAX-FLOAT" => [double.MaxValue],
                    "#LOCALS" => [1 << 16],
                    "WORDLISTS" => [1 << 16],
                    "BLOCK" or "BLOCK-EXT" or "CORE" or "CORE-EXT" or "DOUBLE" or "DOUBLE-EXT" or "EXCEPTION" or "EXCEPTION-EXT"
                        or "FACILITY" or "FACILITY-EXT" or "FILE" or "FILE-EXT" or "FLOATING" or "FLOATING-EXT" or "LOCALS"
                        or "LOCALS-EXT" or "MEMORY-ALLOC" or "MEMORY-ALLOC-EXT" or "SEARCH-ORDER" or "SEARCH-ORDER-EXT"
                        or "STRING" or "STRING-EXT" or "TOOLS" or "TOOLS-EXT" or "XCHAR" or "XCHAR-EXT" => [Flag(true)],
                    _ => [],
                };

                foreach (var value in values) {
                    if (value is double real) {
                        state.Floats.Push(real);
                    }
                    else {
                        state.Stack.Push(Convert.ToInt64(value));
                    }
                }

                state.Stack.Push(Flag(values.Length > 0));
                return Result.Ok;
            }),

        ["BYE", """
            ( -- )

            Leaves Ian's Forth.

            You can also type exit at the prompt.

            See also: QUIT, ABORT
            """
        ] =
            new(_ => Result.Bye),

        // Search order
        ["FORTH-WORDLIST", """
            ( -- wid )

            Leaves the number of the word list that contains the built-in words.
            Words that you define go there too, unless you choose another word list.

                S" DUP" FORTH-WORDLIST SEARCH-WORDLIST . DROP  \ -1

            See also: WORDLIST, FORTH, SEARCH-WORDLIST, SET-CURRENT
            """
        ] =
            new(state => {
                state.Stack.Push(state.Forth.Id);
                return Result.Ok;
            }),

        ["WORDLIST", """
            ( -- wid )

            Makes a new, empty word list, and leaves a number that stands for it.

            A word list is a group of words.
            Keeping words in their own list means that their names can't clash with others:

                WORDLIST CONSTANT SHAPES
                SHAPES SET-CURRENT
                : SQUARE ( -- )  ." A square" ;
                FORTH-WORDLIST SET-CURRENT
                [DEFINED] SQUARE .  \ 0
                S" SQUARE" SHAPES SEARCH-WORDLIST DROP EXECUTE  \ A square

            To use the words normally, add the list to the search order with SET-ORDER.

            See also: SET-ORDER, SET-CURRENT, SEARCH-WORDLIST, FORTH-WORDLIST
            """
        ] =
            new(state => {
                state.Stack.Push(state.CreateWordList().Id);
                return Result.Ok;
            }),

        ["GET-ORDER", """
            ( -- widn ... wid1 n )

            Leaves the search order, which is the word lists that Ian's Forth looks in to find a word.
            The number n on top is how many there are, and wid1 is the one that it looks in first.

                GET-ORDER .S  \ <2> 1 1

            See also: SET-ORDER, ORDER, GET-CURRENT
            """
        ] =
            new(state => {
                for (var i = state.Order.Count - 1; i >= 0; i--) {
                    state.Stack.Push(state.Order[i].Id);
                }

                state.Stack.Push(state.Order.Count);
                return Result.Ok;
            }),

        ["SET-ORDER", """
            ( widn ... wid1 n -- )

            Sets the search order, which is the word lists that Ian's Forth looks in to find a word.
            The number n on top is how many there are, and wid1 is the one that it looks in first.

            This adds a word list to the start of the search order:

                WORDLIST CONSTANT SHAPES
                GET-ORDER SHAPES SWAP 1+ SET-ORDER
                ORDER
                \ Search order: 2 FORTH
                \ Compilation: FORTH

            If n is -1, it goes back to the usual search order, which is only FORTH-WORDLIST.
            If n is 0, Ian's Forth can't find any words at all, so you'd have to start it again.

            See also: GET-ORDER, ORDER, ALSO, ONLY, SET-CURRENT
            """
        ] =
            Take((state, n) => {
                if (n == -1) {
                    state.SetOrder([state.Forth]);
                    return Result.Ok;
                }

                if (n < 0 || n > state.Stack.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                var lists = new List<WordList>();

                for (var i = 0; i < n; i++) {
                    if (!state.TryGetWordList(state.Stack.Pop(), out var list)) {
                        return Errors.Argument("Invalid word list.");
                    }

                    lists.Add(list);
                }

                state.SetOrder(lists);

                return Result.Ok;
            }),

        ["GET-CURRENT", """
            ( -- wid )

            Leaves the word list that new words are added to.

                GET-CURRENT FORTH-WORDLIST = .  \ -1

            See also: SET-CURRENT, DEFINITIONS, GET-ORDER
            """
        ] =
            new(state => {
                state.Stack.Push(state.Current.Id);
                return Result.Ok;
            }),

        ["SET-CURRENT", """
            ( wid -- )

            Sets the word list that new words are added to.

                WORDLIST CONSTANT SHAPES
                SHAPES SET-CURRENT
                : SQUARE ( -- )  ." A square" ;
                FORTH-WORDLIST SET-CURRENT

            It doesn't change where Ian's Forth looks for words, which is what SET-ORDER does.

            See also: GET-CURRENT, DEFINITIONS, SET-ORDER
            """
        ] =
            Take((state, id) => {
                if (!state.TryGetWordList(id, out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                state.Current = list;

                return Result.Ok;
            }),

        ["DEFINITIONS", """
            ( -- )

            Makes new words get added to the first word list in the search order.

                WORDLIST CONSTANT SHAPES
                GET-ORDER SHAPES SWAP 1+ SET-ORDER
                DEFINITIONS
                ORDER
                \ Search order: 2 FORTH
                \ Compilation: 2

            See also: SET-CURRENT, SET-ORDER, ALSO
            """
        ] =
            new(state => {
                if (state.Order is [var first, ..]) {
                    state.Current = first;
                }

                return Result.Ok;
            }),

        ["SEARCH-WORDLIST", """
            ( addr u wid -- xt n | 0 )

            Looks for the word whose name is in the string, in one word list.
            If it's there, it leaves the word's execution token, and n is 1 if the word is immediate or -1 if it isn't.
            If it isn't there, it only leaves 0.

                5 S" DUP" FORTH-WORDLIST SEARCH-WORDLIST DROP EXECUTE .S  \ <2> 5 5

            See also: FIND, WORDLIST, FORTH-WORDLIST
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var id = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetWordList(id, out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                if (state.TryFind(list, ReadText(state, address, length), out var word)) {
                    stateStack.Push(state.ExecutionToken(word), word.Immediate ? 1 : -1);
                }
                else {
                    stateStack.Push(0);
                }

                return Result.Ok;
            }),

        ["ALSO", """
            ( -- )

            Adds another copy of the first word list in the search order.

            Use it before a word that replaces the first word list, such as FORTH, so that the old one is kept too.

                ALSO ORDER
                \ Search order: FORTH FORTH
                \ Compilation: FORTH

            It throws exception -50 if the search order is empty.

            See also: PREVIOUS, ONLY, FORTH, SET-ORDER
            """
        ] =
            new(state => {
                if (state.Order is not [var first, ..]) {
                    return new Error(Errors.OrderUnderflow, "The search order is empty.");
                }

                state.SetOrder([first, .. state.Order]);

                return Result.Ok;
            }),

        ["PREVIOUS", """
            ( -- )

            Removes the first word list from the search order.

                ALSO PREVIOUS ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            It throws exception -50 if the search order is empty.

            See also: ALSO, ONLY, SET-ORDER
            """
        ] =
            new(state => {
                if (state.Order.Count == 0) {
                    return new Error(Errors.OrderUnderflow, "The search order is empty.");
                }

                state.SetOrder(state.Order.Skip(1).ToList());

                return Result.Ok;
            }),

        ["ONLY", """
            ( -- )

            Sets the search order to only FORTH-WORDLIST, which is what it is when Ian's Forth starts.

                ALSO ALSO ONLY ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            See also: FORTH, ALSO, SET-ORDER
            """
        ] =
            new(state => {
                state.SetOrder([state.Forth]);
                return Result.Ok;
            }),

        ["FORTH", """
            ( -- )

            Replaces the first word list in the search order with FORTH-WORDLIST.

                WORDLIST CONSTANT SHAPES
                GET-ORDER SHAPES SWAP 1+ SET-ORDER
                FORTH ORDER
                \ Search order: FORTH FORTH
                \ Compilation: FORTH

            See also: ONLY, ALSO, FORTH-WORDLIST
            """
        ] =
            new(state => {
                state.SetOrder([state.Forth, .. state.Order.Skip(1)]);
                return Result.Ok;
            }),

        ["ORDER", """
            ( -- )

            Prints the search order, which is the word lists that Ian's Forth looks in to find a word, and the word list that new words are added to.

                ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            Word lists that were made by WORDLIST don't have names, so it prints their numbers.

            See also: GET-ORDER, SET-ORDER, DEFINITIONS, WORDS
            """
        ] =
            new(state => {
                state.Output.WriteLine($"Search order: {string.Join(" ", state.Order.Select(list => list.Name))}");
                state.Output.WriteLine($"Compilation: {state.Current.Name}");

                return Result.Ok;
            }),

        // Memory allocation
        ["ALLOCATE", """
            ( u -- addr ior )

            Reserves u cells of memory, which you can give back with FREE when you've finished with it.
            The ior is 0 if it worked or -59 if it didn't, so you can use THROW after it.

                100 ALLOCATE THROW VALUE SCORES
                95 SCORES 3 CELLS + !
                SCORES 3 CELLS + @ .  \ 95
                SCORES FREE THROW

            The cells contain 0 to start with, but they might not in other Forths.
            Unlike the memory from ALLOT, you can give it back in any order.

            See also: FREE, RESIZE, ALLOT, THROW
            """
        ] =
            Take((state, size) => {
                var allocated = state.Memory.TryAllocate(size, out var address);

                state.Stack.Push(address, allocated ? 0 : -59);

                return Result.Ok;
            }),

        ["FREE", """
            ( addr -- ior )

            Gives back memory that was reserved by ALLOCATE.
            The ior is 0 if it worked or -60 if it didn't.

                100 ALLOCATE THROW VALUE SCORES
                SCORES FREE THROW

            Don't use the memory after that.

            See also: ALLOCATE, RESIZE
            """
        ] =
            Take((state, address) => state.Stack.Push(state.Memory.TryFree(address) ? 0 : -60)),

        ["RESIZE", """
            ( addr1 u -- addr2 ior )

            Changes the size of some memory that was reserved by ALLOCATE to u cells.
            The ior is 0 if it worked or -61 if it didn't.

                100 ALLOCATE THROW VALUE SCORES
                SCORES 200 RESIZE THROW TO SCORES
                SCORES FREE THROW

            What's stored in the memory stays the same, except that the end is lost if the new size is smaller.
            The address never changes in Ian's Forth, but it might in other Forths, so always use the new one.

            See also: ALLOCATE, FREE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var size = stateStack.Pop();
                var address = stateStack.Pop();

                stateStack.Push(address, state.Memory.TryResize(address, size) ? 0 : -61);

                return Result.Ok;
            }),
    };
}
