namespace Forth;

internal static partial class Words {
    private static WordSet CompilerWords() => new("Compiler") {
        // Definitions
        [":", """
            ( "name" -- )

            Starts the definition of a new word.
            The words that follow, up to the next ; are what the new word does.

                : SQUARE ( n -- n*n )  DUP * ;
                7 SQUARE .  \ 49

            The definition can go on for as many lines as you like.
            The comment in parentheses isn't required, but it's usual to say what a word does to the stack.

            If the name is already in use, the new word replaces the old one from then on, although any words that already used the old one keep using it.
            A few built-in words that control how definitions work, such as IF, can't be replaced.

            Each task defines words with a text interpreter of its own, so a task can define a word while another task, or you at the prompt, is partway through a definition.
            The new word goes in when its ; runs, and every task can use it from then on.

            It throws exception -29 inside another definition.

            See also: ;, :NONAME, RECURSE, VARIABLE, HELP
            """
        ] =
            new(state => {
                if (state.Compiler.IsDefining) {
                    return new Error(Errors.CompilerNesting, "Cannot be used inside a definition.");
                }

                return ReadName(state, out var name) is Error error ? error : Begin(state, name);
            }),

        [":NONAME", """
            ( -- xt )

            Starts the definition of a word that doesn't have a name.
            When the definition ends, it leaves the word's execution token, which EXECUTE can run.

                :NONAME ( n -- n*n )  DUP * ;
                7 SWAP EXECUTE .  \ 49

            It's useful for setting what a deferred word does, without having to think of a name:

                DEFER GREET
                :NONAME ( -- )  ." Hello!" ; IS GREET
                GREET  \ Hello!

            See also: :, EXECUTE, DEFER, IS
            """
        ] =
            new(state =>
                state.Compiler.IsDefining ? new Error(Errors.CompilerNesting, "Cannot be used inside a definition.") : Begin(state, "")),

        [";", """
            ( -- )

            Ends the definition of a word that was started with : or :NONAME.

                : SQUARE ( n -- n*n )  DUP * ;
                7 SQUARE .  \ 49

            It throws exception -22 if something in the definition is unfinished, such as an IF without a THEN.

            See also: :, :NONAME, EXIT
            """
        ] =
            Compiling(state => {
                var definition = state.Compiler.Definition!;
                if (state.Compiler.Control is not [.., ColonSys colon] || colon.Definition != definition) {
                    return Unclosed(state);
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);

                var body = definition.Seal(definition.Locate(state.Source, state.TokenStart), state.Job.Scope?.Name);
                var word = definition.Word;

                word.Action = Entry(state, definition, body);
                word.Source = definition.Finish(state.Source, state.Tokens.End);
                word.Body = body;
                state.Testing.Coverage?.Define(state, word);
                state.Profile?.Define(word);
                state.Compiler.Definition = null;
                state.IsCompiling = false;

                Checker.Check(state, definition, body);

                if (definition.Named) {
                    state.Define(word.Name, word, definition.Column);
                }
                else {
                    word.Private = state.Job.Scope is not null;
                    state.Compiler.Nameless = true;
                    state.Stack.Push(state.ExecutionToken(word));
                }

                return Result.Ok;
            }),

        ["[:", """
            ( -- xt )

            Starts a quotation, which is a word without a name that's written inside another definition.
            The quotation goes up to ;] and leaves its execution token when the definition runs, so that EXECUTE or CATCH can run it.

                : TWICE ( xt -- )  DUP EXECUTE EXECUTE ;
                : CHEER ( -- )  [: ." Hooray! " ;] TWICE ;
                CHEER  \ Hooray! Hooray!

            It saves you from defining a separate word that you'll only use in one place, such as the word that CATCH runs:

                : SAFE/ ( n1 n2 -- n3 )  [: / ;] CATCH IF 2DROP 0 THEN ;
                10 2 SAFE/ .  \ 5
                10 0 SAFE/ .  \ 0

            A quotation can have its own local variables, but it can't use the ones that belong to the definition around it.
            It can only be used inside a definition.

            [: is new in the next version of the Forth standard, so older Forths may not have it.

            See also: ;], :NONAME, EXECUTE, CATCH
            """
        ] =
            Compiling(state => {
                var enclosing = state.Compiler.Definition!;
                var word = new Word(_ => new Error(Errors.Unsupported, "Definition is not finished."));
                var quotation = new Definition(word, named: false, [], [], enclosing.Text, enclosing);

                state.Compiler.Control.Add(new QuotationSys(quotation, enclosing.Locate(state.Source, state.TokenStart)));
                state.Compiler.Definition = quotation;
            }),

        [";]", """
            ( -- )

            Ends a quotation that was started with [:.

                : TWICE ( xt -- )  DUP EXECUTE EXECUTE ;
                : CHEER ( -- )  [: ." Hooray! " ;] TWICE ;
                CHEER  \ Hooray! Hooray!

            It throws exception -22 if something in the quotation is unfinished, such as an IF without a THEN.

            ;] is new in the next version of the Forth standard, so older Forths may not have it.

            See also: [:, ;
            """
        ] =
            Compiling(state => {
                var quotation = state.Compiler.Definition!;
                if (state.Compiler.Control is not [.., QuotationSys opened] || opened.Definition != quotation) {
                    return quotation.Enclosing is null ? Errors.Mismatch(";] without [:.") : Unclosed(state);
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);

                var body = quotation.Seal(quotation.Locate(state.Source, state.TokenStart), state.Job.Scope?.Name);
                var word = quotation.Word;

                word.Action = Entry(state, quotation, body);
                word.Body = body;
                state.Testing.Coverage?.Define(state, word);
                state.Profile?.Define(word);

                Checker.Check(state, quotation, body);

                state.Compiler.Definition = quotation.Enclosing;
                state.Compile(Literal(state.ExecutionToken(word)), Effect.Push);
                state.Compiler.Definition!.Positions[^1] = opened.Position;

                return Result.Ok;
            }),

        ["VARIABLE", """
            ( "name" -- )

            Makes a variable, which holds a number that you can change.
            The variable's name leaves its address, so use ! to store a number in it and @ to read it.

                VARIABLE AGE
                30 AGE !
                AGE @ .  \ 30

            It holds 0 to start with.

            See also: @, !, +!, VALUE, CONSTANT, 2VARIABLE, FVARIABLE
            """
        ] =
            Defining((state, name) => {
                state.Define(name, new Created(state.Memory.Here) { Source = $"VARIABLE {name}{StackComment(state)}" });
                state.Memory.Add(0);
            }),

        ["CONSTANT", """
            ( x "name" -- )

            Makes a word that always leaves the same number.

                12 CONSTANT DOZEN
                DOZEN 2 * .  \ 24

            If you need to change the number later, use VALUE or VARIABLE.

            See also: VALUE, VARIABLE, 2CONSTANT, FCONSTANT
            """
        ] =
            Defining((state, name) => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var value = state.Stack.Pop();
                state.Define(name, Constant(value) with { Source = $"{value} CONSTANT {name}{StackComment(state)}" });
                return Result.Ok;
            }),

        ["VALUE", """
            ( x "name" -- )

            Makes a word that leaves a number, which you can change with TO.

                100 VALUE PRICE
                PRICE .  \ 100
                120 TO PRICE
                PRICE .  \ 120

            Unlike a variable, you don't need @ to read the number.

            See also: TO, VARIABLE, CONSTANT, 2VALUE, FVALUE
            """
        ] =
            Defining((state, name) => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                state.Define(name, new Value(state.Memory.Here) { Source = $"VALUE {name}{StackComment(state)}" });
                state.Memory.Add(state.Stack.Pop());

                return Result.Ok;
            }),

        ["TO", """
            ( x "name" -- )

            Changes the number that's held by a word made with VALUE, or by a local variable.

                100 VALUE PRICE
                120 TO PRICE
                PRICE .  \ 120

            It also works on words made with 2VALUE, which need two items, and with FVALUE, which need a floating-point number.
            It throws exception -32 for any other word.

            See also: VALUE, 2VALUE, FVALUE, {:
            """
        ] =
            Immediate(state => {
                var name = state.Tokens.Next();
                if (name.IsEmpty) {
                    return Errors.Name();
                }

                if (state.IsCompiling && state.Compiler.Definition!.TryGetLocal(name, out var index)) {
                    state.Compile(
                        state => {
                            if (state.Stack.Count < 1) {
                                return Errors.Underflow(1);
                            }

                            state.Locals[state.LocalBase + index] = state.Stack.Pop();
                            return Result.Ok;
                        },
                        Effect.Pop
                    );

                    return Result.Ok;
                }

                if (!state.TryFind(name, out var word)) {
                    return Errors.Unknown(name);
                }

                (Instruction, Effect)? store = word switch {
                    Value value => (Store(value.Address), Effect.Pop),
                    FloatValue value => (state => {
                        if (state.Floats.Count < 1) {
                            return Errors.FloatsUnderflow(1);
                        }

                        state.Memory[value.Address] = BitConverter.DoubleToInt64Bits(state.Floats.Pop());

                        return Result.Ok;
                    }, new Effect(0, 0, 1, 0)),
                    DoubleValue value => (state => {
                        if (state.Stack.Count < 2) {
                            return Errors.Underflow(2);
                        }

                        state.Memory[value.Address] = state.Stack.Pop();
                        state.Memory[value.Address + 1] = state.Stack.Pop();

                        return Result.Ok;
                    }, Effect.PopPair),
                    _ => null,
                };

                return store is ({ } instruction, { } effect) ? Perform(state, word, instruction, effect) : new Error(Errors.InvalidName, $"{word.Name} is not a VALUE.");
            }),

        ["DEFER", """
            ( "name" -- )

            Makes a word whose behavior you choose later with IS, and can change at any time.

                DEFER GREET
                : ENGLISH ( -- )  ." Hello" ;
                : FRENCH ( -- )  ." Bonjour" ;
                ' ENGLISH IS GREET
                GREET  \ Hello
                ' FRENCH IS GREET
                GREET  \ Bonjour

            It lets a definition use a word that you haven't written yet, which two words that use each other need.
            It throws exception -258 if you run the word before choosing what it does.

            See also: IS, ACTION-OF, DEFER!, DEFER@, :NONAME
            """
        ] =
            Defining((state, name) => {
                state.Define(name, new Deferred(state.Memory.Here) { Source = $"DEFER {name}{StackComment(state)}" });
                state.Memory.Add(0);
            }),

        ["IS", """
            ( xt "name" -- )

            Sets what a word made with DEFER does.
            The execution token is for the word that it should run, and usually comes from '.

                DEFER GREET
                : ENGLISH ( -- )  ." Hello" ;
                ' ENGLISH IS GREET
                GREET  \ Hello

            It throws exception -32 if the word wasn't made with DEFER.

            See also: DEFER, ACTION-OF, DEFER!, '
            """
        ] =
            Accessing<Deferred>("DEFER", Store, Effect.Pop),

        ["ACTION-OF", """
            ( "name" -- xt )

            Leaves the execution token of what a word made with DEFER currently does.

                DEFER GREET
                : ENGLISH ( -- )  ." Hello" ;
                ' ENGLISH IS GREET
                ACTION-OF GREET EXECUTE  \ Hello

            Use it to save what the word does, so that you can change it for a while and then change it back.
            It throws exception -32 if the word wasn't made with DEFER.

            See also: DEFER, IS, DEFER@
            """
        ] =
            Accessing<Deferred>("DEFER", Fetch, Effect.Push),

        ["DEFER!", """
            ( xt1 xt2 -- )

            Sets what a word made with DEFER does.
            The word is the one with the execution token xt2, and xt1 is what it should run.

                DEFER GREET
                : ENGLISH ( -- )  ." Hello" ;
                ' ENGLISH ' GREET DEFER!
                GREET  \ Hello

            IS is easier to use if you know the word's name when you write the program.
            It throws exception -32 if the word wasn't made with DEFER.

            See also: IS, DEFER, DEFER@
            """
        ] =
            Resolving((state, word) => {
                if (word is not Deferred deferred) {
                    return new Error(Errors.InvalidName, $"{word.Name} is not a DEFER.");
                }

                return Store(deferred.Address)(state);
            }),

        ["DEFER@", """
            ( xt1 -- xt2 )

            Leaves the execution token of what a word made with DEFER currently does.
            The word is the one with the execution token xt1.

                DEFER GREET
                : ENGLISH ( -- )  ." Hello" ;
                ' ENGLISH IS GREET
                ' GREET DEFER@ EXECUTE  \ Hello

            ACTION-OF is easier to use if you know the word's name when you write the program.
            It throws exception -32 if the word wasn't made with DEFER.

            See also: ACTION-OF, DEFER, DEFER!
            """
        ] =
            Resolving((state, word) =>
                word is Deferred deferred ? Fetch(deferred.Address)(state) : new Error(Errors.InvalidName, $"{word.Name} is not a DEFER.")),

        ["CREATE", """
            ( "name" -- )

            Makes a word that leaves the address of the next free cell in memory.

            It doesn't reserve any memory, so use , or ALLOT after it to do that:

                CREATE PRIMES 2 , 3 , 5 , 7 ,
                PRIMES 2 CELLS + @ .  \ 5

            Use it with DOES> to make words that make other words.

            See also: ALLOT, ,, DOES>, BUFFER:, VARIABLE
            """
        ] =
            Defining((state, name) => state.Define(name, new Created(state.Memory.Here) { Source = $"CREATE {name}" })),

        ["BUFFER:", """
            ( u "name" -- )

            Reserves u cells of memory, and makes a word that leaves the address of the first one.

                40 BUFFER: NAME
                S" Ada" NAME SWAP MOVE
                NAME 3 TYPE  \ Ada

            The cells contain 0 to start with, but they might not in other Forths.
            It throws exception -8 if there isn't enough memory.

            See also: CREATE, ALLOT, ALLOCATE, PAD
            """
        ] =
            Defining((state, name) => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var address = state.Memory.Here;

                if (!state.Memory.TryAllot(state.Stack.Pop())) {
                    return new Error(Errors.DictionaryOverflow, "Not enough memory.");
                }

                state.Define(name, new Created(address) { Source = $"BUFFER: {name}" });

                return Result.Ok;
            }),

        ["DOES>", """
            ( -- )

            Sets what the words made by a definition do.

            Use it in a definition that also uses CREATE.
            The code before DOES> runs when the definition makes a new word, and the code after it runs each time that the new word is used.
            The code after it starts with the new word's address on the stack.

            This makes a word for making arrays.
            Each array takes an index and leaves the address of that item:

                : ARRAY ( n "name" -- )  CREATE CELLS ALLOT DOES> ( n addr -- addr )  SWAP CELLS + ;
                10 ARRAY SCORES
                95 3 SCORES !
                3 SCORES @ .  \ 95

            It throws exception -31 if the last word that was made didn't come from CREATE or a word like it, such as VARIABLE.

            See also: CREATE, IMMEDIATE, >BODY
            """
        ] =
            Compiling(state => {
                var definition = state.Compiler.Definition!;
                if (state.Compiler.Control is not [.., ColonSys]) {
                    return Unclosed(state);
                }

                var entry = definition.Here + 2;

                definition.Does = definition.Does is null ? entry : -1;

                state.Compile(
                    state => {
                        if (state.Compiler.Latest is not Created created) {
                            return new Error(Errors.NotCreated, "Requires a word made with CREATE.");
                        }

                        var body = definition.Word.Body!;
                        var address = created.Address;
                        var breaking = definition.Breaks && state.Debugger is { CanBreak: true };

                        if (breaking || definition.UsesLocals || definition.UsesLoops) {
                            var run = breaking ? Stepper.Runner(body, entry) : Entry(body.Code, entry);

                            created.Action = state => {
                                state.Stack.Push(address);
                                return body.Placed(run(state));
                            };
                        }
                        else {
                            created.Action = state => {
                                state.Stack.Push(address);
                                return body.Placed(Run(body.Code, entry, state));
                            };
                        }

                        created.Effect = definition.Made;

                        return Result.Ok;
                    },
                    Effect.None
                );

                state.Compile(definition.Exit);

                definition.ResetLocals();
                return Result.Ok;
            }),

        ["MARKER", """
            ( "name" -- )

            Makes a word that undoes everything that's been defined since.
            Using the word forgets itself and every word after it, and frees the memory that they reserved.

                MARKER START-OVER
                : SQUARE ( n -- n*n )  DUP * ;
                START-OVER
                [DEFINED] SQUARE .  \ 0

            It forgets the files that INCLUDE and REQUIRE have loaded since as well, so REQUIRE loads them again:

                S" : CUBE ( n -- n*n*n )  DUP DUP * * ;" S" cube.fth" SPIT-FILE
                MARKER START-OVER
                REQUIRE cube.fth
                START-OVER
                REQUIRE cube.fth  3 CUBE .  \ 27

            Use it to clear everything out before loading a new version of your program.

            A forgotten word stays forgotten, so an execution token of it that's still kept, in a VALUE, a deferred word or anywhere else, throws exception -305 when it's used, even once a new word has its name:

                0 VALUE KEPT
                MARKER START-OVER
                : SQUARE ( n -- n*n )  DUP * ;
                ' SQUARE TO KEPT
                START-OVER
                : SQUARE ( n -- n*n )  DUP * ;
                7 KEPT CATCH . DROP  \ -305
                -305 ERROR$ TYPE  \ SQUARE was forgotten by START-OVER.

            Tasks made since are forgotten too, and any that are still running are cancelled first, as KILL cancels them, along with any task that's still running a word that it forgets.
            The word waits for them to finish, while other tasks take turns, and if it's stopped while it waits, it forgets nothing.

            See also: [DEFINED], HERE, REQUIRE, KILL
            """
        ] =
            Defining((state, name) => {
                var snapshot = state.Snapshot();

                state.Define(
                    name,
                    new Word(s => {
                        var made = s.MadeSince(snapshot);

                        if (s.Scheduler.Doomed(snapshot.Here, made) is { Count: > 0 } doomed) {
                            if (s.Scheduler.Retire(doomed) is not Ok and var stopped) {
                                return stopped;
                            }

                            made = s.MadeSince(snapshot);
                        }

                        s.Forget(snapshot, made, name);
                        s.Restore(snapshot);
                        return Result.Ok;
                    }) {
                        Source = $"MARKER {name}",
                        Effect = Effect.None
                    }
                );
            }),

        // Execution tokens
        ["'", """
            ( "name" -- xt )

            Leaves the execution token of the word whose name follows it.
            It's usually pronounced "tick".

            An execution token is a number that stands for a word, so that you can pass the word to other words:

                5 ' DUP EXECUTE .S  \ <2> 5 5

            Inside a definition, it reads the name when the definition runs, so use ['] there to choose the word when you write the definition.
            It throws exception -13 if there's no word with that name.

            See also: ['], EXECUTE, CATCH, IS
            """
        ] =
            new(state => Find(state, word => Literal(state.ExecutionToken(word))(state))),

        ["[']", """
            ( -- xt )

            Leaves the execution token of the word whose name follows it in a definition.

                : TWICE ( xt -- )  DUP >R EXECUTE R> EXECUTE ;
                : HI ( -- )  ." Hi! " ;
                : GREET ( -- )  ['] HI TWICE ;
                GREET  \ Hi! Hi!

            It can only be used inside a definition, and ' does the same thing outside of one.
            It throws exception -13 if there's no word with that name.

            See also: ', EXECUTE, CATCH
            """
        ] =
            Compiling(state => Find(state, word => {
                state.Compile(new Reference(word, Literal(state.ExecutionToken(word)), Effect.Push));
                return Result.Ok;
            })),

        ["EXECUTE", """
            ( i*x xt -- j*x )

            Runs the word with the given execution token.
            The word can take items from the stack and leave others, as it usually would.

                5 ' DUP EXECUTE .S  \ <2> 5 5

            It throws exception -256 if it isn't a valid execution token, and -305 if MARKER has forgotten the word.

            See also: ', ['], CATCH, DEFER, MARKER
            """
        ] =
            Running((state, word) => word.Call(state)),

        ["COMPILE,", """
            ( xt -- )

            Adds a word to the definition that's being written, so that it runs when the definition does.

            Use it in immediate words, which run while a definition is being written:

                : ADD-DUP ( -- )  ['] DUP COMPILE, ; IMMEDIATE
                : SQUARE ( n -- n*n )  ADD-DUP * ;
                7 SQUARE .  \ 49

            POSTPONE is easier to use if you know the word's name when you write the program.
            It throws exception -14 outside of a definition, and -305 as it compiles if MARKER has forgotten the word, rather than leaving a definition that throws when it runs.

            See also: POSTPONE, IMMEDIATE, LITERAL
            """
        ] =
            Resolving(CompileCall),

        [">BODY", """
            ( xt -- addr )

            Leaves the address of the memory that belongs to a word made with CREATE, VARIABLE or VALUE.

                100 VALUE PRICE
                ' PRICE >BODY @ .  \ 100

            It throws exception -31 if the word doesn't have any memory of its own.

            See also: CREATE, ', DOES>
            """
        ] =
            Resolving((state, word) =>
                word is Data data ? Literal(data.Address)(state) : new Error(Errors.NotCreated, "Requires a word made with CREATE.")),

        ["FIND", """
            ( addr -- xt n | addr 0 )

            Looks for the word whose name is in a counted string.
            If there is one, it leaves the word's execution token, and n is 1 if the word is immediate or -1 if it isn't.
            If there isn't, it leaves the string's address and 0.

                5 C" DUP" FIND DROP EXECUTE .S  \ <2> 5 5

            If you know the name when you write the program, use ' instead.

            See also: ', C", WORD, SEARCH-WORDLIST, [DEFINED]
            """
        ] =
            Address((state, address) => {
                var length = state.Memory[address];

                if (!state.Memory.Contains(address + 1, length)) {
                    return Errors.Range();
                }

                var name = ReadText(state, address + 1, (int)length);

                if (name.Length > 0 && state.TryFind(name, out var word)) {
                    state.Stack.Push(state.ExecutionToken(word), word.Immediate ? 1 : -1);
                }
                else {
                    state.Stack.Push(address, 0);
                }

                return Result.Ok;
            }),

        ["FIND-NAME", """
            ( addr u -- nt | 0 )

            Looks for the word whose name is in the string.
            If there is one, it leaves the word's name token, which is a number that stands for the word.
            If there isn't, it leaves 0.

                5 S" DUP" FIND-NAME NAME>INTERPRET EXECUTE .S  \ <2> 5 5
                S" NONSENSE" FIND-NAME .  \ 0

            Use NAME>STRING, NAME>INTERPRET and NAME>COMPILE to find out about the word.
            It's easier to use than FIND, because it takes an ordinary string and leaves only one item.

            FIND-NAME is new in the next version of the Forth standard, so older Forths may not have it.

            See also: FIND, FIND-NAME-IN, NAME>STRING, NAME>INTERPRET, NAME>COMPILE
            """
        ] =
            Region((state, address, length) =>
                state.Stack.Push(state.TryFind(ReadText(state, address, length), out var word) ? state.ExecutionToken(word) : 0)),

        // Compilation
        ["IMMEDIATE", """
            ( -- )

            Makes the word that was defined most recently immediate.
            An immediate word runs as soon as it's used in a definition, rather than when the definition runs.

                : PROGRESS ( -- )  ." Defining..." ; IMMEDIATE
                : SQUARE ( n -- n*n )  PROGRESS DUP * ;  \ Defining...
                7 SQUARE .  \ 49

            Use it to add new kinds of control structure, or anything else that changes how definitions are written.
            It throws exception -260 if nothing has been defined yet, or straight after a word made with :NONAME, which has no name and so is never found while compiling.

            See also: POSTPONE, STATE, COMPILE,, :NONAME
            """
        ] =
            new(state => {
                if (state.Compiler.Nameless) {
                    return new Error(Errors.NoDefinition, "Requires a definition with a name.");
                }

                if (state.Compiler.Latest is not { } latest) {
                    return new Error(Errors.NoDefinition, "Requires a definition.");
                }

                latest.Immediate = true;
                return Result.Ok;
            }),

        ["STATE", """
            ( -- addr )

            Leaves the address of a cell that says whether a definition is being written.
            It contains 0 if words are being run, or another number if they're being added to a definition.

                STATE @ .  \ 0

            Don't change it yourself, because [ and ] do that.
            Each task has its own STATE at the same address, so it says whether the running task is partway through a definition.

            See also: [, ], IMMEDIATE
            """
        ] =
            Constant(State.Compiling),

        ["[", """
            ( -- )

            Pauses the definition that's being written, so that the words after it run right away.
            Use ] to carry on with the definition.

            It's often used with LITERAL to work out a number just once:

                : DAY ( -- n )  [ 24 60 * 60 * ] LITERAL ;
                DAY .  \ 86400

            It can only be used inside a definition.

            See also: ], LITERAL, STATE
            """
        ] =
            Compiling(state => state.IsCompiling = false),

        ["]", """
            ( -- )

            Carries on with a definition that was paused by [.

                : DAY ( -- n )  [ 24 60 * 60 * ] LITERAL ;
                DAY .  \ 86400

            It throws exception -22 if there isn't a definition to carry on with.

            See also: [, STATE
            """
        ] =
            Immediate(state => {
                if (!state.Compiler.IsDefining) {
                    return Errors.Mismatch("] without [.");
                }

                state.IsCompiling = true;

                return Result.Ok;
            }),

        ["LITERAL", """
            ( x -- )

            Takes a number off the stack while a definition is being written, and adds it to the definition.
            The number goes on the stack each time that the definition runs.

                : DAY ( -- n )  [ 24 60 * 60 * ] LITERAL ;
                DAY .  \ 86400

            It can only be used inside a definition.

            See also: [, 2LITERAL, FLITERAL, SLITERAL, POSTPONE
            """
        ] =
            Compiling(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var value = state.Stack.Pop();

                state.Compile(Literal(value), value == 0 ? Effect.Push : Effect.Nonzero);

                return Result.Ok;
            }),

        ["POSTPONE", """
            ( "name" -- )

            Adds a word to another definition later, instead of running it now.

            Use it in immediate words, which run while a definition is being written.
            This makes a word that's like IF, but for when a flag is false:

                : UNLESS ( flag -- )  POSTPONE 0= POSTPONE IF ; IMMEDIATE
                : CHECK ( n -- )  10 > UNLESS ." Small" THEN ;
                5 CHECK  \ Small

            It can only be used inside a definition.
            It throws exception -13 if there's no word with that name.

            See also: IMMEDIATE, COMPILE,, LITERAL
            """
        ] =
            Compiling(state => Find(state, word => {
                state.Compile(word.Immediate ? word : new Reference(word, s => CompileCall(s, word), Effect.None));
                return Result.Ok;
            })),

        ["[COMPILE]", """
            ( "name" -- )

            Adds a word to the definition that's being written, even if the word is immediate and would usually run right away.

                : ENDIF ( -- )  [COMPILE] THEN ; IMMEDIATE
                : CHECK ( n -- )  10 > IF ." Big" ENDIF ;
                15 CHECK  \ Big

            It's only here for old programs.
            Use POSTPONE in new ones.

            See also: POSTPONE, IMMEDIATE
            """
        ] =
            Compiling(state => Find(state, word => {
                state.Compile(word);
                return Result.Ok;
            })),

        ["RECURSE", """
            ( -- )

            Runs the word that's being defined, so that it can use itself.

                : FACTORIAL ( n -- n! )  DUP 1 > IF DUP 1- RECURSE * THEN ;
                5 FACTORIAL .  \ 120

            The word's own name doesn't work until its definition ends, because until then it means the previous word with that name.

            It can only be used inside a definition.
            It throws exception -5 if a word uses itself too many times without finishing.

            See also: :, EXIT
            """
        ] =
            Compiling(state => state.Compile(state.Compiler.Definition!.Word)),

        // Control flow
        ["IF", """
            ( flag -- )

            Runs the code that follows only if the flag is true.
            The code goes up to THEN, or up to ELSE if there's other code to run when the flag is false.

                : CHECK ( n -- )  10 > IF ." Big" ELSE ." Small" THEN ;
                15 CHECK  \ Big
                5 CHECK  \ Small

            Any number except 0 counts as true.
            It can only be used inside a definition, so use [IF] outside of one.

            See also: ELSE, THEN, CASE, ?DUP, [IF]
            """
        ] =
            Compiling(state => Forward(state, "IF", new Branch(Jump.Unless, "IF"))),

        ["AHEAD", """
            ( -- )

            Skips the code that follows, up to THEN.

                : TEST ( -- )  ." One" AHEAD ." Two" THEN ." Three" ;
                TEST  \ OneThree

            It isn't useful by itself, but you can use it to make new kinds of control structure.
            It can only be used inside a definition.

            See also: THEN, IF, CS-ROLL
            """
        ] =
            Compiling(state => Forward(state, "AHEAD", new Branch(Jump.Always, "AHEAD"))),

        ["ELSE", """
            ( -- )

            Goes between IF and THEN, to separate the code that runs if the flag is true from the code that runs if it's false.

                : CHECK ( n -- )  10 > IF ." Big" ELSE ." Small" THEN ;
                15 CHECK  \ Big
                5 CHECK  \ Small

            It can only be used inside a definition.

            See also: IF, THEN
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., Orig orig]) {
                    return Errors.Mismatch("ELSE without IF.");
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);
                Forward(state, "ELSE", new Branch(Jump.Always, "ELSE"));

                orig.Branch.Target = state.Compiler.Definition!.Here;

                return Result.Ok;
            }),

        ["THEN", """
            ( -- )

            Marks the end of the code that's controlled by IF.
            The code after THEN runs whether the flag was true or false.

                : CHECK ( n -- )  10 > IF ." Big " THEN ." Done" ;
                15 CHECK  \ Big Done
                5 CHECK  \ Done

            It can only be used inside a definition.

            See also: IF, ELSE
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., Orig orig]) {
                    return Errors.Mismatch("THEN without IF.");
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);

                orig.Branch.Target = state.Compiler.Definition!.Here;

                return Result.Ok;
            }),

        ["BEGIN", """
            ( -- )

            Marks the start of a loop.
            The loop can end in one of three ways:

            - BEGIN ... UNTIL repeats until a flag is true
            - BEGIN ... WHILE ... REPEAT repeats for as long as a flag is true, and tests it in the middle
            - BEGIN ... AGAIN repeats forever, or until something like EXIT stops it

                : COUNTDOWN ( n -- )  BEGIN DUP . 1- DUP 0= UNTIL DROP ;
                3 COUNTDOWN  \ 3 2 1

            It can only be used inside a definition.

            See also: UNTIL, WHILE, AGAIN, DO
            """
        ] =
            Compiling(state => state.Compiler.Control.Add(new Dest("BEGIN", state.Compiler.Definition!.Here))),

        ["UNTIL", """
            ( flag -- )

            Ends a loop that was started with BEGIN.
            The loop repeats if the flag is false, and stops if it's true.

                : COUNTDOWN ( n -- )  BEGIN DUP . 1- DUP 0= UNTIL DROP ;
                3 COUNTDOWN  \ 3 2 1

            The flag is tested at the end, so the loop always runs at least once.
            It can only be used inside a definition.

            See also: BEGIN, WHILE, AGAIN
            """
        ] =
            Backward("UNTIL", Jump.Unless),

        ["AGAIN", """
            ( -- )

            Ends a loop that was started with BEGIN, and repeats it forever.

            Use EXIT to leave the loop:

                : COUNTDOWN ( n -- )  BEGIN DUP 0= IF DROP EXIT THEN DUP . 1- AGAIN ;
                3 COUNTDOWN  \ 3 2 1

            It can only be used inside a definition.

            See also: BEGIN, UNTIL, EXIT, THROW
            """
        ] =
            Backward("AGAIN", Jump.Always),

        ["WHILE", """
            ( flag -- )

            Goes between BEGIN and REPEAT, and leaves the loop if the flag is false.

                : COUNTDOWN ( n -- )  BEGIN DUP 0> WHILE DUP . 1- REPEAT DROP ;
                3 COUNTDOWN  \ 3 2 1

            The flag is tested before the code between WHILE and REPEAT, so that code might not run at all.
            It can only be used inside a definition.

            See also: BEGIN, REPEAT, UNTIL
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., Dest dest]) {
                    return Errors.Mismatch("WHILE without BEGIN.");
                }

                var branch = new Branch(Jump.Unless, "WHILE");

                state.Compile(branch);
                state.Compiler.Control.Insert(state.Compiler.Control.Count - 1, new Orig("WHILE", branch));

                return Result.Ok;
            }),

        ["REPEAT", """
            ( -- )

            Ends a loop that was started with BEGIN and contains WHILE, and goes back to BEGIN.

                : COUNTDOWN ( n -- )  BEGIN DUP 0> WHILE DUP . 1- REPEAT DROP ;
                3 COUNTDOWN  \ 3 2 1

            It can only be used inside a definition.

            See also: BEGIN, WHILE
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., Orig orig, Dest dest]) {
                    return Errors.Mismatch("REPEAT without WHILE.");
                }

                state.Compiler.Control.RemoveRange(state.Compiler.Control.Count - 2, 2);

                state.Compile(new Branch(Jump.Always, "REPEAT")
                {
                    Target = dest.Target
                });

                orig.Branch.Target = state.Compiler.Definition!.Here;

                return Result.Ok;
            }),

        ["DO", """
            ( n1 n2 -- )

            Starts a loop that counts from n2 up to n1, not including n1 itself.
            The loop ends at LOOP, and I leaves the current count.

                : COUNT-TO ( n -- )  0 DO I . LOOP ;
                5 COUNT-TO  \ 0 1 2 3 4

            The loop always runs at least once.
            If the two numbers are equal, it counts through every possible number before it stops, so use ?DO if they might be.

            It can only be used inside a definition.

            See also: ?DO, LOOP, +LOOP, I, LEAVE
            """
        ] =
            Compiling(state => {
                state.Compiler.Definition!.UsesLoops = true;
                state.Compile(
                    state => {
                        var stateStack = state.Stack;
                        if (stateStack.Count < 2) {
                            return Errors.Underflow(2).Within("DO");
                        }

                        var index = stateStack.Pop();

                        state.Loops.Push(index, stateStack.Pop());

                        return Result.Ok;
                    },
                    Effect.PopPair
                );

                state.Compiler.Control.Add(new DoSys(state.Compiler.Definition!.Here, []));
            }),

        ["?DO", """
            ( n1 n2 -- )

            Starts a loop that counts from n2 up to n1, like DO, but skips it if the two numbers are equal.

                : STARS ( n -- )  0 ?DO ." *" LOOP ;
                5 STARS  \ *****
                0 STARS

            It can only be used inside a definition.

            See also: DO, LOOP, +LOOP, I
            """
        ] =
            Compiling(state => {
                var skip = new Branch(Jump.QuestionDo, "?DO");
                state.Compiler.Definition!.UsesLoops = true;
                state.Compile(skip);
                state.Compiler.Control.Add(new DoSys(state.Compiler.Definition!.Here, [skip]));
            }),

        ["LOOP", """
            ( -- )

            Ends a loop that was started with DO or ?DO.
            It adds 1 to the count, and repeats the loop unless the count has reached the limit.

                : COUNT-TO ( n -- )  0 DO I . LOOP ;
                5 COUNT-TO  \ 0 1 2 3 4

            To count by a different amount, use +LOOP.
            It can only be used inside a definition.

            See also: DO, ?DO, +LOOP, I, LEAVE
            """
        ] =
            Looping("LOOP", Jump.Loop),

        ["+LOOP", """
            ( n -- )

            Ends a loop that was started with DO or ?DO, and adds n to the count.

                : EVENS ( -- )  10 0 DO I . 2 +LOOP ;
                EVENS  \ 0 2 4 6 8

            If n is negative, the loop counts down.
            It then includes the limit, which is different from counting up:

                : DOWN ( -- )  0 5 DO I . -1 +LOOP ;
                DOWN  \ 5 4 3 2 1 0

            The loop stops when the count reaches or passes the limit.
            It can only be used inside a definition.

            See also: LOOP, DO, I
            """
        ] =
            Looping("+LOOP", Jump.PlusLoop),

        ["LEAVE", """
            ( -- )

            Leaves a loop that was started with DO or ?DO, and carries on after LOOP.

                : FIRST-MULTIPLE ( n -- )  100 1 DO I OVER MOD 0= IF I . LEAVE THEN LOOP DROP ;
                7 FIRST-MULTIPLE  \ 7

            It can only be used inside a loop.

            See also: DO, LOOP, UNLOOP, EXIT
            """
        ] =
            InLoop(1, state => {
                var loop = state.Compiler.Control.OfType<DoSys>().Last();
                var exit = new Branch(Jump.Leave, "LEAVE");

                loop.Exits.Add(exit);

                return exit;
            }),

        ["UNLOOP", """
            ( -- )

            Gets ready to leave a definition from inside a loop that was started with DO or ?DO.
            Use it just before EXIT, once for each loop that you're inside.

                : SQUARE? ( n -- flag )  100 0 DO DUP I I * = IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
                49 SQUARE? .  \ -1
                50 SQUARE? .  \ 0

            Ian's Forth doesn't need it, but most other Forths do.
            It can only be used inside a loop.

            See also: EXIT, LEAVE, DO
            """
        ] =
            InLoop(1, _ => new(state => {
                if (state.Loops.Count < 1) {
                    return Errors.Thrown(Errors.LoopUnavailable).Within("UNLOOP");
                }

                state.Loops.Count--;

                return Result.Ok;
            }) { Effect = Effect.None }),

        ["I", """
            ( -- n )

            Leaves the current count of the loop that it's in.

                : COUNT-TO ( n -- )  0 DO I . LOOP ;
                5 COUNT-TO  \ 0 1 2 3 4

            In a loop that's inside another one, it's the count of the inner loop, and J is the count of the outer one.
            It can only be used inside a loop that was started with DO or ?DO.

            See also: J, DO, LOOP
            """
        ] =
            InLoop(1, _ => new(state => {
                if (state.Loops.Count < 1) {
                    return Errors.Thrown(Errors.LoopUnavailable).Within("I");
                }

                state.Stack.Push(state.Loops.Index(1));

                return Result.Ok;
            }) { Effect = Effect.Push }),

        ["J", """
            ( -- n )

            Leaves the current count of the outer loop, when it's used in a loop that's inside another one.

                : TIMES-TABLE ( -- )  4 1 DO 4 1 DO I J * 3 .R LOOP CR LOOP ;
                TIMES-TABLE
                \   1  2  3
                \   2  4  6
                \   3  6  9

            It can only be used inside two loops that were started with DO or ?DO.

            See also: I, DO, LOOP
            """
        ] =
            InLoop(2, _ => new(state => {
                if (state.Loops.Count < 2) {
                    return Errors.Thrown(Errors.LoopUnavailable).Within("J");
                }

                state.Stack.Push(state.Loops.Index(2));

                return Result.Ok;
            }) { Effect = Effect.Push }),

        ["CASE", """
            ( -- )

            Starts a choice between several pieces of code, depending on a number.

                : .NUMBER ( n -- )
                    CASE
                        1 OF ." one" ENDOF
                        2 OF ." two" ENDOF
                        ." many"
                    ENDCASE ;
                2 .NUMBER  \ two
                7 .NUMBER  \ many

            The number is compared with each of the ones before OF.
            If one matches, the code up to ENDOF runs, and then the code after ENDCASE.
            If none of them match, the code between the last ENDOF and ENDCASE runs.

            It can only be used inside a definition.

            See also: OF, ENDOF, ENDCASE, IF
            """
        ] =
            Compiling(state => state.Compiler.Control.Add(new CaseSys([]))),

        ["OF", """
            ( x1 x2 -- | x1 )

            Runs the code that follows, up to ENDOF, only if two numbers are equal.
            It's used between CASE and ENDCASE.

            If they're equal, both numbers are removed from the stack.
            If they aren't, only the top one is, so that the other can be compared again.

                : .NUMBER ( n -- )
                    CASE
                        1 OF ." one" ENDOF
                        2 OF ." two" ENDOF
                        ." many"
                    ENDCASE ;
                2 .NUMBER  \ two

            It can only be used inside a definition.

            See also: CASE, ENDOF, ENDCASE
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., CaseSys]) {
                    return Errors.Mismatch("OF without CASE.");
                }

                var next = new Branch(Jump.Of, "OF");

                state.Compile(next);
                state.Compiler.Control.Add(new OfSys(next));

                return Result.Ok;
            }),

        ["ENDOF", """
            ( -- )

            Ends the code that was started by OF, and goes to the end of the CASE.

                : .NUMBER ( n -- )
                    CASE
                        1 OF ." one" ENDOF
                        2 OF ." two" ENDOF
                        ." many"
                    ENDCASE ;
                2 .NUMBER  \ two

            It can only be used inside a definition.

            See also: OF, CASE, ENDCASE
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., CaseSys selection, OfSys of]) {
                    return Errors.Mismatch("ENDOF without OF.");
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);

                var exit = new Branch(Jump.Always, "ENDOF");

                state.Compile(exit);
                selection.Exits.Add(exit);

                of.Branch.Target = state.Compiler.Definition!.Here;

                return Result.Ok;
            }),

        ["ENDCASE", """
            ( x -- )

            Ends a choice that was started with CASE.

            If none of the numbers matched, it removes the number that was being compared from the stack.
            That means any code just before it has to leave an extra item on the stack, if it also leaves a result:

                : PRICE ( n -- n )
                    CASE
                        1 OF 10 ENDOF
                        2 OF 18 ENDOF
                        9 * DUP
                    ENDCASE ;
                2 PRICE .  \ 18
                5 PRICE .  \ 45

            It can only be used inside a definition.

            See also: CASE, OF, ENDOF
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., CaseSys selection]) {
                    return Errors.Mismatch("ENDCASE without CASE.");
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);
                state.Compile(
                    state => {
                        if (state.Stack.Count < 1) {
                            return Errors.Underflow(1).Within("ENDCASE");
                        }

                        state.Stack.Pop();
                        return Result.Ok;
                    },
                    Effect.Pop
                );

                Resolve(selection.Exits, state.Compiler.Definition!.Here);

                return Result.Ok;
            }),

        ["EXIT", """
            ( -- )

            Leaves the definition right away, without running the rest of it.

                : SAFE/ ( n1 n2 -- n3 )  DUP 0= IF 2DROP 0 EXIT THEN / ;
                10 2 SAFE/ .  \ 5
                10 0 SAFE/ .  \ 0

            Inside a loop that was started with DO or ?DO, use UNLOOP first.
            It can only be used inside a definition.

            See also: UNLOOP, LEAVE, ;
            """
        ] =
            Compiling(state => state.Compile(state.Compiler.Definition!.Exit)),

        ["CS-PICK", """
            ( u -- )

            Copies an unfinished control structure in the definition that's being written, so that it can be finished more than once.
            The number u says which one to copy, counting back from 0 for the most recent.

            Use it in immediate words that make new kinds of control structure.
            This makes a word that goes back to BEGIN if a flag is false, without ending the loop:

                : ?AGAIN ( flag -- )  0 CS-PICK POSTPONE UNTIL ; IMMEDIATE
                : THREES ( -- )  0 BEGIN 1+ DUP 3 MOD 0= ?AGAIN DUP . DUP 9 = UNTIL DROP ;
                THREES  \ 3 6 9

            It works on structures made by IF, AHEAD, WHILE and BEGIN, and throws exception -22 for any other.

            See also: CS-ROLL, POSTPONE, IMMEDIATE
            """
        ] =
            Take((state, n) => {
                if (!state.Compiler.IsDefining) {
                    return new Error(Errors.CompileOnly, "Only valid inside a definition.");
                }

                if (n < 0 || n >= state.Compiler.Control.Count || state.Compiler.Control[^(int)(n + 1)] is not (Orig or Dest)) {
                    return Errors.Mismatch("Requires an IF, AHEAD, WHILE or BEGIN.");
                }

                state.Compiler.Control.Add(state.Compiler.Control[^(int)(n + 1)]);

                return Result.Ok;
            }) with { CompileOnly = true },

        ["CS-ROLL", """
            ( u -- )

            Moves an unfinished control structure in the definition that's being written, so that it's the next one to be finished.
            The number u says which one to move, counting back from 0 for the most recent.

            Use it in immediate words that make new kinds of control structure.
            This makes a word that does the same thing as ELSE:

                : OTHERWISE ( -- )  POSTPONE AHEAD 1 CS-ROLL POSTPONE THEN ; IMMEDIATE
                : CHECK ( n -- )  10 > IF ." Big" OTHERWISE ." Small" THEN ;
                5 CHECK  \ Small

            It works on structures made by IF, AHEAD, WHILE and BEGIN, and throws exception -22 for any other.

            See also: CS-PICK, POSTPONE, IMMEDIATE
            """
        ] =
            Take((state, n) => {
                if (!state.Compiler.IsDefining) {
                    return new Error(Errors.CompileOnly, "Only valid inside a definition.");
                }

                if (n < 0 || n >= state.Compiler.Control.Count || state.Compiler.Control[^(int)(n + 1)..].Any(entry => entry is not (Orig or Dest))) {
                    return Errors.Mismatch("Requires IFs, AHEADs, WHILEs or BEGINs.");
                }

                var index = state.Compiler.Control.Count - 1 - (int)n;
                var entry = state.Compiler.Control[index];

                state.Compiler.Control.RemoveAt(index);
                state.Compiler.Control.Add(entry);

                return Result.Ok;
            }) with { CompileOnly = true },

        ["CS-DROP", """
            ( -- )

            Throws away the most recent unfinished control structure in the definition that's being written, without finishing it.

            Use it in immediate words that make new kinds of control structure, once a copy made by CS-PICK has been finished instead.
            This makes a loop that goes back to BEGIN whenever ?REPEAT finds a true flag, and ends at END-REPEAT:

                : ?REPEAT ( flag -- )  POSTPONE 0= 0 CS-PICK POSTPONE UNTIL ; IMMEDIATE
                : END-REPEAT ( -- )  CS-DROP ; IMMEDIATE
                : HALVES ( n -- )  BEGIN DUP . 2/ DUP ?REPEAT DROP END-REPEAT ;
                20 HALVES  \ 20 10 5 2 1

            Only throw away an IF, AHEAD or WHILE after finishing a copy of it, because its jump has to go somewhere.
            It works on structures made by IF, AHEAD, WHILE and BEGIN, and throws exception -22 for any other.

            CS-DROP is new in the next version of the Forth standard, so older Forths may not have it.

            See also: CS-PICK, CS-ROLL, POSTPONE, IMMEDIATE
            """
        ] =
            new(state => {
                if (!state.Compiler.IsDefining) {
                    return new Error(Errors.CompileOnly, "Only valid inside a definition.");
                }

                if (state.Compiler.Control is not [.., Orig or Dest]) {
                    return Errors.Mismatch("Requires an IF, AHEAD, WHILE or BEGIN.");
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);

                return Result.Ok;
            }) { CompileOnly = true },

        // Locals
        ["{:", """
            ( x1 ... xn -- )

            Takes items off the stack and gives them names, which you can use in the rest of the definition.
            The names go up to :} and are in the same order as the items, so the last one is the top of the stack.

                : AREA ( n1 n2 -- n3 )  {: width height :} width height * ;
                3 4 AREA .  \ 12

            Use TO to change what a name holds.
            Names after a | don't take an item from the stack, and anything after -- is a comment:

                : AVERAGE ( n1 n2 -- n3 )  {: a b | sum -- n :} a b + TO sum sum 2 / ;
                10 20 AVERAGE .  \ 15

            It can only be used inside a definition.

            See also: TO, LOCALS|, (LOCAL)
            """
        ] =
            Compiling(state => {
                List<string> arguments = [];
                List<string> values = [];
                var names = arguments;
                var comment = false;

                while (true) {
                    var token = state.Tokens.Next();
                    if (token.IsEmpty) {
                        if (!state.Refill()) {
                            return Errors.Mismatch("{: without :}.");
                        }

                        continue;
                    }

                    if (token is ":}") {
                        break;
                    }

                    if (comment) {
                        continue;
                    }

                    if (token is "--") {
                        comment = true;
                    }
                    else if (token is "|") {
                        names = values;
                    }
                    else {
                        names.Add(token.ToString());
                    }
                }

                Declare(state, [.. arguments, .. values], arguments.Count, lastOnTop: true);
                return Result.Ok;
            }),

        ["LOCALS|", """
            ( xn ... x1 -- )

            Takes items off the stack and gives them names, which you can use in the rest of the definition.
            The names go up to | and are in the opposite order from the items, so the first one is the top of the stack.

                : SUBTRACT ( n1 n2 -- n3 )  LOCALS| b a | a b - ;
                10 3 SUBTRACT .  \ 7

            It's only here for old programs.
            Use {: in new ones, because its names are in a more natural order.

            See also: {:, TO, (LOCAL)
            """
        ] =
            Compiling(state => {
                List<string> names = [];

                while (true) {
                    var token = state.Tokens.Next();
                    if (token.IsEmpty) {
                        return Errors.Mismatch("LOCALS| without |.");
                    }

                    if (token is "|") {
                        break;
                    }

                    names.Add(token.ToString());
                }

                Declare(state, names, names.Count, lastOnTop: false);

                return Result.Ok;
            }),

        ["(LOCAL)", """
            ( addr u -- )

            Adds a local variable to the definition that's being written.

            Use it in immediate words that make new ways to name local variables.
            Give it the name of each variable as a string, and then an empty string to finish.

                : LOCAL ( "name" -- )  PARSE-NAME (LOCAL) 0 0 (LOCAL) ; IMMEDIATE
                : DOUBLE ( n -- n )  LOCAL x x x + ;
                5 DOUBLE .  \ 10

            The variables take their values from the stack, starting from the top.
            It throws exception -14 outside of a definition.

            See also: {:, LOCALS|, PARSE-NAME
            """
        ] =
            Region((state, address, length) => {
                if (!state.Compiler.IsDefining) {
                    return new Error(Errors.CompileOnly, "Only valid inside a definition.");
                }

                var pending = state.Compiler.Definition!.Pending;

                if (length > 0) {
                    pending.Add(ReadText(state, address, length).ToString());
                    return Result.Ok;
                }

                Declare(state, pending, pending.Count, lastOnTop: false);
                pending.Clear();

                return Result.Ok;
            }) with { CompileOnly = true },

        // Exceptions
        ["CATCH", """
            ( i*x xt -- j*x 0 | i*x n )

            Runs a word, and stops any error in it from stopping the rest of your program.
            It leaves 0 if the word finished, or the exception number if it didn't.

                : DIVIDE ( n1 n2 -- )  ['] / CATCH IF 2DROP ." Can't divide" ELSE . THEN ;
                10 2 DIVIDE  \ 5
                10 0 DIVIDE  \ Can't divide

            If there's an error, the stack goes back to the size it was before the word ran.
            The items on it might have changed, so you'll usually want to DROP the ones that the word was going to use.
            The floating-point, big-integer and return stacks go back to their sizes as well.
            CATCH-RESTORES makes it put back a user variable too.

            Errors in Forth's own words have negative numbers, and your program can make its own with THROW.
            ERROR$ leaves the message of the error it caught, and ERROR-LOCATION where it happened.
            THROW or THROW$ with that number throws the same error again, in the definition that ran CATCH, until the definition finishes or starts another CATCH.

            See also: THROW, ERROR$, ERROR-LOCATION, CATCH-RESTORES, ', ['], EXECUTE
            """
        ] =
            Running((state, word) => {
                var depth = state.Stack.Count;
                var floats = state.Floats.Count;
                var bigs = state.Bigs.Count;
                var returns = state.ReturnStack.Count;
                var loops = state.Loops.Count;
                var frame = state.LocalBase;
                var top = state.LocalTop;
                var job = state.Job;
                var fields = job.LogFields;
                var fieldCount = fields.Count;
                var calls = state.Depth;
                var sources = state.Sources.Count;
                var later = job.Later.Count;
                var scopes = job.Scopes.Count;
                var restores = state.CatchRestores.Count;
                Span<long> saved = restores == 0
                    ? default
                    : restores <= 16
                        ? stackalloc long[restores]
                        : new long[restores];
                Result result;

                if (restores > 0) {
                    state.SaveRestores(saved);
                }

                state.Forget(calls);

                try {
                    result = word.Call(state);
                }
                catch (OutOfMemoryException) {
                    while (state.Sources.Count > sources) {
                        state.Pop();
                    }

                    state.Depth = calls;
                    result = Unwind(state, later, scopes, Errors.OutOfMemory().Within(word, given: true), false);
                }

                if (result is Ok) {
                    state.Stack.Push(0);
                    return Result.Ok;
                }

                if (result is not Error { Leaving: null } error) {
                    return result;
                }

                Discard(job.LogFields, fields, fieldCount);
                state.PutBackRestores(saved);

                state.Stack.Resize(depth);
                state.Floats.Resize(floats);
                state.Bigs.Resize(bigs);
                state.ReturnStack.Resize(returns);

                state.Loops.Count = loops;
                state.LocalBase = frame;
                state.LocalTop = top;
                state.Caught(error, calls);

                if (error.Code == Errors.UserInterrupt) {
                    state.Scheduler.Caught();
                }

                if (job.Recent.Count == 8) {
                    job.Recent.RemoveAt(0);
                }

                var defined = error.Trace;

                while (defined is { Body: null } or { Private: true }) {
                    defined = defined.Inner;
                }

                job.Recent.Add((error, defined is null ? state.Location() : null));

                state.Stack.Push(error.Code);

                return Result.Ok;
            }),

        ["THROW", """
            ( n -- )

            Stops what's running and goes back to the last CATCH, which leaves n on the stack.
            It does nothing if n is 0.

                : CHECK-AGE ( n -- n )  DUP 0< IF 100 THROW THEN ;
                30 ' CHECK-AGE CATCH . .  \ 0 30
                -5 ' CHECK-AGE CATCH .  \ 100

            Use positive numbers for your own errors, because Forth uses negative ones, or EXCEPTION for a number with a message of its own, or THROW$ to throw a number with a message made as the program runs.

            It does nothing for 0 so that it can follow a word that leaves 0 for success, such as OPEN-FILE.

            In a definition that caught an error with CATCH, THROW with that error's number throws it again as it was, with its message and the trace of where it happened, so the definition can pass on an error it doesn't deal with:

                : LOAD-STATIONS ( -- )  S" stations.json" SLURP-FILE 2DROP ;
                : SETUP ( -- )  ['] LOAD-STATIONS CATCH ?DUP IF  ." Not loaded. "  THROW  THEN ;
                ' SETUP CATCH ERROR$ TYPE  \ Not loaded. File not found: stations.json

            That lasts until the definition finishes or starts another CATCH, or at the prompt and in a file, until the line ends.
            Anywhere else, THROW throws n with the message that goes with it, even after a word that the definition called caught an error with that number.

            A word that leaves an ior, such as OPEN-FILE or READ-LINE, keeps what went wrong in the same way, so THROW with that ior throws an error that says why, such as which file wasn't there or what was wrong with the data:

                : .NOTES ( -- )  S" no-such-notes.txt" R/O OPEN-FILE THROW  CLOSE-FILE THROW ;
                ' .NOTES CATCH ERROR$ TYPE  \ File not found: no-such-notes.txt

            It lasts as a caught error does, until the definition that used the word finishes or starts a CATCH, or until another word in it leaves the same ior.
            A definition that finishes with the ior on top of the stack passes its reason to its caller:

                : OPEN-NOTES ( -- fileid ior )  S" no-such-notes.txt" R/O OPEN-FILE ;
                : .FIRST-NOTE ( -- )  OPEN-NOTES THROW  CLOSE-FILE THROW ;
                ' .FIRST-NOTE CATCH ERROR$ TYPE  \ File not found: no-such-notes.txt

            IOR$ gives an ior a reason of the program's own.

            If there's no CATCH, it clears the stack, prints a message and goes back to the prompt, or stops the program if it was run from a file.

            See also: CATCH, THROW$, IOR$, EXCEPTION, ABORT, ABORT"
            """
        ] =
            Take((state, code) => code switch {
                0 => Result.Ok,
                _ when state.Rethrown(code) is { } caught => caught,
                _ => Thrown(state, code),
            }),

        ["THROW$", """
            ( n addr u -- )

            Throws the exception n with the string as its message, as THROW throws n with the message that goes with it.
            It does nothing if n is 0.

                : CHECK-DAYS ( n -- n )  DUP 1 15 WITHIN 0= IF -24 S" Requires from 1 to 14 days." THROW$ THEN ;
                30 ' CHECK-DAYS CATCH ERROR$ TYPE DROP  \ Requires from 1 to 14 days.

            The message can be made as the program runs, such as with FORMAT, so it can say which value was wrong.
            An empty string throws n with the message that goes with it, as THROW does.

            If a CATCH in the same definition, or on the same line, caught an error with the number n, it throws that error again with the string in front, so the message says what the program was doing and still says why it failed:

                : LOAD-STATIONS ( -- )  S" stations.json" SLURP-FILE 2DROP ;
                : SETUP ( -- )  ['] LOAD-STATIONS CATCH ?DUP IF S" Unable to load the stations." THROW$ THEN ;
                ' SETUP CATCH ERROR$ TYPE  \ Unable to load the stations: File not found: stations.json

            The full stop at the end of the string is left out there, and the error keeps its number and the trace of where it happened.
            As with THROW, that lasts until the definition finishes or starts another CATCH.
            An error caught in a word that the definition called isn't thrown again, even when that word leaves its number as CATCH does, so THROW$ there throws a new error with the string as its message.
            A quotation is a definition of its own, so the same goes for a CATCH inside one, as in [: ['] LOAD-STATIONS CATCH ;] EXECUTE, though ERROR$ still finds the error it caught.
            The ior of a word such as OPEN-FILE isn't an error that was caught, so THROW$ after OPEN-FILE throws a new error with the string as its message, where THROW would say which file wasn't found.
            When a package's word throws, the message starts with the package's name, such as tides: Requires a station, and it leaves out the words that the package keeps private.

            THROW$ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: THROW, IOR$, ERROR$, ERROR-LOCATION, CATCH, EXCEPTION
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var text = ReadText(state, address, length).ToString();

                return state.Stack.Pop() switch {
                    0 => Result.Ok,
                    var code when state.Rethrown(code, left: false) is { } caught => text.Length == 0 ? caught : caught.Reworded(text),
                    var code => text.Length == 0 ? Thrown(state, code) : new Error(code, text),
                };
            }),

        ["IOR$", """
            ( n addr u -- n )

            Leaves the ior n with the string as its reason.
            THROW with n then gives that reason.
            It leaves 0 if n is 0.

                : OPEN-STATION ( addr u -- fileid ior )
                    2DUP FILE-EXISTS? IF  R/O OPEN-FILE EXIT  THEN
                    2DROP 0 -38 S" Requires a station that has readings." IOR$ ;
                : .READINGS ( -- )  S" porch.txt" OPEN-STATION THROW  CLOSE-FILE THROW ;
                ' .READINGS CATCH ERROR$ TYPE  \ Requires a station that has readings.

            It's for a word that leaves an ior, as OPEN-FILE does.
            Its callers can then throw an error that says what went wrong.
            The string can be made as the program runs, such as with FORMAT.
            The reason lasts as OPEN-FILE's does.
            A definition that finishes with n on top of the stack passes it to its caller.
            An empty string leaves n with the message that goes with the number.

            IOR$ is Ian's Forth's own word.
            It isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: THROW, THROW$, ERROR$, CATCH
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var text = ReadText(state, address, length).ToString();
                var code = state.Stack.Pop();

                state.Stack.Push(code == 0 ? 0 : state.Ior(text.Length == 0 ? Thrown(state, code) : new Error(code, text)));

                return Result.Ok;
            }),

        ["ERROR$", """
            ( n -- addr u )

            Leaves the message of the error with the number n that this task caught most recently, to log it or show it to someone using the program.

                : LOAD-STATIONS ( -- )  S" stations.json" SLURP-FILE 2DROP ;
                ' LOAD-STATIONS CATCH ERROR$ TYPE  \ File not found: stations.json

            It leaves out the place and the name of the word that threw it, which ERROR-LOCATION and the error's trace give.
            If the program reworded the error with THROW$, the new text is in front, and if a package's word threw it, the package's name is.
            Unlike THROW and THROW$, which throw an error again only in the definition that caught it, ERROR$ finds it wherever this task caught it.

            For the ior of a word such as OPEN-FILE, it leaves the reason wherever THROW would find it:

                S" no-such-notes.txt" R/O OPEN-FILE NIP ERROR$ TYPE  \ File not found: no-such-notes.txt

            If this task hasn't caught an error with that number, it leaves the message that goes with the number, as THROW would print it, and it leaves an empty string for 0:

                -10 ERROR$ TYPE  \ Division by zero.

            ERROR$ is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ERROR-LOCATION, THROW$, CATCH, LOG-ERROR
            """,
            Lifetime.ShortLived()
        ] =
            Take((state, code) => PushText(
                state,
                code == 0
                    ? ""
                    : state.Reason(code) is { } reason
                        ? reason.Reason
                        : Caught(state, code) is { } caught
                            ? caught.Error.Reason
                            : Thrown(state, code).Text
            )),

        ["ERROR-LOCATION", """
            ( n -- addr u )

            Leaves where the error with the number n that this task caught most recently happened: the definition it was in and, if the definition is in a file, the file, line and column, as an error's trace shows them.

                : AVERAGE ( total count -- n )  / ;
                10 0 ' AVERAGE CATCH NIP NIP ERROR-LOCATION TYPE  \ AVERAGE

            In a file, it leaves something like AVERAGE (stats.fth:1:33), and it ends with the task's name, such as in task SAMPLER, if the error came from a task through JOIN.
            If the error didn't happen in a definition, it leaves the place of the line CATCH ran on.
            If this task hasn't caught an error with that number, it leaves an empty string.

            ERROR-LOCATION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ERROR$, CATCH, THROW$, LOG-FIELD
            """,
            Lifetime.ShortLived()
        ] =
            Take((state, code) => PushText(state, Caught(state, code) is { } caught ? caught.Error.Where(caught.Line) : "")),

        ["ABORT", """
            ( -- )

            Stops what's running, clears the stack and goes back to the prompt.
            If the program was run from a file, the program stops.

            It does the same thing as -1 THROW, so CATCH can stop it:

                ' ABORT CATCH .  \ -1

            See also: ABORT", THROW, QUIT, BYE
            """
        ] =
            new(_ => Errors.Thrown(Errors.Abort)),

        ["ABORT\"", """
            ( flag "text" -- )

            Stops what's running and prints the text that follows, up to the next quotation mark, if the flag is true.
            It does nothing if the flag is false.

                : RECIPROCAL ( n -- n )  DUP 0= ABORT" Can't use zero" 1000 SWAP / ;
                4 RECIPROCAL .  \ 250

            After printing the text, it does the same thing as ABORT.
            CATCH can stop it, and then it leaves -2 and doesn't print the text:

                0 ' RECIPROCAL CATCH .  \ -2

            It can only be used inside a definition.

            See also: ABORT, THROW, CATCH
            """
        ] =
            Compiling(state => {
                var message = state.Tokens.ReadUntil('"', out _).ToString();

                state.Compile(
                    s => {
                        if (s.Stack.Count < 1) {
                            return Errors.Underflow(1).Within("ABORT\"");
                        }

                        return s.Stack.Pop() == 0 ? Result.Ok : new Error(Errors.AbortMessage, message);
                    },
                    Effect.Pop
                );
            }),

        ["QUIT", """
            ( -- )

            Stops what's running and goes back to the prompt, without clearing the stack or printing anything.
            If the program was run from a file, the program stops.

            It doesn't leave Ian's Forth, which is what BYE does.

            See also: ABORT, BYE
            """
        ] =
            new(_ => new Error(Errors.Quit, "")),
    };

    public static Error Thrown(State state, long code) =>
        code <= Errors.FirstException && Errors.FirstException - code < state.Exceptions.Count
            ? new Error(code, state.Exceptions[(int)(Errors.FirstException - code)])
            : Errors.Thrown(code);

    private static (Error Error, string? Line)? Caught(State state, long code) {
        var recent = state.Job.Recent;

        for (var i = recent.Count - 1; i >= 0; i--) {
            if (recent[i].Error.Code == code) {
                return recent[i];
            }
        }

        return null;
    }

    private static void Discard<T>(List<T> pending, List<T> before, int count) {
        if (!ReferenceEquals(pending, before)) {
            pending.Clear();
        }
        else if (pending.Count > count) {
            pending.RemoveRange(count, pending.Count - count);
        }
    }

    private static Result Begin(State state, string name) {
        var word = new Word(_ => new Error(Errors.Unsupported, "Definition is not finished.")) { Name = name };
        var definition = state.Begin(word, named: name.Length > 0);

        definition.Record(state.Source, state.Tokens.Line, state.Tokens.Start);
        definition.Column = state.Reading()?.Column ?? 0;

        state.Compiler.Control.Clear();
        state.Compiler.Control.Add(new ColonSys(definition));

        state.IsCompiling = true;

        return Result.Ok;
    }

    private static string StackComment(State state) {
        var rest = state.Tokens.Line.AsSpan(state.Tokens.End).TrimStart(" \t");
        var close = rest.IndexOfAny(')', '\n');

        return rest is ['(', ' ' or '\t', ..] && close > 0 && rest[close] == ')' ? $" {rest[..(close + 1)]}" : "";
    }

    private static Result Unclosed(State state) =>
        Errors.Mismatch($"Unclosed {state.Compiler.Control.LastOrDefault()?.Opener ?? "definition"}.");

    private static Word Accessing<T>(string kind, Func<long, Instruction> access, Effect effect) where T : Data => Immediate(state =>
        Find(state, word => word is T data ? Perform(state, word, access(data.Address), effect) : new Error(Errors.InvalidName, $"{word.Name} is not a {kind}.")));

    private static Result CompileCall(State state, Word word) {
        if (!state.Compiler.IsDefining) {
            return new Error(Errors.CompileOnly, "Only valid inside a definition.");
        }

        state.Compile(word);
        return Result.Ok;
    }

    private static Result Forward(State state, string opener, Branch branch) {
        state.Compile(branch);
        state.Compiler.Control.Add(new Orig(opener, branch));

        return Result.Ok;
    }

    private static Word Backward(string closer, Jump jump) => Compiling(state => {
        if (state.Compiler.Control is not [.., Dest dest]) {
            return Errors.Mismatch($"{closer} without BEGIN.");
        }

        state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);
        state.Compile(new Branch(jump, closer) { Target = dest.Target });

        return Result.Ok;
    });

    private static Word Looping(string closer, Jump jump) => Compiling(state => {
        if (state.Compiler.Control is not [.., DoSys block]) {
            return Errors.Mismatch($"{closer} without DO.");
        }

        state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);
        state.Compile(new Branch(jump, closer)
        {
            Target = block.Body
        });

        Resolve(block.Exits, state.Compiler.Definition!.Here);

        return Result.Ok;
    });

    private static Word InLoop(int depth, Func<State, Word> compile) => Compiling(state => {
        var loops = 0;

        for (var i = state.Compiler.Control.Count - 1; i >= 0 && state.Compiler.Control[i] is not QuotationSys; i--) {
            if (state.Compiler.Control[i] is DoSys) {
                loops++;
            }
        }

        if (loops < depth) {
            return new Error(Errors.LoopUnavailable, depth == 1 ? "Only valid inside DO ... LOOP." : "Only valid inside nested DO ... LOOPs.");
        }

        state.Compile(compile(state));

        return Result.Ok;
    });

    private static void Resolve(List<Branch> branches, int target) {
        foreach (var branch in branches) {
            branch.Target = target;
        }
    }

    private static void Declare(State state, List<string> names, int initialized, bool lastOnTop) {
        var definition = state.Compiler.Definition!;
        var first = definition.LocalCount;
        var count = names.Count;

        foreach (var name in names) {
            definition.AddLocal(name);
        }

        state.Compile(
            state => {
                var stateStack = state.Stack;

                if (stateStack.Count < initialized) {
                    return Errors.Underflow(initialized);
                }

                var frame = state.LocalBase + first;
                state.ReserveLocals(frame + count);
                var locals = state.Locals;

                for (var i = 0; i < initialized; i++) {
                    locals[frame + (lastOnTop ? initialized - 1 - i : i)] = stateStack.Pop();
                }

                if (count > initialized) {
                    Array.Clear(locals, frame + initialized, count - initialized);
                }

                return Result.Ok;
            },
            new Effect(initialized, 0)
        );
    }

    public static Instruction Local(int index) => state => {
        state.Stack.Push(state.Locals[state.LocalBase + index]);
        return Result.Ok;
    };

    private static Instruction Fetch(long address) => state => {
        state.Stack.Push(state.Memory[address]);
        return Result.Ok;
    };

    private static Instruction Store(long address) => state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        state.Memory[address] = state.Stack.Pop();
        return Result.Ok;
    };
}
