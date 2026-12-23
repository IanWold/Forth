namespace Forth;

internal static partial class Words {
    private static WordSet WordListWords() => new("Word lists") {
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
                state.Stack.Push(state.Compiler.Current.Id);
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

                state.Compiler.Current = list;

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
                    state.Compiler.Current = first;
                }

                return Result.Ok;
            }),

        ["SEARCH-WORDLIST", """
            ( addr u wid -- 0 | xt 1 | xt -1 )

            Looks for the word whose name is in the string, in one word list.
            If it's there, it leaves the word's execution token, and 1 if the word is immediate or -1 if it isn't.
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

        ["FIND-NAME-IN", """
            ( addr u wid -- nt | 0 )

            Looks for the word whose name is in the string, in one word list.
            If it's there, it leaves the word's name token, which is a number that stands for the word.
            If it isn't there, it leaves 0.

                S" DUP" FORTH-WORDLIST FIND-NAME-IN NAME>STRING TYPE  \ DUP
                S" DUP" WORDLIST FIND-NAME-IN .  \ 0

            FIND-NAME-IN is new in the next version of the Forth standard, so older Forths may not have it.

            See also: FIND-NAME, SEARCH-WORDLIST, NAME>STRING, NAME>INTERPRET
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

                stateStack.Push(state.TryFind(list, ReadText(state, address, length), out var word) ? state.ExecutionToken(word) : 0);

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

        ["VOCABULARY", """
            ( "name" -- )

            Makes a new word list with a name.
            Using the name replaces the first word list in the search order with the new one, the way FORTH does with FORTH-WORDLIST.

                VOCABULARY SHAPES
                ALSO SHAPES DEFINITIONS
                : SQUARE ( -- )  ." A square" ;
                PREVIOUS DEFINITIONS
                [DEFINED] SQUARE .  \ 0
                ALSO SHAPES SQUARE  \ A square

            ORDER shows the word list by its name:

                ORDER
                \ Search order: SHAPES FORTH
                \ Compilation: FORTH

            Using the name throws exception -50 if the search order is empty.

            VOCABULARY is new in the next version of the Forth standard, so older Forths may not have it.

            See also: ALSO, PREVIOUS, DEFINITIONS, WORDLIST, FORTH
            """
        ] =
            Defining((state, name) => {
                var list = state.CreateWordList(name);

                state.Define(
                    name,
                    new Word(s => Replace(s, list))
                    {
                        Source = $"VOCABULARY {name}",
                        Effect = Effect.None
                    }
                );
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
                state.Output.EndLine();
                state.Output.WriteLine($"Search order: {string.Join(" ", state.Order.Select(list => list.Name))}");
                state.Output.WriteLine($"Compilation: {state.Compiler.Current.Name}");

                return Result.Ok;
            }),

        ["PACKAGE", """
            ( "name" -- wid )

            Starts a package, which is a word list for the words that only the words defined alongside them need, so their names can't clash with anyone else's.
            New words go in the package's word list until PUBLIC, which sends them to the word list they went in before PACKAGE.
            END-PACKAGE takes the package's word list out of the search order again, so afterwards only the public words can be found:

                PACKAGE SHAPES
                : SIDES ( -- n )  4 ;
                PUBLIC
                : .SQUARE ( -- )  ." A square has " SIDES . ." sides" ;
                END-PACKAGE
                .SQUARE  \ A square has 4 sides
                [DEFINED] SIDES .  \ 0

            PACKAGE leaves the package's word list, wid, which PRIVATE, PUBLIC and END-PACKAGE use, so leave it on the stack until END-PACKAGE.
            Using PACKAGE with a package's name again opens the package again, so more words can use its private words.
            The name on its own replaces the first word list in the search order with the package's, as a name made by VOCABULARY does, so ALSO SHAPES finds SIDES again.

            PACKAGE isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PRIVATE, PUBLIC, END-PACKAGE, VOCABULARY
            """
        ] =
            Defining((state, name) => {
                if (!state.TryFind(name, out var word) || word is not PackageWord { List: var list }) {
                    var made = state.CreateWordList(name);

                    state.Define(name, new PackageWord(made, s => Replace(s, made)) { Source = $"PACKAGE {name}", Effect = Effect.None });
                    list = made;
                }

                list.Parent = state.Compiler.Current;
                state.SetOrder([list, .. state.Order]);
                state.Compiler.Current = list;
                state.Stack.Push(list.Id);
            }),

        ["PRIVATE", """
            ( wid -- wid )

            Makes new words go in a package's own word list again after PUBLIC, so that only the words in the package can find them.

                PACKAGE COUNTERS
                PUBLIC
                VARIABLE CLICKS
                PRIVATE
                : BUMP ( -- )  1 CLICKS +! ;
                PUBLIC
                : CLICK ( -- )  BUMP ;
                END-PACKAGE
                CLICK CLICK CLICKS @ .  \ 2

            New words go there after PACKAGE anyway, so PRIVATE is only needed after PUBLIC.
            It throws exception -24 if wid isn't one that PACKAGE left.

            PRIVATE isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PUBLIC, PACKAGE, END-PACKAGE
            """
        ] =
            Packaging(keep: true, (state, list) => state.Compiler.Current = list),

        ["PUBLIC", """
            ( wid -- wid )

            Makes new words in a package go in the word list they went in before PACKAGE, so they can still be found after END-PACKAGE.

                PACKAGE GREETINGS
                : NAME ( -- addr u )  S" Ada" ;
                PUBLIC
                : GREET ( -- )  ." Hello, " NAME TYPE ;
                END-PACKAGE
                GREET  \ Hello, Ada

            It throws exception -24 if wid isn't one that PACKAGE left.

            PUBLIC isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PRIVATE, PACKAGE, END-PACKAGE
            """
        ] =
            Packaging(keep: true, (state, list) => state.Compiler.Current = Parent(state, list)),

        ["END-PACKAGE", """
            ( wid -- )

            Ends a package: it takes the package's word list out of the search order, and makes new words go in the word list they went in before PACKAGE.

                PACKAGE TOOLS
                : HELPER ( -- n )  42 ;
                END-PACKAGE
                [DEFINED] HELPER .  \ 0
                ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            It throws exception -24 if wid isn't one that PACKAGE left.

            END-PACKAGE isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PACKAGE, PRIVATE, PUBLIC
            """
        ] =
            Packaging(keep: false, (state, list) => {
                var order = state.Order.ToList();

                if (order.IndexOf(list) is >= 0 and var at) {
                    order.RemoveAt(at);
                }

                state.SetOrder(order);
                state.Compiler.Current = Parent(state, list);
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
                state.Define(name, word with { Source = $"SYNONYM {name} {word.Name}", Effect = Checker.EffectOf(word) });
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

                : INVOKE ( nt -- flag )  NAME>INTERPRET EXECUTE FALSE ;
                : HI ( -- )  ." Hello" ;
                ' INVOKE FORTH-WORDLIST TRAVERSE-WORDLIST  \ Hello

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
    };
}
