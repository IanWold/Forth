using System.Numerics;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet CollectionWords() => new("Collections") {
        ["sort", """
            ( addr u xt -- )

            Sorts the u cells starting at addr.
            The word with the execution token xt compares two of them: it takes ( x1 x2 -- flag ), and leaves true if x1 goes before x2.

                CREATE NUMBERS  5 , 3 , 9 , 1 , 7 ,
                : .NUMBERS ( -- )  5 0 DO  NUMBERS I CELLS + ?  LOOP ;
                NUMBERS 5 ' < SORT  .NUMBERS  \ 1 3 5 7 9
                NUMBERS 5 ' > SORT  .NUMBERS  \ 9 7 5 3 1

            When neither of two cells goes before the other, they stay in the order they were in, so you can sort by one thing and then by another.
            This sorts by distance from 0, and leaves -2 after 2 because it was after it before:

                CREATE OFFSETS  -3 , 2 , 3 , -2 , 1 ,
                : NEARER? ( n1 n2 -- flag )  ABS SWAP ABS > ;
                OFFSETS 5 ' NEARER? SORT
                : .OFFSETS ( -- )  5 0 DO  OFFSETS I CELLS + ?  LOOP ;
                .OFFSETS  \ 1 2 -2 -3 3

            The cells can hold anything that the word can compare, such as the addresses of strings.
            If the word throws an exception, SORT passes it on and leaves the cells as they were.
            The word mustn't change the cells, and SORT throws exception -9 if it gives them back before SORT is done.

            SORT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: <, U<, COMPARE, CELLS, REVERSE, BINARY-SEARCH, UNIQUE, HEAP-PUSH, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var before)) {
                    return Errors.Token();
                }

                var count = stateStack.Pop();
                var address = stateStack.Pop();

                if (!state.Memory.Contains(address, count)) {
                    return Errors.Range();
                }

                var items = state.Memory.Span(address, (int)count).ToArray();

                if (MergeSort(state, ref items, before, null) is not Ok and var result) {
                    return result;
                }

                if (!state.Memory.Contains(address, count)) {
                    return Gone("sort");
                }

                items.CopyTo(state.Memory.Span(address, items.Length));
                return Result.Ok;
            }),

        ["reverse", """
            ( addr u -- )

            Reverses the order of the u cells starting at addr, so the first one ends up last.

                CREATE COUNTDOWN  1 , 2 , 3 , 4 , 5 ,
                COUNTDOWN 5 REVERSE
                : .COUNTDOWN ( -- )  5 0 DO  COUNTDOWN I CELLS + ?  LOOP ;
                .COUNTDOWN  \ 5 4 3 2 1

            It works on a vector's items too, as SORT does.
            A character takes up a cell in Ian's Forth, so it reverses a string as well:

                VARIABLE WORD$
                S" stressed" WORD$ $!
                WORD$ $@ 2DUP REVERSE TYPE  \ desserts

            REVERSE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SORT, SHUFFLE, VECTOR
            """
        ] =
            Region((state, address, length) => state.Memory.Span(address, length).Reverse()),

        ["binary-search", """
            ( addr u1 x xt -- u2 flag )

            Looks for x in the u1 cells starting at addr, which have to be sorted already.
            It leaves the position u2 of x, counting from 0, and true, or the position where x would go and false.
            The word with the execution token xt compares two cells as SORT's does: it takes ( x1 x2 -- flag ), and leaves true if x1 goes before x2.

                CREATE PRIMES  2 , 3 , 5 , 7 , 11 , 13 ,
                PRIMES 6 7 ' < BINARY-SEARCH . .  \ -1 3
                PRIMES 6 8 ' < BINARY-SEARCH . .  \ 0 4

            Each comparison halves the cells left to look through, so it finds x among a million cells with about 20 of them.
            Use the same word that sorted the cells, so cells sorted with ' > need ' > here too.
            If several cells are the same as x, it leaves the position of the first.
            The word mustn't change the cells, and BINARY-SEARCH throws exception -9 if it gives them back before BINARY-SEARCH is done.

            The position where x would go is where INSERT-NTH puts it to keep a vector sorted:

                VECTOR VALUE SCORES
                : ADD-SCORE ( n -- )  DUP >R  SCORES CELL+ SCORES @ R> ['] < BINARY-SEARCH DROP  SCORES INSERT-NTH ;
                70 ADD-SCORE  95 ADD-SCORE  82 ADD-SCORE
                SCORES ' . EACH  \ 70 82 95

            BINARY-SEARCH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SORT, INSERT-NTH, HEAP-PUSH, COMPARE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var before)) {
                    return Errors.Token();
                }

                var item = stateStack.Pop();
                var count = stateStack.Pop();
                var address = stateStack.Pop();
                var memory = state.Memory;

                if (!memory.Contains(address, count)) {
                    return Errors.Range();
                }

                var low = 0L;
                var high = count;
                var moves = memory.Moves;

                while (low < high) {
                    var middle = low + (high - low) / 2;

                    if (Precedes(state, before, memory[address + middle], item, out var earlier) is not Ok and var result) {
                        return result;
                    }

                    if (memory.Moves != moves) {
                        if (!memory.Contains(address, count)) {
                            return Gone("binary-search");
                        }

                        moves = memory.Moves;
                    }

                    if (earlier) {
                        low = middle + 1;
                    }
                    else {
                        high = middle;
                    }
                }

                var later = true;

                if (low < count && Precedes(state, before, item, memory[address + low], out later) is not Ok and var outcome) {
                    return outcome;
                }

                if (memory.Moves != moves && !memory.Contains(address, count)) {
                    return Gone("binary-search");
                }

                stateStack.Push(low, Flag(!later));

                return Result.Ok;
            }),

        ["unique", """
            ( addr u1 xt -- addr u2 )

            Removes each of the u1 cells starting at addr that's the same as the cell before it, moves the rest down, and leaves addr and how many cells are left.
            Two cells are the same if neither goes before the other, as the word with the execution token xt decides: it takes ( x1 x2 -- flag ), as SORT's does, and leaves true if x1 goes before x2.

                CREATE VISITS  3 , 3 , 1 , 3 , 3 ,
                VISITS 5 ' < UNIQUE NIP .  \ 3
                : .VISITS ( -- )  3 0 DO  VISITS I CELLS + ?  LOOP ;
                .VISITS  \ 3 1 3

            Only cells next to each other count, so sorting first leaves one of each:

                CREATE SEEN  3 , 1 , 3 , 2 , 1 ,
                SEEN 5 ' < SORT
                SEEN 5 ' < UNIQUE NIP .  \ 3

            It works on a vector's items too, and storing the number it leaves in the vector's first cell makes the vector that long:

                VECTOR VALUE TAGS
                2 TAGS PUSH  2 TAGS PUSH  5 TAGS PUSH
                TAGS CELL+ TAGS @ ' < UNIQUE NIP TAGS !
                TAGS ' . EACH  \ 2 5

            If the word throws an exception, UNIQUE passes it on and leaves the cells as they were.
            The word mustn't change the cells, and UNIQUE throws exception -9 if it gives them back before UNIQUE is done.

            UNIQUE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SORT, BINARY-SEARCH, REVERSE, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var before)) {
                    return Errors.Token();
                }

                var count = stateStack.Pop();
                var address = stateStack.Pop();
                var memory = state.Memory;

                if (!memory.Contains(address, count)) {
                    return Errors.Range();
                }

                var items = memory.Span(address, (int)count).ToArray();
                var kept = Math.Min(items.Length, 1);

                for (var index = 1; index < items.Length; index++) {
                    if (Precedes(state, before, items[index - 1], items[index], out var earlier) is not Ok and var result) {
                        return result;
                    }

                    var later = false;

                    if (!earlier && Precedes(state, before, items[index], items[index - 1], out later) is not Ok and var outcome) {
                        return outcome;
                    }

                    if (earlier || later) {
                        items[kept++] = items[index];
                    }
                }

                if (!memory.Contains(address, count)) {
                    return Gone("unique");
                }

                items.AsSpan(0, kept).CopyTo(memory.Span(address, kept));
                stateStack.Push(address, kept);

                return Result.Ok;
            }),

        ["vector", """
            ( -- vector )

            Makes an empty vector, a list of cells that grows as you add to it, and leaves its address.
            PUSH adds an item to the end, and POP takes the last one off.

                VECTOR VALUE SCORES
                90 SCORES PUSH  75 SCORES PUSH  82 SCORES PUSH
                SCORES @ .  \ 3
                SCORES POP .  \ 82

            The first cell holds the number of items, and the items follow it, so SCORES @ leaves how many there are and SCORES CELL+ is the address of the first one.
            That means words that work on cells work on a vector's items too, such as SORT:

                SCORES CELL+ SCORES @ ' < SORT
                SCORES ' . EACH  \ 75 90

            Its address stays the same as it grows.

            VECTOR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PUSH, FPUSH, POP, NTH, INSERT-NTH, REMOVE-NTH, EACH, MAP, FILTER, REDUCE, HEAP-PUSH, TABLE, FREE
            """,
            Lifetime.Caller("The vector", "free")
        ] =
            new(state => {
                if (!state.Memory.TryHand(8, out var vector)) {
                    return Errors.NoBlocks();
                }

                state.Stack.Push(vector);

                return Result.Ok;
            }),
        ["vector-execute", """
            ( i*x xt -- j*x )

            Makes a new, empty vector, as VECTOR does, runs the word with the execution token xt with the vector on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x vector -- j*x ).

                : SIZES ( vector -- )  3 OVER PUSH  1 OVER PUSH  ['] . EACH ;
                ' SIZES VECTOR-EXECUTE  \ 3 1

            VECTOR-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: VECTOR, TABLE-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("vector", "freed")
        ] =
            Scoped("vector", Releasing("vector-execute", "free"), ior: false),

        ["push", """
            ( x vector -- )

            Adds x to the end of the vector.

                VECTOR VALUE PRIMES
                2 PRIMES PUSH  3 PRIMES PUSH  5 PRIMES PUSH
                PRIMES ' . EACH  \ 2 3 5

            The vector gets more memory in large steps when it's full, so adding to it many times is still quick, and its address stays the same.
            It can hold up to 16777215 items, and PUSH throws exception -61 after that.
            The vector has to be in memory reserved by ALLOCATE, as the ones from VECTOR, MAP and FILTER are, so that it can grow.

            PUSH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: POP, FPUSH, INSERT-NTH, HEAP-PUSH, VECTOR, NTH
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var vector = stateStack.Pop();

                return PushItem(state, vector, stateStack.Pop());
            }),

        ["fpush", """
            ( vector -- ) ( F: r -- )

            Adds the floating-point number r to the end of the vector.

                VECTOR VALUE PRICES
                9.5E PRICES FPUSH  12.25E PRICES FPUSH
                PRICES CELL+ PRICES @ FSUM F.  \ 21.75

            A floating-point number takes up one cell in Ian's Forth, so the vector holds it as it holds any other item, and F@ reads it back:

                1 PRICES NTH F@ F.  \ 12.25

            That makes a vector of floating-point numbers ready for the words that take them, such as FMEAN, FSORT and PLOT-DATA.
            Like PUSH, it throws exception -61 if the vector already has 16777215 items.

            FPUSH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PUSH, NTH, F@, FMEAN, PLOT-DATA, VECTOR
            """
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (state.Floats.Count < 1) {
                    return Errors.FloatsUnderflow(1);
                }

                if (PushItem(state, state.Stack.Pop(), BitConverter.DoubleToInt64Bits(state.Floats.Peek())) is not Ok and var result) {
                    return result;
                }

                state.Floats.Pop();

                return Result.Ok;
            }),

        ["pop", """
            ( vector -- x )

            Takes the last item off the end of the vector and leaves it.

                VECTOR VALUE PILE
                1 PILE PUSH  2 PILE PUSH
                PILE POP .  \ 2
                PILE POP .  \ 1

            It throws exception -4 if the vector is empty, as DROP does when the stack is.

            POP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PUSH, REMOVE-NTH, HEAP-POP, VECTOR
            """
        ] =
            Take((state, vector) => {
                if (!TryGetVector(state, vector, out var length)) {
                    return NotVector();
                }

                if (length == 0) {
                    return new Error(Errors.StackUnderflow, "Requires a vector with at least 1 item.");
                }

                state.Memory[vector] = length - 1;
                state.Stack.Push(state.Memory[vector + length]);

                return Result.Ok;
            }),

        ["nth", """
            ( n vector -- addr )

            Leaves the address of item n of the vector, counting from 0, so you can read it with @ or change it with !.

                VECTOR VALUE DAYS
                31 DAYS PUSH  28 DAYS PUSH  31 DAYS PUSH
                1 DAYS NTH @ .  \ 28
                29 1 DAYS NTH !
                1 DAYS NTH @ .  \ 29

            It throws exception -24 if the vector has no item n.

            NTH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PUSH, INSERT-NTH, REMOVE-NTH, VECTOR, @, !
            """,
            Lifetime.Owner("The address", "the vector's", "the vector changes or is freed")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var vector = stateStack.Pop();
                var index = stateStack.Pop();

                if (!TryGetVector(state, vector, out var length)) {
                    return NotVector();
                }

                if ((ulong)index >= (ulong)length) {
                    return NoItem(length);
                }

                stateStack.Push(vector + 1 + index);

                return Result.Ok;
            }),

        ["insert-nth", """
            ( x n vector -- )

            Puts x into the vector as item n, counting from 0, and moves the items from n on up one place to make room.

                VECTOR VALUE LETTERS
                CHAR a LETTERS PUSH  CHAR c LETTERS PUSH
                CHAR b 1 LETTERS INSERT-NTH
                LETTERS ' EMIT EACH  \ abc

            n can be anything from 0, which puts x first, to the number of items, which puts it last as PUSH does.
            It throws exception -24 for any other n.
            Moving the items takes longer the more of them there are after n, so PUSH is quicker for adding to the end.
            The vector has to be in memory reserved by ALLOCATE, as PUSH needs, so that it can grow.

            INSERT-NTH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: REMOVE-NTH, NTH, PUSH, BINARY-SEARCH, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var vector = stateStack.Pop();
                var index = stateStack.Pop();
                var item = stateStack.Pop();

                if (!TryGetVector(state, vector, out var length)) {
                    return NotVector();
                }

                if ((ulong)index > (ulong)length) {
                    return Errors.Argument($"Requires an index from 0 to {length}.");
                }

                if (PushItem(state, vector, item) is not Ok and var result) {
                    return result;
                }

                var items = state.Memory.Span(vector + 1 + index, (int)(length + 1 - index));
                items[..^1].CopyTo(items[1..]);
                items[0] = item;

                return Result.Ok;
            }),

        ["remove-nth", """
            ( n vector -- x )

            Takes item n, counting from 0, out of the vector and leaves it, and moves the items after it down one place.

                VECTOR VALUE LINE
                10 LINE PUSH  20 LINE PUSH  30 LINE PUSH
                0 LINE REMOVE-NTH .  \ 10
                LINE ' . EACH  \ 20 30

            Taking item 0 each time like that makes a queue, where PUSH adds to the back and REMOVE-NTH takes from the front.
            It throws exception -24 if the vector has no item n, as NTH does.

            REMOVE-NTH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: INSERT-NTH, POP, NTH, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var vector = stateStack.Pop();
                var index = stateStack.Pop();

                if (!TryGetVector(state, vector, out var length)) {
                    return NotVector();
                }

                if ((ulong)index >= (ulong)length) {
                    return NoItem(length);
                }

                var items = state.Memory.Span(vector + 1 + index, (int)(length - index));
                
                stateStack.Push(items[0]);
                items[1..].CopyTo(items);
                
                state.Memory[vector] = length - 1;

                return Result.Ok;
            }),

        ["each", """
            ( vector xt -- )

            Runs the word with the execution token xt on each item of the vector, from the first to the last.
            The word takes ( x -- ).

                VECTOR VALUE SIZES
                3 SIZES PUSH  1 SIZES PUSH  4 SIZES PUSH
                SIZES ' . EACH  \ 3 1 4

            The word can also use what's under the vector on the stack, so this adds up the items:

                0 SIZES ' + EACH .  \ 8

            The word mustn't change the vector, since EACH reads each item from the vector itself when it gets to it.
            EACH throws exception -21 if the vector gains or loses items, or is given back, before EACH is done.
            If the word stores over an item that EACH hasn't reached yet, EACH may give it the old value or the new one.
            To change a vector as you go through it, collect the changes and make them afterwards, or make a new vector with MAP or FILTER.

            A vector made with CREATE works too:

                CREATE PRIMES  4 , 2 , 3 , 5 , 7 ,
                PRIMES ' . EACH  \ 2 3 5 7

            EACH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAP, FILTER, REDUCE, ANY?, FIND-NTH, COUNT-IF, VECTOR, EACH-KEY
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var memory = state.Memory;

                if (!Walk.TryStart(memory, stateStack.Pop(), out var walk)) {
                    return NotVector();
                }

                for (var index = 0L; index < walk.Length; index++) {
                    stateStack.Push(walk.Item(memory, index));

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }

                    if (!walk.Unchanged(memory)) {
                        return Changed("vector", "each");
                    }
                }

                return Result.Ok;
            }),

        ["map", """
            ( vector1 xt -- vector2 )

            Makes a new vector of the results of running the word with the execution token xt on each item of vector1.
            The word takes ( x -- y ).

                VECTOR VALUE PRICES
                10 PRICES PUSH  25 PRICES PUSH
                : DOUBLE ( n -- n2 )  2* ;
                PRICES ' DOUBLE MAP VALUE DOUBLED
                DOUBLED ' . EACH  \ 20 50

            vector1 stays as it was.
            The word mustn't change vector1, as EACH's mustn't: MAP throws exception -21 if vector1 gains or loses items, or is given back, before MAP is done.
            If the word throws an exception, or MAP throws -21, MAP gives back the new vector's memory before passing the exception on.

            MAP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH, FILTER, REDUCE, VECTOR
            """,
            Lifetime.Caller("The new vector", "free")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var transform)) {
                    return Errors.Token();
                }

                var memory = state.Memory;

                if (!Walk.TryStart(memory, stateStack.Pop(), out var walk)) {
                    return NotVector();
                }

                if (!memory.TryAllocate(Math.Max(8, 1 + walk.Length), out var mapped)) {
                    return Errors.Unallocated(Math.Max(8, 1 + walk.Length));
                }

                for (var index = 0L; index < walk.Length; index++) {
                    stateStack.Push(walk.Item(memory, index));

                    var result = transform.Call(state);

                    if (result is Ok && stateStack.Count < 1) {
                        result = Errors.Underflow(1);
                    }

                    if (result is Ok && !walk.Unchanged(memory)) {
                        result = Changed("vector", "map");
                    }

                    if (result is not Ok) {
                        memory.TryFree(mapped);
                        return result;
                    }

                    memory[mapped + 1 + index] = stateStack.Pop();
                }

                memory[mapped] = walk.Length;
                memory.Hand(mapped);
                stateStack.Push(mapped);

                return Result.Ok;
            }),

        ["filter", """
            ( vector1 xt -- vector2 )

            Makes a new vector of the items of vector1 that the word with the execution token xt picks, in the same order.
            The word takes ( x -- flag ), and leaves true for the items to keep.

                VECTOR VALUE AGES
                12 AGES PUSH  34 AGES PUSH  17 AGES PUSH  56 AGES PUSH
                : ADULT? ( n -- flag )  17 > ;
                AGES ' ADULT? FILTER VALUE ADULTS
                ADULTS ' . EACH  \ 34 56

            vector1 stays as it was.
            The word mustn't change vector1, as EACH's mustn't: FILTER throws exception -21 if vector1 gains or loses items, or is given back, before FILTER is done.
            If the word throws an exception, or FILTER throws -21, FILTER gives back the new vector's memory before passing the exception on.

            FILTER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAP, EACH, REDUCE, COUNT-IF, GROUP-BY, VECTOR
            """,
            Lifetime.Caller("The new vector", "free")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var keep)) {
                    return Errors.Token();
                }

                var memory = state.Memory;

                if (!Walk.TryStart(memory, stateStack.Pop(), out var walk)) {
                    return NotVector();
                }

                if (!memory.TryAllocate(Math.Max(8, 1 + walk.Length), out var kept)) {
                    return Errors.Unallocated(Math.Max(8, 1 + walk.Length));
                }

                var count = 0L;

                for (var index = 0L; index < walk.Length; index++) {
                    var item = walk.Item(memory, index);
                    stateStack.Push(item);

                    var result = keep.Call(state);

                    if (result is Ok && stateStack.Count < 1) {
                        result = Errors.Underflow(1);
                    }

                    if (result is Ok && !walk.Unchanged(memory)) {
                        result = Changed("vector", "filter");
                    }

                    if (result is not Ok) {
                        memory.TryFree(kept);
                        return result;
                    }

                    if (stateStack.Pop() != 0) {
                        memory[kept + 1 + count++] = item;
                    }
                }

                memory[kept] = count;
                
                memory.TryResize(kept, Math.Max(8, 1 + count));
                memory.Hand(kept);
                stateStack.Push(kept);

                return Result.Ok;
            }),

        ["reduce", """
            ( x1 vector xt -- x2 )

            Combines the items of the vector into one value, starting from x1.
            The word with the execution token xt takes ( x1 x -- x2 ): the result so far and the next item, and it leaves the new result.

                VECTOR VALUE SCORES
                3 SCORES PUSH  9 SCORES PUSH  4 SCORES PUSH
                0 SCORES ' + REDUCE .  \ 16
                0 SCORES ' MAX REDUCE .  \ 9

            It leaves x1 if the vector is empty.
            The word mustn't change the vector, as EACH's mustn't: REDUCE throws exception -21 if the vector gains or loses items, or is given back, before REDUCE is done.

            REDUCE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH, MAP, FILTER, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var combine)) {
                    return Errors.Token();
                }

                var memory = state.Memory;

                if (!Walk.TryStart(memory, stateStack.Pop(), out var walk)) {
                    return NotVector();
                }

                for (var index = 0L; index < walk.Length; index++) {
                    stateStack.Push(walk.Item(memory, index));

                    if (combine.Call(state) is not Ok and var result) {
                        return result;
                    }

                    if (!walk.Unchanged(memory)) {
                        return Changed("vector", "reduce");
                    }
                }

                return Result.Ok;
            }),

        ["any?", """
            ( vector xt -- flag )

            Leaves true if the word with the execution token xt leaves true for any item of the vector, and false if it leaves false for them all.
            The word takes ( x -- flag ), and ANY? stops at the first item it leaves true for.

                VECTOR VALUE READINGS
                12 READINGS PUSH  -3 READINGS PUSH  7 READINGS PUSH
                READINGS ' 0< ANY? .  \ -1
                READINGS ' 0= ANY? .  \ 0

            An empty vector leaves false, since it has no item to leave true for.
            The word can use what's under the vector on the stack, as EACH's can.
            It mustn't change the vector: ANY? throws exception -21 if the vector gains or loses items, or is given back, before ANY? is done.

            ANY? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ALL?, FIND-NTH, COUNT-IF, FILTER, EACH
            """
        ] =
            new(state => {
                if (Seek(state, "any?", true, out _, out var found) is not Ok and var result) {
                    return result;
                }

                state.Stack.Push(Flag(found));

                return Result.Ok;
            }),

        ["all?", """
            ( vector xt -- flag )

            Leaves true if the word with the execution token xt leaves true for every item of the vector, and false if it leaves false for any of them.
            The word takes ( x -- flag ), and ALL? stops at the first item it leaves false for.

                VECTOR VALUE READINGS
                12 READINGS PUSH  -3 READINGS PUSH  7 READINGS PUSH
                READINGS ' 0> ALL? .  \ 0
                : SENSIBLE? ( n -- flag )  -40 60 WITHIN ;
                READINGS ' SENSIBLE? ALL? .  \ -1

            An empty vector leaves true, since none of its items leaves false.
            The word can use what's under the vector on the stack, as EACH's can.
            It mustn't change the vector: ALL? throws exception -21 if the vector gains or loses items, or is given back, before ALL? is done.

            ALL? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ANY?, FIND-NTH, COUNT-IF, FILTER, EACH
            """
        ] =
            new(state => {
                if (Seek(state, "all?", false, out _, out var found) is not Ok and var result) {
                    return result;
                }

                state.Stack.Push(Flag(!found));

                return Result.Ok;
            }),

        ["find-nth", """
            ( vector xt -- u flag )

            Leaves the position of the first item of the vector that the word with the execution token xt leaves true for, and true, or the number of items and false if it leaves false for them all.
            The word takes ( x -- flag ), and FIND-NTH stops at the item it finds.

                VECTOR VALUE READINGS
                12 READINGS PUSH  -3 READINGS PUSH  7 READINGS PUSH
                READINGS ' 0< FIND-NTH . .  \ -1 1
                READINGS ' 0= FIND-NTH . .  \ 0 3

            The position counts from 0, as NTH's does, so NTH and REMOVE-NTH can use it.
            When nothing is found, the number of items is where INSERT-NTH would add one at the end, as BINARY-SEARCH leaves where x would go.

            The word can use what's under the vector on the stack, as EACH's can, so this finds the first reading above a limit:

                : ABOVE? ( n x -- n flag )  OVER > ;
                10 READINGS ' ABOVE? FIND-NTH . . DROP  \ -1 0

            The word mustn't change the vector: FIND-NTH throws exception -21 if the vector gains or loses items, or is given back, before FIND-NTH is done.

            FIND-NTH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NTH, REMOVE-NTH, ANY?, COUNT-IF, BINARY-SEARCH
            """
        ] =
            new(state => {
                if (Seek(state, "find-nth", true, out var index, out var found) is not Ok and var result) {
                    return result;
                }

                state.Stack.Push(index, Flag(found));

                return Result.Ok;
            }),

        ["count-if", """
            ( vector xt -- u )

            Leaves how many items of the vector the word with the execution token xt leaves true for.
            The word takes ( x -- flag ).

                VECTOR VALUE READINGS
                12 READINGS PUSH  -3 READINGS PUSH  7 READINGS PUSH
                READINGS ' 0> COUNT-IF .  \ 2

            It goes through every item, and leaves 0 for an empty vector.
            The word can use what's under the vector on the stack, as EACH's can.
            It mustn't change the vector: COUNT-IF throws exception -21 if the vector gains or loses items, or is given back, before COUNT-IF is done.

            COUNT-IF isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ANY?, FIND-NTH, FILTER, EACH
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var pick)) {
                    return Errors.Token();
                }

                if (!Walk.TryStart(state.Memory, stateStack.Pop(), out var walk)) {
                    return NotVector();
                }

                var count = 0L;

                for (var index = 0L; index < walk.Length; index++) {
                    if (Picks(state, pick, ref walk, index, "count-if", out var picked) is not Ok and var result) {
                        return result;
                    }

                    if (picked) {
                        count++;
                    }
                }

                stateStack.Push(count);

                return Result.Ok;
            }),

        ["group-by", """
            ( vector xt -- table )

            Makes a table with a vector under each key, holding the items of the vector that the word with the execution token xt gave that key.
            The word takes ( x -- addr u ), leaving the key for the item.

                VECTOR VALUE READINGS
                12 READINGS PUSH  -3 READINGS PUSH  7 READINGS PUSH
                : SIDE ( n -- addr u )  0< IF  S" below"  ELSE  S" above"  THEN ;
                READINGS ' SIDE GROUP-BY VALUE SIDES
                S" above" SIDES TABLE@ DROP ' . EACH  \ 12 7
                S" below" SIDES TABLE@ DROP ' . EACH  \ -3

            The keys are in the order they were first given, and each vector keeps its items in the order they were in.
            GROUP-BY copies each key as soon as the word leaves it, so the key can be in memory that the word uses again, such as the string N>S leaves.

            Each vector in the table is yours too: give the vectors back as EACH-KEY goes through the table, and then the table.

                : FREE-GROUP ( addr u vector -- )  NIP NIP FREE THROW ;
                SIDES ' FREE-GROUP EACH-KEY  SIDES FREE THROW

            Giving back a vector that's stored in the table doesn't change the table, so EACH-KEY lets its word do it.
            If the word throws an exception, GROUP-BY gives back the table and its vectors, and passes the exception on.
            The word mustn't change the vector: GROUP-BY throws exception -21 if the vector gains or loses items, or is given back, before GROUP-BY is done.

            GROUP-BY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE, EACH-KEY, FILTER, VECTOR, FREE
            """,
            Lifetime.Caller("The table", "free")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var group)) {
                    return Errors.Token();
                }

                var memory = state.Memory;

                if (!Walk.TryStart(memory, stateStack.Pop(), out var walk)) {
                    return NotVector();
                }

                var table = new Table();
                List<long> made = [];

                for (var index = 0L; index < walk.Length; index++) {
                    var item = walk.Item(memory, index);
                    stateStack.Push(item);

                    var result = group.Call(state);

                    if (result is Ok && stateStack.Count < 2) {
                        result = Errors.Underflow(2);
                    }

                    if (result is Ok && !walk.Unchanged(memory)) {
                        result = Changed("vector", "group-by");
                    }

                    if (result is Ok) {
                        if (!TryPopRegion(state, out var address, out var length)) {
                            result = Errors.Range();
                        }
                        else {
                            var key = ReadText(state, address, length);

                            if (!table.TryGetValue(key, out var vector)) {
                                if (memory.TryHand(8, out vector)) {
                                    made.Add(vector);
                                    table.Set(key, vector);
                                }
                                else {
                                    result = Errors.NoBlocks();
                                }
                            }

                            if (result is Ok) {
                                result = PushItem(state, vector, item);
                            }
                        }
                    }

                    if (result is not Ok) {
                        made.Reverse();

                        foreach (var vector in made) {
                            memory.TryFree(vector);
                        }

                        return result;
                    }
                }

                stateStack.Push(memory.Hand(table));

                return Result.Ok;
            }),

        ["heap-push", """
            ( x vector xt -- )

            Adds x to the heap in the vector.
            A heap keeps its items in an order that lets HEAP-POP find the first one quickly, which makes it a priority queue.
            The word with the execution token xt compares two items as SORT's does: it takes ( x1 x2 -- flag ), and leaves true if x1 goes before x2.

                VECTOR VALUE TODO
                3 TODO ' < HEAP-PUSH  1 TODO ' < HEAP-PUSH  2 TODO ' < HEAP-PUSH
                TODO ' < HEAP-POP .  \ 1
                TODO ' < HEAP-POP .  \ 2

            Adding an item compares it with only a few of the others, about 20 in a million, so it stays quick however big the heap gets.
            Use the same word every time, and the same one for HEAP-POP: with ' < the smallest item comes first, and with ' > the largest.

            The heap is an ordinary vector, so TODO @ leaves how many items it has, and TODO CELL+ @ is the one HEAP-POP would take next.
            EACH goes through the items in the heap's order, which only puts the first one in its place.
            The vector has to be in memory reserved by ALLOCATE, as PUSH needs, so that it can grow.
            If the word throws an exception, HEAP-PUSH passes it on and leaves the vector as it was.
            The word mustn't change the vector, and HEAP-PUSH throws exception -21 if it gains or loses items, or is given back, before HEAP-PUSH is done.

            HEAP-PUSH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HEAP-POP, PUSH, SORT, BINARY-SEARCH, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var before)) {
                    return Errors.Token();
                }

                var vector = stateStack.Pop();
                var item = stateStack.Pop();

                if (PushItem(state, vector, item) is not Ok and var pushed) {
                    return pushed;
                }

                var memory = state.Memory;
                Walk.TryStart(memory, vector, out var walk);
                var length = walk.Length;
                var index = length;

                while (index > 1) {
                    var result = Precedes(state, before, item, memory[vector + index / 2], out var earlier);

                    if (!walk.Unchanged(memory)) {
                        return result is Ok ? Changed("vector", "heap-push") : result;
                    }

                    if (result is not Ok) {
                        memory[vector] = length - 1;
                        return result;
                    }

                    if (!earlier) {
                        break;
                    }

                    index /= 2;
                }

                for (var slot = length; slot > index; slot /= 2) {
                    memory[vector + slot] = memory[vector + slot / 2];
                }

                memory[vector + index] = item;

                return Result.Ok;
            }),

        ["heap-pop", """
            ( vector xt -- x )

            Takes the first item off the heap in the vector and leaves it: the one that SORT with the same word would put first.
            The word with the execution token xt compares two items as SORT's does, and has to be the one that HEAP-PUSH used.

                VECTOR VALUE QUEUE
                : ADD ( n -- )  QUEUE ['] < HEAP-PUSH ;
                5 ADD  3 ADD  8 ADD  1 ADD
                QUEUE ' < HEAP-POP .  \ 1

            The items left are still a heap, so taking them all off leaves them in order:

                : DRAIN ( -- )  BEGIN  QUEUE @  WHILE  QUEUE ['] < HEAP-POP .  REPEAT ;
                DRAIN  \ 3 5 8

            When two items tie, either can come first, so unlike SORT it doesn't keep them in the order they were added.
            It throws exception -4 if the vector is empty, as POP does.
            If the word throws an exception, HEAP-POP passes it on and leaves the vector as it was.
            The word mustn't change the vector, and HEAP-POP throws exception -21 if it gains or loses items, or is given back, before HEAP-POP is done.

            HEAP-POP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HEAP-PUSH, POP, SORT, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var before)) {
                    return Errors.Token();
                }

                var vector = stateStack.Pop();
                var memory = state.Memory;

                if (!Walk.TryStart(memory, vector, out var walk)) {
                    return NotVector();
                }

                var length = walk.Length;

                if (length == 0) {
                    return new Error(Errors.StackUnderflow, "Requires a vector with at least 1 item.");
                }

                var last = memory[vector + length];
                var index = 1L;

                while (2 * index < length) {
                    var child = 2 * index;

                    if (child + 1 < length) {
                        if (Precedes(state, before, memory[vector + child + 1], memory[vector + child], out var right) is not Ok and var result) {
                            return result;
                        }

                        if (!walk.Unchanged(memory)) {
                            return Changed("vector", "heap-pop");
                        }

                        if (right) {
                            child++;
                        }
                    }

                    if (Precedes(state, before, memory[vector + child], last, out var earlier) is not Ok and var outcome) {
                        return outcome;
                    }

                    if (!walk.Unchanged(memory)) {
                        return Changed("vector", "heap-pop");
                    }

                    if (!earlier) {
                        break;
                    }

                    index = child;
                }

                stateStack.Push(memory[vector + 1]);

                for (var shift = BitOperations.Log2((ulong)index); shift > 0; shift--) {
                    var child = index >> (shift - 1);
                    memory[vector + child / 2] = memory[vector + child];
                }

                memory[vector + index] = last;
                memory[vector] = length - 1;

                return Result.Ok;
            }),

        ["table", """
            ( -- table )

            Makes an empty table, which keeps a value under each string you give it, and leaves its address.

                TABLE VALUE AGES
                36 S" Ada" AGES TABLE!
                85 S" Grace" AGES TABLE!
                S" Grace" AGES TABLE@ DROP .  \ 85

            The strings are called keys.
            The table keeps its own copy of each key, and capitals matter, so Ada and ADA are different keys.
            EACH-KEY goes through them in the order they were first stored.

            SORT-TABLE and SORT-KEYS change that order.
            The address is a handle: the table is kept outside Forth's memory, and only the words that work on tables can use it.
            Giving it back gives back everything in it too.

            TABLE isn't part of the Forth 2012 standard, so other Forths may not have it.
            In Gforth, TABLE makes a word list instead.

            See also: TABLE!, TABLE@, TABLE+!, HAS?, REMOVE, #KEYS, EACH-KEY, SORT-TABLE, COPY-KEYS, VECTOR, FREE
            """,
            Lifetime.Caller("The table", "free")
        ] =
            new(state => {
                state.Stack.Push(state.Memory.Hand(new Table()));

                return Result.Ok;
            }),
        ["table-execute", """
            ( i*x xt -- j*x )

            Makes a new, empty table, as TABLE does, runs the word with the execution token xt with the table on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x table -- j*x ).

                : STOCK ( table -- )  12 S" apples" 3 PICK TABLE!  S" apples" ROT TABLE@ DROP . ;
                ' STOCK TABLE-EXECUTE  \ 12

            TABLE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE, VECTOR-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("table", "freed")
        ] =
            Scoped("table", Releasing("table-execute", "free"), ior: false),

        ["table!", """
            ( x addr u table -- )

            Stores x under the key addr u in the table, in place of what was stored under it before.

                TABLE VALUE COLORS
                $FF0000 S" red" COLORS TABLE!
                S" red" COLORS TABLE@ DROP HEX.  \ $FF0000

            The table keeps its own copy of the key, so the string can change afterwards.
            A key keeps its place in the order EACH-KEY goes through when you store something new under it.

            TABLE! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE@, TABLE+!, TABLE, REMOVE
            """
        ] =
            Keyed(4, (state, table, key) => table.Set(key, state.Stack.Pop())),

        ["table@", """
            ( addr u table -- x flag )

            Leaves what's stored under the key addr u in the table and true, or 0 and false if the table doesn't have that key.

                TABLE VALUE STOCK
                12 S" apples" STOCK TABLE!
                S" apples" STOCK TABLE@ . .  \ -1 12
                S" pears" STOCK TABLE@ . .  \ 0 0

            Because it leaves 0 for a key that isn't there, adding to what's under a key needs no special case for the first time the key turns up.
            TABLE+! does that in one word, which is how to count things.

            TABLE@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE!, TABLE+!, HAS?, TABLE, EACH-KEY
            """
        ] =
            Keyed(3, (state, table, key) => {
                var found = table.TryGetValue(key, out var value);
                state.Stack.Push(value, Flag(found));
            }),

        ["table+!", """
            ( n addr u table -- )

            Adds n to what's stored under the key addr u in the table, or stores n if the table doesn't have that key yet.

                TABLE VALUE COUNTS
                : TALLY ( addr u -- )  1 -ROT COUNTS TABLE+! ;
                S" red blue red" BL ' TALLY SPLIT
                S" red" COUNTS TABLE@ DROP .  \ 2
                S" blue" COUNTS TABLE@ DROP .  \ 1

            A new key goes after the others, as it does with TABLE!, and a key that's already there keeps its place.

            TABLE+! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE!, TABLE@, +!, TABLE
            """
        ] =
            Keyed(4, (state, table, key) => {
                table.TryGetValue(key, out var value);
                table.Set(key, value + state.Stack.Pop());
            }),

        ["has?", """
            ( addr u table -- flag )

            Leaves true if the table has the key addr u, or false if it doesn't.

                TABLE VALUE SEEN
                1 S" ada" SEEN TABLE!
                S" ada" SEEN HAS? .  \ -1
                S" bob" SEEN HAS? .  \ 0

            HAS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE@, TABLE!, REMOVE, TABLE
            """
        ] =
            Keyed(3, (state, table, key) => state.Stack.Push(Flag(table.ContainsKey(key)))),

        ["remove", """
            ( addr u table -- )

            Removes the key addr u, and what's stored under it, from the table.
            It does nothing if the table doesn't have that key.

                TABLE VALUE CHORES
                1 S" shop" CHORES TABLE!  2 S" cook" CHORES TABLE!
                S" shop" CHORES REMOVE
                CHORES #KEYS .  \ 1

            REMOVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE!, HAS?, #KEYS, REMOVE-KEYS, TABLE
            """
        ] =
            Keyed(3, (state, table, key) => table.Remove(key)),

        ["#keys", """
            ( table -- u )

            Leaves the number of keys in the table.

                TABLE VALUE AGES
                36 S" Ada" AGES TABLE!  85 S" Grace" AGES TABLE!
                AGES #KEYS .  \ 2

            #KEYS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE, EACH-KEY, REMOVE
            """
        ] =
            Take((state, handle) => {
                if (!state.Memory.TryGetHandle<Table>(handle, out var table)) {
                    return NotTable();
                }

                state.Stack.Push(table.Count);

                return Result.Ok;
            }),

        ["each-key", """
            ( table xt -- )

            Runs the word with the execution token xt on each key in the table and what's stored under it, in the order the keys were first stored, or the order that SORT-TABLE or SORT-KEYS put them in.
            The word takes ( addr u x -- ).

                TABLE VALUE AGES
                36 S" Ada" AGES TABLE!  85 S" Grace" AGES TABLE!
                : .AGE ( addr u n -- )  -ROT TYPE ." : " . ;
                AGES ' .AGE EACH-KEY  \ Ada: 36 Grace: 85

            The word mustn't change the table, since EACH-KEY goes through the table itself rather than a copy of it.
            EACH-KEY throws exception -21 if anything is stored in the table or removed from it, or the table is sorted or given back, before EACH-KEY is done.
            That includes storing under a key the table already has, even though it adds no key.
            To remove keys as you go, collect them in a second table and remove them all afterwards with REMOVE-KEYS:

                TABLE VALUE STOCK  TABLE VALUE EMPTY
                12 S" apples" STOCK TABLE!  0 S" pears" STOCK TABLE!  3 S" plums" STOCK TABLE!
                : ?EMPTY ( addr u n -- )  0= IF  0 -ROT EMPTY TABLE!  ELSE  2DROP  THEN ;
                STOCK ' ?EMPTY EACH-KEY  EMPTY STOCK REMOVE-KEYS
                STOCK #KEYS .  \ 2

            EACH-KEY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE, TABLE@, #KEYS, SORT-TABLE, SORT-KEYS, EACH
            """,
            Lifetime.Owner("The key's string", "EACH-KEY's", "the word finishes, since EACH-KEY uses the same memory for the next key")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var handle = stateStack.Pop();
                var memory = state.Memory;

                if (!memory.TryGetHandle<Table>(handle, out var table)) {
                    return NotTable();
                }

                var version = table.Version;
                var buffer = memory.Allocate(Job.TransientSize);

                try {
                    for (var slot = 0; slot < table.Slots; slot++) {
                        if (!table.TryGetSlot(slot, out var key, out var value)) {
                            continue;
                        }

                        stateStack.Push(buffer, memory.Store(buffer, key), value);

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        if (!Unchanged(memory, handle, table, version)) {
                            return Changed("table", "each-key");
                        }
                    }

                    return Result.Ok;
                }
                finally {
                    memory.TryFree(buffer);
                }
            }),

        ["sort-table", """
            ( table xt -- )

            Puts the keys of the table in the order of what's stored under them, so EACH-KEY and BAR-CHART go through them in that order.
            The word with the execution token xt compares two of those values, as SORT's does: it takes ( x1 x2 -- flag ), and leaves true if x1 goes before x2.

                TABLE VALUE AGES
                36 S" Ada" AGES TABLE!  85 S" Grace" AGES TABLE!  41 S" Alan" AGES TABLE!
                : .AGE ( addr u n -- )  -ROT TYPE ." : " . ;
                AGES ' < SORT-TABLE
                AGES ' .AGE EACH-KEY  \ Ada: 36 Alan: 41 Grace: 85
                AGES ' > SORT-TABLE
                AGES ' .AGE EACH-KEY  \ Grace: 85 Alan: 41 Ada: 36

            Keys with the same value stay in the order they were in, so SORT-KEYS first leaves the ties in alphabetical order.
            A key stored afterwards goes at the end, as it would have before.
            If the word throws an exception, SORT-TABLE passes it on and leaves the table as it was.
            The word mustn't change the table: SORT-TABLE throws exception -21, and leaves the keys in the order they were in, if anything is stored in the table or removed from it, or the table is sorted or given back, before SORT-TABLE is done.

            SORT-TABLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SORT-KEYS, SORT, EACH-KEY, BAR-CHART, TABLE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var before)) {
                    return Errors.Token();
                }

                var handle = stateStack.Pop();

                if (!state.Memory.TryGetHandle<Table>(handle, out var table)) {
                    return NotTable();
                }

                var version = table.Version;
                var entries = table.ToArray();
                var values = new long[entries.Length];
                var items = new long[entries.Length];

                for (var i = 0; i < entries.Length; i++) {
                    values[i] = entries[i].Value;
                    items[i] = i;
                }

                if (MergeSort(state, ref items, before, values) is not Ok and var result) {
                    return result;
                }

                if (!Unchanged(state.Memory, handle, table, version)) {
                    return Changed("table", "sort-table");
                }

                var order = new string[items.Length];

                for (var i = 0; i < items.Length; i++) {
                    order[i] = entries[items[i]].Key;
                }

                table.Reorder(order);

                return Result.Ok;
            }),

        ["sort-keys", """
            ( table -- )

            Puts the keys of the table in alphabetical order, so EACH-KEY and BAR-CHART go through them in that order.

                TABLE VALUE STOCK
                4 S" pears" STOCK TABLE!  9 S" apples" STOCK TABLE!  2 S" figs" STOCK TABLE!
                : .KEY ( addr u n -- )  DROP TYPE SPACE ;
                STOCK SORT-KEYS
                STOCK ' .KEY EACH-KEY  \ apples figs pears

            It compares keys as COMPARE does, by the number of each character, so capitals go before small letters, and Zoe goes before ada.
            A key stored afterwards goes at the end, as it would have before.

            SORT-KEYS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SORT-TABLE, COMPARE, EACH-KEY, TABLE
            """
        ] =
            Take((state, handle) => {
                if (!state.Memory.TryGetHandle<Table>(handle, out var table)) {
                    return NotTable();
                }

                var entries = table.ToArray();
                List<int> items = [];
                var order = new string[entries.Length];

                for (var i = 0; i < entries.Length; i++) {
                    items.Add(i);
                }

                items.Sort((x, y) => {
                    var a = entries[x].Key.AsSpan();
                    var b = entries[y].Key.AsSpan();

                    while (!a.IsEmpty && !b.IsEmpty) {
                        Rune.DecodeFromUtf16(a, out var first, out var firstLength);
                        Rune.DecodeFromUtf16(b, out var second, out var secondLength);

                        if (first != second) {
                            return first.Value.CompareTo(second.Value);
                        }

                        a = a[firstLength..];
                        b = b[secondLength..];
                    }

                    return a.Length.CompareTo(b.Length);
                });

                for (var i = 0; i < order.Length; i++) {
                    order[i] = entries[items[i]].Key;
                }

                table.Reorder(order);

                return Result.Ok;
            }),

        ["copy-keys", """
            ( table1 table2 -- )

            Stores every key of table1, and what's stored under it, in table2, as TABLE! would.
            A key that table2 already has keeps its place and takes table1's value, and the others go at the end, in table1's order.

                TABLE VALUE DEFAULTS  TABLE VALUE SETTINGS  TABLE VALUE CHOSEN
                5 S" retries" DEFAULTS TABLE!  30 S" timeout" DEFAULTS TABLE!
                60 S" timeout" SETTINGS TABLE!
                DEFAULTS CHOSEN COPY-KEYS  SETTINGS CHOSEN COPY-KEYS
                S" timeout" CHOSEN TABLE@ DROP .  \ 60
                S" retries" CHOSEN TABLE@ DROP .  \ 5

            table1 stays as it was.
            Copying into a new table makes a copy, which keeps a table as it was while you change the copy.

            COPY-KEYS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: KEEP-KEYS, REMOVE-KEYS, TABLE!, TABLE
            """
        ] =
            Paired((from, into) => {
                for (var slot = 0; slot < from.Slots; slot++) {
                    if (from.TryGetSlot(slot, out var key, out var value)) {
                        into.Set(key, value);
                    }
                }
            }),

        ["keep-keys", """
            ( table1 table2 -- )

            Removes from table2 every key that table1 doesn't have, so table2 keeps only the keys that both have, with its own values, in its own order.

                TABLE VALUE MONDAY  TABLE VALUE TUESDAY
                1 S" north" MONDAY TABLE!  1 S" harbor" MONDAY TABLE!
                2 S" harbor" TUESDAY TABLE!  2 S" hill" TUESDAY TABLE!
                MONDAY TUESDAY KEEP-KEYS
                : .KEY ( addr u x -- )  DROP TYPE SPACE ;
                TUESDAY ' .KEY EACH-KEY  \ harbor

            table1 stays as it was.

            KEEP-KEYS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COPY-KEYS, REMOVE-KEYS, HAS?, TABLE
            """
        ] =
            Paired((from, into) => {
                List<string> gone = [];

                for (var slot = 0; slot < into.Slots; slot++) {
                    if (into.TryGetSlot(slot, out var key, out _) && !from.ContainsKey(key)) {
                        gone.Add(key);
                    }
                }

                foreach (var key in gone) {
                    into.Remove(key);
                }
            }),

        ["remove-keys", """
            ( table1 table2 -- )

            Removes from table2 every key that table1 has.
            This finds the stations that reported yesterday but not today:

                TABLE VALUE YESTERDAY  TABLE VALUE TODAY  TABLE VALUE SILENT
                1 S" north" YESTERDAY TABLE!  1 S" harbor" YESTERDAY TABLE!
                1 S" north" TODAY TABLE!  1 S" hill" TODAY TABLE!
                YESTERDAY SILENT COPY-KEYS  TODAY SILENT REMOVE-KEYS
                : .KEY ( addr u x -- )  DROP TYPE SPACE ;
                SILENT ' .KEY EACH-KEY  \ harbor

            table1 stays as it was, unless it's table2 too: a table removed from itself is left empty.

                SILENT SILENT REMOVE-KEYS  SILENT #KEYS .  \ 0

            REMOVE-KEYS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COPY-KEYS, KEEP-KEYS, REMOVE, TABLE
            """
        ] =
            Paired((from, into) => {
                if (from == into) {
                    into.Clear();
                    return;
                }

                for (var slot = 0; slot < from.Slots; slot++) {
                    if (from.TryGetSlot(slot, out var key, out _)) {
                        into.Remove(key);
                    }
                }
            }),
    };

    private static Result MergeSort(State state, ref long[] items, Word before, long[]? keys) {
        var stateStack = state.Stack;
        var merged = new long[items.Length];

        for (var width = 1; width < items.Length; width *= 2) {
            for (var low = 0; low < items.Length; low += 2 * width) {
                var middle = Math.Min(low + width, items.Length);
                var high = Math.Min(low + 2 * width, items.Length);
                var left = low;
                var right = middle;

                for (var index = low; index < high; index++) {
                    if (left == middle || right == high) {
                        merged[index] = left < middle ? items[left++] : items[right++];
                        continue;
                    }

                    stateStack.Push(keys is null ? items[right] : keys[items[right]], keys is null ? items[left] : keys[items[left]]);

                    if (before.Call(state) is not Ok and var result) {
                        return result;
                    }

                    if (stateStack.Count < 1) {
                        return Errors.Underflow(1);
                    }

                    merged[index] = stateStack.Pop() != 0 ? items[right++] : items[left++];
                }
            }

            (items, merged) = (merged, items);
        }

        return Result.Ok;
    }

    private static Result PushItem(State state, long vector, long value) {
        var memory = state.Memory;

        if (!TryGetVector(state, vector, out var length)) {
            return NotVector();
        }

        if (!memory.TryGetSize(vector, out var size)) {
            return new Error(Errors.InvalidAddress, "Requires a vector in memory from allocate.");
        }

        if (1 + length == size) {
            if (size == Memory.Limit) {
                return new Error(-61, $"Requires a vector with fewer than {Memory.Limit - 1} items.");
            }

            memory.TryResize(vector, Math.Min(size * 2, Memory.Limit));
        }

        memory[vector + 1 + length] = value;
        memory[vector] = length + 1;

        return Result.Ok;
    }

    private static bool TryGetVector(State state, long vector, out long length) {
        var memory = state.Memory;
        length = memory.Contains(vector) ? memory[vector] : -1;

        return length >= 0 && memory.Contains(vector + 1, length);
    }

    [Inline]
    private static Word Keyed(int depth, Action<State, Table, ReadOnlySpan<char>> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < depth) {
            return Errors.Underflow(depth);
        }

        var handle = stateStack.Pop();

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        if (!state.Memory.TryGetHandle<Table>(handle, out var table)) {
            return NotTable();
        }

        action(state, table, ReadText(state, address, length));

        return Result.Ok;
    });

    private static Result Precedes(State state, Word before, long first, long second, out bool precedes) {
        var stateStack = state.Stack;
        precedes = false;
        stateStack.Push(first, second);

        if (before.Call(state) is not Ok and var result) {
            return result;
        }

        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        precedes = stateStack.Pop() != 0;

        return Result.Ok;
    }

    [Inline]
    private static Word Paired(Action<Table, Table> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var second = stateStack.Pop();
        var first = stateStack.Pop();

        if (!state.Memory.TryGetHandle<Table>(first, out var from) || !state.Memory.TryGetHandle<Table>(second, out var into)) {
            return NotTable();
        }

        action(from, into);

        return Result.Ok;
    });

    private static Result Seek(State state, string word, bool wanted, out long index, out bool found) {
        var stateStack = state.Stack;
        index = 0;
        found = false;

        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        if (!state.TryGetWord(stateStack.Pop(), out var pick)) {
            return Errors.Token();
        }

        if (!Walk.TryStart(state.Memory, stateStack.Pop(), out var walk)) {
            return NotVector();
        }

        for (; index < walk.Length; index++) {
            if (Picks(state, pick, ref walk, index, word, out var picked) is not Ok and var result) {
                return result;
            }

            if (picked == wanted) {
                found = true;
                return Result.Ok;
            }
        }

        return Result.Ok;
    }

    private static Result Picks(State state, Word pick, ref Walk walk, long index, string word, out bool picked) {
        var stateStack = state.Stack;
        picked = false;
        stateStack.Push(walk.Item(state.Memory, index));

        if (pick.Call(state) is not Ok and var result) {
            return result;
        }

        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        if (!walk.Unchanged(state.Memory)) {
            return Changed("vector", word);
        }

        picked = stateStack.Pop() != 0;

        return Result.Ok;
    }

    private static bool Unchanged(Memory memory, long handle, Table table, long version) =>
        table.Version == version && memory.TryGetHandle<Table>(handle, out var now) && now == table;

    private static Error Changed(string collection, string word) =>
        new(Errors.Unsupported, $"Requires a {collection} that doesn't change until {word} is done.");

    private static Error Gone(string word) =>
        new(Errors.InvalidAddress, $"Requires cells that stay in memory until {word} is done.");

    private static Error NoItem(long length) =>
        Errors.Argument(length == 0 ? "Requires a vector with at least 1 item." : $"Requires an index from 0 to {length - 1}.");

    private static Error NotVector() =>
        new(Errors.InvalidAddress, "Requires a vector.");

    private static Error NotTable() =>
        new(Errors.InvalidHandle, "Requires a table.");
}
