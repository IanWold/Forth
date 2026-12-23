namespace Forth;

internal static partial class Words {
    private static WordSet MemoryWords() => new("Memory") {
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

        ["?REGION", """
            ( addr u -- addr u )

            Checks that the u cells that start at addr are all in your program's memory, and leaves addr and u as they were.
            It's for the start of a word that takes a region of memory, so that a wrong one is reported before the word does anything:

                : DOUBLE-ALL ( addr u -- )  ?REGION 0 ?DO  DUP I CELLS + DUP @ 2* SWAP !  LOOP DROP ;
                CREATE PRICES 3 , 5 ,
                PRICES 2 DOUBLE-ALL  PRICES ? PRICES CELL+ ?  \ 6 10
                PRICES -1 ' DOUBLE-ALL CATCH NIP NIP .  \ -9

            It throws exception -9 if any of the cells are outside your program's memory, or if u is negative.
            No cells is a region too, so u can be 0, as long as addr is in your program's memory or just past its end.

            ?REGION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MOVE, FILL, THROW$, HERE
            """
        ] =
            Region((state, address, length) => state.Stack.Push(address, length)),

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
            Each task has its own PAD, so another task can't change what's there either.
            A task's PAD is given back when its word finishes, so its address is no use after that.

            See also: ALLOT, BUFFER:, ALLOCATE
            """
        ] =
            new(state => {
                state.Stack.Push(state.Pad);
                return Result.Ok;
            }) { Effect = Effect.Push },

        // Memory allocation
        ["ALLOCATE", """
            ( u -- addr ior )

            Reserves u cells of memory.
            The ior is 0 if it worked or -59 if it didn't, so you can use THROW after it.

                100 ALLOCATE THROW VALUE SCORES
                95 SCORES 3 CELLS + !
                SCORES 3 CELLS + @ .  \ 95
                SCORES FREE THROW

            The cells contain 0 to start with, but they might not in other Forths.
            Unlike the memory from ALLOT, you can give it back in any order.

            See also: FREE, RESIZE, ALLOT, THROW
            """,
            Lifetime.Caller("The memory", "FREE")
        ] =
            Take((state, size) => {
                var allocated = state.Memory.TryHand(size, out var address);

                state.Stack.Push(address, allocated ? 0 : -59);

                return Result.Ok;
            }),

        ["FREE", """
            ( addr -- ior )

            Gives back memory that was reserved by ALLOCATE, or that a word such as SLURP-FILE or TABLE left for you to give back with FREE.
            The ior is 0 if it worked or -60 if it didn't.

                100 ALLOCATE THROW VALUE SCORES
                SCORES FREE THROW

            Don't use the memory after that.
            Its address never becomes valid again, even once ALLOCATE has handed out more memory, so a word that uses it throws -9 rather than reading someone else's data.
            FREE gives -60 for memory that was already given back, and for memory that Ian's Forth owns, such as PAD or a string that S" leaves, instead of giving it back.

                SCORES FREE .  \ -60

            Memory that holds a task, from EXECUTE-TASK or from CONSTRUCT in memory from ALLOCATE, can be given back once the task's word has finished, and the task is forgotten with it.
            FREE gives -60 while the task is still running, so JOIN it first.

            See also: ALLOCATE, RESIZE, FREE-LATER, EXECUTE-TASK
            """
        ] =
            Take((state, address) => {
                if (!state.Memory.IsHanded(address) || state.Scheduler.Busy(address)) {
                    state.Stack.Push(-60);
                    return Result.Ok;
                }

                state.Scheduler.ForgetBlock(address);
                state.Stack.Push(state.Memory.TryFree(address) ? 0 : -60);

                return Result.Ok;
            }),

        ["RESIZE", """
            ( addr1 u -- addr2 ior )

            Changes the size of some memory that was reserved by ALLOCATE to u cells.
            The ior is 0 if it worked or -61 if it didn't.

                100 ALLOCATE THROW VALUE SCORES
                SCORES 200 RESIZE THROW TO SCORES
                SCORES FREE THROW

            What's stored in the memory stays the same, except that the end is lost if the new size is smaller.
            The address never changes in Ian's Forth, but it might in other Forths, so always use the new one.
            It works on the memory that FREE accepts, except what TABLE, S>JSON and other words that leave a handle return, and gives -61 for anything else.
            It forgets a task in the memory, as FREE does, and gives -61 while the task is still running.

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

                if (!state.Scheduler.Busy(address) && state.Memory.TryResizeHanded(address, size)) {
                    state.Scheduler.ForgetBlock(address);
                    stateStack.Push(address, 0);
                }
                else {
                    stateStack.Push(address, -61);
                }

                return Result.Ok;
            }),

        ["SCOPE-EXECUTE", """
            ( i*x xt -- j*x )

            Runs the word with the execution token xt, and when it ends, whether it returns or throws, runs what EXECUTE-LATER, FREE-LATER and CLOSE-LATER registered while it ran, newest first, as Go's defer does at the end of a function.
            So a word can arrange to close what it opens right where it opens it, and it's closed even when something after that throws.

                : RELEASED ( n -- )  ." released " . ;
                : WORK ( -- )  1 ['] RELEASED EXECUTE-LATER  2 ['] RELEASED EXECUTE-LATER  ." working " ;
                ' WORK SCOPE-EXECUTE  \ working released 2 released 1

            The releases run when xt throws too, and then the error goes on to the CATCH around it:

                : FAIL ( -- )  3 ['] RELEASED EXECUTE-LATER  100 THROW ;
                ' FAIL ' SCOPE-EXECUTE CATCH .  \ released 3 100

            If a release throws, the other releases still run, and then SCOPE-EXECUTE throws the first release's error and prints any other's as a warning.
            If xt threw as well, SCOPE-EXECUTE throws xt's error, which says what went wrong first, and prints each release's as a warning.

            Scopes nest, and each task has its own.
            A task's whole word is a scope too, so what it registers outside SCOPE-EXECUTE is released when the task ends.
            In the main task, what's registered outside SCOPE-EXECUTE is released when the program ends.

            SCOPE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EXECUTE-LATER, FREE-LATER, CLOSE-LATER, CATCH, OPEN-FILE-EXECUTE, ALLOCATE-EXECUTE
            """
        ] =
            Resolving((state, word) => {
                var start = state.Job.Later.Count;

                return EndScope(state, start, word.Call(state));
            }),

        ["EXECUTE-LATER", """
            ( x xt -- )

            Registers the word with the execution token xt to run with x on the stack when the scope around it ends, so the word takes ( x -- ).

                : CLOSED ( n -- )  ." closed " . ;
                : WORK ( -- )  7 ['] CLOSED EXECUTE-LATER  ." working " ;
                ' WORK SCOPE-EXECUTE  \ working closed 7

            The scope is the nearest SCOPE-EXECUTE, or a task's whole word, or in the main task, the whole program, whose releases run when it ends, when BYE runs, or when you leave the prompt.
            The word runs whether the scope returns or throws, and the newest one registered runs first.
            FREE-LATER and CLOSE-LATER register the two releases that programs need most.

            EXECUTE-LATER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCOPE-EXECUTE, FREE-LATER, CLOSE-LATER
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                state.Job.Later.Add((stateStack.Pop(), word));

                return Result.Ok;
            }),

        ["FREE-LATER", """
            ( addr -- )

            Gives back the memory at addr with FREE when the scope around it ends, and throws FREE's ior if it isn't 0, as EXECUTE-LATER with FREE THROW would.

                : SQUARES ( n -- )  DUP ALLOCATE THROW  DUP FREE-LATER  SWAP 0 DO  I I * OVER I CELLS + !  LOOP  3 CELLS + @ . ;
                10 ' SQUARES SCOPE-EXECUTE  \ 9

            The memory has to come from ALLOCATE or from a word that says to give it back with FREE.
            It isn't checked until the scope ends, so memory that FREE refuses makes the scope throw -60 then.

            FREE-LATER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FREE, SCOPE-EXECUTE, EXECUTE-LATER, ALLOCATE-EXECUTE
            """
        ] =
            Later(Releasing("FREE-LATER", "FREE")),

        ["CLOSE-LATER", """
            ( fileid -- )

            Closes the file with CLOSE-FILE when the scope around it ends, and throws CLOSE-FILE's ior if it isn't 0, as EXECUTE-LATER with CLOSE-FILE THROW would.

                S" Hello" S" later.txt" SPIT-FILE
                : FIRST-LINE ( -- )  S" later.txt" R/O OPEN-FILE THROW  DUP CLOSE-LATER  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
                ' FIRST-LINE SCOPE-EXECUTE  \ Hello

            It takes any file id that CLOSE-FILE closes, such as one from OPEN-PIPE, S>FILE or a socket.

            CLOSE-LATER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-FILE, SCOPE-EXECUTE, EXECUTE-LATER, OPEN-FILE-EXECUTE
            """
        ] =
            Later(Releasing("CLOSE-LATER", "CLOSE-FILE")),

        ["ALLOCATE-EXECUTE", """
            ( i*x u xt -- j*x )

            Reserves u cells of memory, runs the word with the execution token xt with their address on top of the stack, and gives the memory back when xt ends, whether it returns or throws.
            The word takes ( i*x addr -- j*x ).

                : SUM ( addr -- n )  1 OVER !  2 OVER CELL+ !  DUP @ SWAP CELL+ @ + ;
                2 ' SUM ALLOCATE-EXECUTE .  \ 3

            It throws ALLOCATE's ior if it can't reserve the memory.
            It frees the memory as FREE-LATER does in a SCOPE-EXECUTE, so a FREE that fails is reported as SCOPE-EXECUTE reports any release.

            ALLOCATE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ALLOCATE, FREE-LATER, SCOPE-EXECUTE
            """
        ] =
            Scoped("ALLOCATE", Releasing("ALLOCATE-EXECUTE", "FREE")),
    };

    public static Result EndScope(State state, int start, Result result) {
        var later = state.Job.Later;

        while (later.Count > start) {
            var (value, release) = later[^1];
            later.RemoveAt(later.Count - 1);
            state.Stack.Push(value);

            if (release.Call(state) is Error failed) {
                if (result is Ok) {
                    result = failed;
                }
                else {
                    state.Warn($"A release failed after an earlier error: {failed.Chain}", "release");
                }
            }
        }

        return result;
    }

    private static Word Later(Word release) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        state.Job.Later.Add((state.Stack.Pop(), release));

        return Result.Ok;
    });

    private static Word Releasing(string name, string closing, bool status = false) {
        Word? close = null;

        return new(state => {
            close ??= BuiltIn(closing);

            if (close.Action(state) is not Ok and var failed) {
                return failed;
            }

            var stateStack = state.Stack;
            var ior = stateStack.Pop();
            var code = status ? stateStack.Pop() : 0;

            if (ior != 0) {
                stateStack.Push(ior);
                return Dictionary["THROW"].Action(state);
            }

            if (status) {
                state.Job.CommandStatus = code;
            }

            return Result.Ok;
        }) { Name = name };
    }

    private static Word Scoped(string opening, Word release, bool ior = true) {
        Word? open = null;

        return new(state => {
            var stateStack = state.Stack;
            if (stateStack.Count < 1) {
                return Errors.Underflow(1);
            }

            if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                return Errors.Token();
            }

            open ??= BuiltIn(opening);

            if (open.Action(state) is not Ok and var failed) {
                return failed;
            }

            if (ior) {
                var code = stateStack.Pop();

                if (code != 0) {
                    stateStack.Pop();
                    stateStack.Push(code);
                    return Dictionary["THROW"].Action(state);
                }
            }

            var later = state.Job.Later;
            var start = later.Count;

            later.Add((stateStack.Peek(), release));

            return EndScope(state, start, word.Call(state));
        });
    }

    private static Word BuiltIn(string name) =>
        TryGetBuiltIn(name, out var word, out _) ? word : throw new InvalidOperationException($"{name} isn't a built-in word.");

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
}
