using System.Runtime.InteropServices;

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

        ["BOUNDS", """
            ( addr1 u -- addr2 addr1 )

            Turns the start and length of a region of memory into its end and its start, which ?DO takes to visit each address in it.
            addr2 is the address just past the end, addr1 plus u.

                : .LETTERS ( addr u -- )  BOUNDS ?DO  I C@ EMIT SPACE  LOOP ;
                S" fern" .LETTERS  \ f e r n

            For a region of cells, change the count with CELLS first, and step with +LOOP:

                CREATE SCORES 3 , 5 , 8 ,
                : TOTAL ( addr u -- n )  0 -ROT  CELLS BOUNDS ?DO  I @ +  1 CELLS +LOOP ;
                SCORES 3 TOTAL .  \ 16

            BOUNDS is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            OVER + SWAP does the same thing and works in every Forth.

            See also: ?DO, I, CELLS, ?REGION
            """
        ] =
            Require(2, s => (s[1], s[0]) = (s[1] + s[0], s[1])),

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

                state.Stack.Push(address, allocated ? 0 : state.Ior(Errors.Unallocated(size)));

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
            FREE gives -60 for memory that was already given back.
            It gives -60 for data space too, such as PAD.
            It gives -60 for memory from another word as well, such as the string that N>S leaves.

                SCORES FREE .  \ -60

            Memory that holds a task, from EXECUTE-TASK or from CONSTRUCT in memory from ALLOCATE, can be given back once the task's word has finished, and the task is forgotten with it.
            FREE gives -60 while the task is still running, so JOIN it first.
            For a file system from CREATE-ZIP-SYSTEM or CREATE-TAR-SYSTEM, FREE finishes the zip or tar file and leaves the ior of the writes that finish it, and gives the memory back either way.

            See also: ALLOCATE, RESIZE, FREE-LATER, EXECUTE-TASK
            """
        ] =
            Take((state, address) => {
                if (!state.Memory.IsHanded(address) || state.Scheduler.Busy(address)) {
                    state.Stack.Push(state.Ior(Unhanded(state, -60, address)));
                    return Result.Ok;
                }

                if (state.Memory.TryGetHandle<Channel>(address, out var channel) && channel.Listening) {
                    state.Scheduler.Ignore(channel);
                }

                var ior = 0L;
                Error? stopped = null;

                if (state.Memory.TryGetHandle<WritingSystem>(address, out var writing)) {
                    try {
                        ior = writing.Finish();
                    }
                    catch (Interruption interruption) {
                        stopped = interruption.Error;
                    }
                }

                state.Scheduler.ForgetBlock(address);

                var freed = state.Memory.TryFree(address);

                if (stopped is not null) {
                    return stopped;
                }

                state.Stack.Push(freed ? ior : state.Ior(Unhanded(state, -60, address)));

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
                    stateStack.Push(
                        address,
                        state.Ior(
                            size is < 0 or > Memory.Limit
                            ? new Error(-61, Errors.Unallocated(size).Reason)
                            : Unhanded(state, -61, address)
                        )
                    );
                }

                return Result.Ok;
            }),

        ["SAVE-MEM", """
            ( addr1 u -- addr2 u )

            Copies the string into new memory, as ALLOCATE reserves it, so that it lasts after the words that come next, which a short-lived string doesn't.

                : SAME-HASH? ( addr1 u1 addr2 u2 -- flag )  2SWAP SHA256 SAVE-MEM  OVER FREE-LATER DROP  2SWAP SHA256 STR= ;
                S" one" S" one" SAME-HASH? .  \ -1

            It throws exception -59 if there isn't enough memory.

            SAVE-MEM is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ALLOCATE, FREE, FREE-LATER, MOVE, $!
            """,
            Lifetime.Caller("The copy", "FREE")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.Memory.TryHand(length, out var copy)) {
                    return Errors.Unallocated(length);
                }

                state.Memory.Span(address, length).CopyTo(state.Memory.Span(copy, length));
                stateStack.Push(copy, length);

                return Result.Ok;
            }),

        ["SCOPE-EXECUTE", """
            ( i*x xt -- j*x )

            Runs the word with the execution token xt, and when it ends, whether it returns or throws, runs what EXECUTE-LATER, FREE-LATER, CLOSE-LATER and DELETE-LATER registered while it ran, newest first, as Go's defer does at the end of a function.
            So a word can arrange to close what it opens right where it opens it, and it's closed even when something after that throws.

                : RELEASED ( n -- )  ." released " . ;
                : WORK ( -- )  1 ['] RELEASED EXECUTE-LATER DROP  2 ['] RELEASED EXECUTE-LATER DROP  ." working " ;
                ' WORK SCOPE-EXECUTE  \ working released 2 released 1

            The releases run when xt throws too, and then the error goes on to the CATCH around it:

                : FAIL ( -- )  3 ['] RELEASED EXECUTE-LATER DROP  100 THROW ;
                ' FAIL ' SCOPE-EXECUTE CATCH .  \ released 3 100

            The releases run when a TIMEOUT-EXECUTE's time is up too, with the limit lifted until they finish, so one that loops, waits or calls C to close something closes it.

            If a release throws, the other releases still run, and then SCOPE-EXECUTE throws the first release's error and prints any other's as a warning.
            If xt threw as well, SCOPE-EXECUTE throws xt's error, which says what went wrong first, and prints each release's as a warning.

            Scopes nest, and each task has its own.
            A task's whole word is a scope too, so what it registers outside SCOPE-EXECUTE is released when the task ends.
            In the main task, what's registered outside SCOPE-EXECUTE is released when the program ends.
            HAND-OVER moves something registered here to the scope around this one, GIVE moves it to another task, and DISMISS cancels it.

            SCOPE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EXECUTE-LATER, FREE-LATER, CLOSE-LATER, HAND-OVER, CATCH, OPEN-FILE-EXECUTE, ALLOCATE-EXECUTE
            """
        ] =
            Resolving((state, word) => {
                var depth = OpenScope(state.Job);

                return EndScope(state, depth, word.Call(state));
            }),

        ["EXECUTE-LATER", """
            ( x xt -- reg )

            Registers the word with the execution token xt to run with x on the stack when the scope around it ends, so the word takes ( x -- ).
            It leaves the registration, a number that HAND-OVER, GIVE and DISMISS take, which a word with no use for it drops.

                : CLOSED ( n -- )  ." closed " . ;
                : WORK ( -- )  7 ['] CLOSED EXECUTE-LATER DROP  ." working " ;
                ' WORK SCOPE-EXECUTE  \ working closed 7

            The scope is the nearest SCOPE-EXECUTE, or a task's whole word, or in the main task, the whole program, whose releases run when it ends, when BYE runs, or when you leave the prompt.
            The word runs whether the scope returns or throws, and the newest one registered runs first.
            FREE-LATER and CLOSE-LATER register the two releases that programs need most.

            EXECUTE-LATER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCOPE-EXECUTE, FREE-LATER, CLOSE-LATER, HAND-OVER, GIVE, DISMISS
            """,
            Lifetime.Registered("runs the word")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (word is Forgotten forgotten) {
                    return forgotten.Fail();
                }

                stateStack.Push(Register(state, stateStack.Pop(), word));

                return Result.Ok;
            }),

        ["FREE-LATER", """
            ( addr -- reg )

            Gives back the memory at addr with FREE when the scope around it ends, and throws FREE's ior if it isn't 0, as EXECUTE-LATER with FREE THROW would.
            It leaves the registration, which HAND-OVER, GIVE and DISMISS take, and which a word with no use for it drops.

                : SQUARES ( n -- )  DUP ALLOCATE THROW  DUP FREE-LATER DROP  SWAP 0 DO  I I * OVER I CELLS + !  LOOP  3 CELLS + @ . ;
                10 ' SQUARES SCOPE-EXECUTE  \ 9

            The memory has to come from ALLOCATE or from a word that says to give it back with FREE.
            It isn't checked until the scope ends, so memory that FREE refuses makes the scope throw -60 then.
            To give it back sooner with FREE, DISMISS the registration first, so that the scope doesn't give it back a second time.

            FREE-LATER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FREE, SCOPE-EXECUTE, EXECUTE-LATER, HAND-OVER, DISMISS, ALLOCATE-EXECUTE
            """,
            Lifetime.Registered("gives the memory back")
        ] =
            Later(Releasing("FREE-LATER", "FREE")),

        ["CLOSE-LATER", """
            ( fileid -- reg )

            Closes the file with CLOSE-FILE when the scope around it ends, and throws CLOSE-FILE's ior if it isn't 0, as EXECUTE-LATER with CLOSE-FILE THROW would.
            It leaves the registration, which HAND-OVER, GIVE and DISMISS take, and which a word with no use for it drops.

                S" Hello" S" later.txt" SPIT-FILE
                : FIRST-LINE ( -- )  S" later.txt" R/O OPEN-FILE THROW  DUP CLOSE-LATER DROP  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
                ' FIRST-LINE SCOPE-EXECUTE  \ Hello

            It takes any file id that CLOSE-FILE closes, such as one from OPEN-PIPE, S>FILE or a socket.
            It closes the file after a TIMEOUT-EXECUTE's time is up as well, since releases run with the limit lifted.

            CLOSE-LATER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-FILE, SCOPE-EXECUTE, EXECUTE-LATER, HAND-OVER, OPEN-FILE-EXECUTE
            """,
            Lifetime.Registered("closes the file")
        ] =
            Later(Releasing("CLOSE-LATER", "CLOSE-FILE")),

        ["DELETE-LATER", """
            ( addr u -- reg )

            Deletes the file or folder with the name in the string when the scope around it ends, a folder with everything in it, as DELETE-TREE does, and throws DELETE-FILE's or DELETE-TREE's ior if it can't.
            It leaves the registration, which HAND-OVER, GIVE and DISMISS take, and which a word with no use for it drops.

                : DRAFT ( -- )  S" draft.txt" DELETE-LATER DROP  S" Half done" S" draft.txt" SPIT-FILE ;
                ' DRAFT SCOPE-EXECUTE
                S" draft.txt" FILE-EXISTS? .  \ 0

            It's for a temporary file or folder that outlives the word that made it, such as one from TEMP-FILE that a word returns to its caller with HAND-OVER, or gives to another task with GIVE.
            TEMP-FILE-EXECUTE and TEMP-DIR-EXECUTE are simpler when one word uses the file from start to finish.
            If there's nothing with the name when the scope ends, it does nothing, so a word can rename the file into place, as REPLACE-FILE does, and leave the scope nothing to delete.
            It reads the name as it registers it, so changing the current folder with SET-DIR doesn't change what it deletes, and under FILE-SYSTEM-EXECUTE it deletes from that file system even after FILE-SYSTEM-EXECUTE ends.
            There's no getting the files back, so check the name first.
            A program stopped by SIGKILL never deletes them, since nothing runs then.

            DELETE-LATER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-FILE, TEMP-FILE-EXECUTE, SCOPE-EXECUTE, HAND-OVER, GIVE, DELETE-TREE
            """,
            Lifetime.Registered("deletes it")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                var name = ReadText(state, address, length).ToString();

                if (name.Length == 0 || name.Contains('\0')) {
                    return Errors.Argument("Requires the name of a file or folder.");
                }

                var system = state.FileSystem;

                stateStack.Push(Register(state, 0, Deleting("DELETE-LATER", system, system is not DiskSystem ? name : WorkingFolder.TryFull(name, out var full) ? full : null)));

                return Result.Ok;
            }),

        ["HAND-OVER", """
            ( reg -- )

            Gives the registration to the scope around the current one, so a word can open something in a scope of its own, to have it released if the word throws, and still return it.
            The registration moves when the current scope returns, and if the scope throws instead, it's released there with the rest.

                : OPEN-NOTES ( -- fileid )  S" notes.txt" W/O CREATE-FILE THROW  DUP CLOSE-LATER HAND-OVER  S" Notes" 2 PICK WRITE-LINE THROW ;
                : NOTE-TWICE ( -- )  ['] OPEN-NOTES SCOPE-EXECUTE  S" More" ROT WRITE-LINE THROW ;
                ' NOTE-TWICE SCOPE-EXECUTE
                S" notes.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW
                \ Notes
                \ More

            What's handed over keeps its place among the scope's other releases, so the newest still runs first.
            Something wrapped in something else, such as a text layer over a file, takes a HAND-OVER for each, and both move or neither does.

            It throws exception -300 if the registration was already released or dismissed.
            It throws -301 if the registration isn't from the current scope, such as one from a scope around it or another task's, or if no scope encloses the current one, as at the top of a task's word or the program.

            HAND-OVER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCOPE-EXECUTE, GIVE, DISMISS, EXECUTE-LATER
            """
        ] =
            Take((state, reg) => {
                var job = state.Job;
                var later = job.Later;
                var start = Start(job);

                for (var i = later.Count - 1; i >= 0; i--) {
                    if (later[i] is not { Release: not null } entry || entry.Id != reg) {
                        continue;
                    }

                    if (i < start) {
                        return new Error(Errors.NotRegistered, $"Registration {reg} is from a scope around this one, so only that scope can hand it over.");
                    }

                    if (job.Scopes.Count == 0) {
                        return new Error(Errors.NotRegistered, $"No scope encloses this one, so there's nowhere to hand registration {reg} over to.");
                    }

                    if (entry.Handed) {
                        return new Error(Errors.NotRegistered, $"Registration {reg} is already handed over.");
                    }

                    CollectionsMarshal.AsSpan(later)[i].Handed = true;

                    return Result.Ok;
                }

                return job.Given.Exists(entry => entry.Id == reg)
                    ? new Error(Errors.NotRegistered, $"Registration {reg} was given to this task, so it's released when the task ends.")
                    : Unregistered(state, reg);
            }),

        ["DISMISS", """
            ( reg -- )

            Cancels the registration, so that its release never runs, for something the program gives back itself or keeps for good.

                : SCORES ( -- addr )  10 ALLOCATE THROW  DUP FREE-LATER  42 2 PICK !  DISMISS ;
                ' SCORES SCOPE-EXECUTE  DUP @ .  FREE THROW  \ 42

            It takes a registration from any scope of the task, and one that GIVE gave it.

            It throws exception -300 if the registration was already released or dismissed, and -301 if it's another task's or isn't a registration.

            DISMISS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FREE-LATER, HAND-OVER, GIVE, SCOPE-EXECUTE
            """
        ] =
            Take((state, reg) => Take(state, reg) is not null ? Result.Ok : Unregistered(state, reg)),

        ["GIVE", """
            ( reg a-addr -- )

            Moves the registration to the task, which releases it when its word ends, so a program can send something it opened to another task and stop releasing it itself.
            The move happens at once, so the task owns it from then on, whether it returns, throws or is cancelled.

                1 CHANNEL VALUE ORDERS
                : COOK ( -- )  ORDERS RECEIVE DROP  S" soup" ROT TABLE@ DROP . ;
                TASK KITCHEN  KITCHEN CONSTRUCT  ' COOK KITCHEN START-TASK
                : TAKE-ORDER ( -- )  TABLE  DUP FREE-LATER KITCHEN GIVE  3 S" soup" 3 PICK TABLE!  ORDERS SEND ;
                ' TAKE-ORDER SCOPE-EXECUTE  KITCHEN JOIN  \ 3
                ORDERS FREE THROW

            The task can DISMISS the registration, to give the thing back sooner or keep it, or GIVE it on to another task, if it's sent the registration too.
            It takes a registration from any scope of the task that runs it.

            It throws exception -302 if the task hasn't started or has already ended, and then the registration stays where it was, so its scope still releases it.
            It throws -300 if the registration was already released or dismissed, and -301 if it's another task's or isn't a registration.

            GIVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HAND-OVER, DISMISS, SEND, START-TASK
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var address = stateStack.Pop();
                var reg = stateStack.Pop();

                if (!state.Scheduler.TryGet(address, out var task)) {
                    return Errors.Argument("Requires a task made by CONSTRUCT.");
                }

                if (!Holds(state.Job, reg)) {
                    return Unregistered(state, reg);
                }

                if (!task.Running) {
                    return new Error(Errors.NotRunning, $"{task.Name} isn't running, so it can't take registration {reg}.");
                }

                task.Given.Add(Take(state, reg)!.Value with { Handed = false });

                return Result.Ok;
            }),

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
            """,
            Lifetime.Lent("memory", "given back")
        ] =
            Scoped("ALLOCATE", Releasing("ALLOCATE-EXECUTE", "FREE")),
    };

    private static int OpenScope(Job job) {
        job.Scopes.Add(job.Later.Count);

        return job.Scopes.Count - 1;
    }

    private static int Start(Job job) =>
        job.Scopes.Count > 0 ? job.Scopes[^1] : 0;

    private static long Register(State state, long value, Word release) {
        var id = state.Register();

        state.Job.Later.Add(new(id, value, release));

        return id;
    }

    private static bool Holds(Job job, long reg) =>
        job.Later.Exists(entry => entry.Id == reg && entry.Release is not null) || job.Given.Exists(entry => entry.Id == reg);

    private static Registration? Take(State state, long reg) {
        var job = state.Job;
        var later = job.Later;

        for (var i = later.Count - 1; i >= 0; i--) {
            if (later[i] is { Release: not null } entry && entry.Id == reg) {
                if (i == later.Count - 1 && i >= Start(job)) {
                    later.RemoveAt(i);
                }
                else {
                    CollectionsMarshal.AsSpan(later)[i].Release = null;
                }

                return entry;
            }
        }

        var given = job.Given;
        var index = given.FindIndex(entry => entry.Id == reg);

        if (index < 0) {
            return null;
        }

        var taken = given[index];
        given.RemoveAt(index);

        return taken;
    }

    private static Error Unhanded(State state, long code, long address) {
        var memory = state.Memory;

        return state.Scheduler.Busy(address)
            ? new Error(code, "Requires a task that has finished, but this one is still running.")
            : memory.IsHanded(address) && memory.IsHandle(address)
                ? new Error(code, "Requires memory from ALLOCATE, not a handle from a word such as TABLE.")
                : memory.WasFreed(address)
                    ? new Error(code, "Requires memory from ALLOCATE, but this was given back already.")
                    : memory.IsInsideHanded(address)
                        ? new Error(code, "Requires the address that ALLOCATE left, not one inside its memory.")
                        : memory.IsBlock(address) || memory.IsInside(address)
                            ? new Error(code, "Requires memory from ALLOCATE, not memory from another word.")
                            : address >= 0 && address < memory.Cells.Length
                                ? new Error(code, "Requires memory from ALLOCATE, not data space.")
                                : new Error(code, $"Requires memory from ALLOCATE, not {address}.");
    }

    private static Error Unregistered(State state, long reg) {
        if (reg <= 0 || reg > state.Registrations) {
            return new Error(Errors.NotRegistered, $"{reg} isn't a registration.");
        }

        foreach (var job in state.Scheduler.Jobs) {
            if (job != state.Job && Holds(job, reg)) {
                return new Error(Errors.NotRegistered, $"Registration {reg} is {job.Name}'s.");
            }
        }

        return new Error(Errors.Released, $"Registration {reg} was already released or dismissed.");
    }

    public static Result EndScope(State state, int depth, Result result) {
        var job = state.Job;

        return Unwind(state, depth < job.Scopes.Count ? job.Scopes[depth] : job.Later.Count, depth, result, true);
    }

    public static Result EndTask(State state, Result result) {
        result = Unwind(state, 0, 0, result, false);

        var given = state.Job.Given;

        while (given.Count > 0) {
            var entry = given[^1];
            given.RemoveAt(given.Count - 1);
            result = RunRelease(state, entry, result);
        }

        foreach (var offset in state.UserStrings) {
            var variable = state.Job.Address + offset;

            if (state.Memory[variable] is not 0 and var buffer) {
                state.Memory.TryFree(buffer);
                state.Memory[variable] = 0;
            }
        }

        return result;
    }

    public static Result Unwind(State state, int start, int depth, Result result, bool keep) {
        var job = state.Job;
        var later = job.Later;
        List<Registration>? handed = null;

        while (later.Count > start) {
            var entry = later[^1];
            later.RemoveAt(later.Count - 1);

            if (entry.Release is null) {
                continue;
            }

            if (entry.Handed && keep && result is Ok) {
                (handed ??= []).Add(entry with { Handed = false });
                continue;
            }

            result = RunRelease(state, entry, result);
        }

        if (job.Scopes.Count > depth) {
            job.Scopes.RemoveRange(depth, job.Scopes.Count - depth);
        }

        if (handed is null) {
            return result;
        }

        if (result is Ok) {
            for (var i = handed.Count - 1; i >= 0; i--) {
                later.Add(handed[i]);
            }

            return result;
        }

        foreach (var entry in handed) {
            result = RunRelease(state, entry, result);
        }

        return result;
    }

    private static Result RunRelease(State state, Registration entry, Result result) {
        var job = state.Job;
        var unwinding = job.Unwinding;
        var deadline = job.Deadline;
        var clock = job.Clock?.Owner == job ? job.Clock : null;
        var limit = clock?.Limit ?? long.MaxValue;
        Result released;

        state.Stack.Push(entry.Value);
        
        job.Unwinding = result is Error;
        job.Deadline = long.MaxValue;
        clock?.Limit = long.MaxValue;

        try {
            released = entry.Release!.CallHeld(state);
        }
        finally {
            job.Unwinding = unwinding;
            job.Deadline = deadline;
            clock?.Limit = limit;

            if (Scheduler.Expired(job)) {
                state.Wake();
            }
        }

        if (released is Error failed) {
            if (result is Ok) {
                return failed;
            }

            state.Warn($"A release failed after an earlier error: {failed.Chain}", "release");
        }

        return result;
    }

    private static Word Later(Word release) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        state.Stack.Push(Register(state, state.Stack.Pop(), release));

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

            var depth = OpenScope(state.Job);

            Register(state, stateStack.Peek(), release);

            return EndScope(state, depth, word.Call(state));
        });
    }

    private static Result Lending(State state, string name, string path, Word word) {
        var memory = state.Memory;
        var address = memory.Allocate(path.Length);
        var length = memory.Store(address, path);
        var depth = OpenScope(state.Job);

        Register(state, address, Deleting(name, state.Disk, path));
        state.Stack.Push(address, length);

        return EndScope(state, depth, word.Call(state));
    }

    private static Word Deleting(string name, FileSystem system, string? path) => new(state => {
        var address = state.Stack.Pop();

        if (address != 0) {
            state.Memory.TryFree(address);
        }

        return path is not null && TemporaryFiles.Delete(system, path) is { } error ? error : Result.Ok;
    }) { Name = name };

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
