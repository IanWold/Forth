namespace Forth;

public static partial class Words {
    private static WordSet CollectionWords() => new("Collections") {
        ["SORT", """
            ( addr n xt -- )

            Sorts the n cells starting at addr.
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

            SORT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: <, U<, COMPARE, CELLS, VECTOR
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

                            stateStack.Push(items[right], items[left]);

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

                items.CopyTo(state.Memory.Span(address, items.Length));
                return Result.Ok;
            }),

        ["VECTOR", """
            ( -- v )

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

            The vector is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            Its address stays the same as it grows.

            VECTOR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PUSH, POP, NTH, EACH, MAP, FILTER, REDUCE, TABLE, FREE
            """
        ] =
            new(state => {
                state.Memory.TryAllocate(8, out var vector);
                state.Stack.Push(vector);

                return Result.Ok;
            }),

        ["PUSH", """
            ( x v -- )

            Adds x to the end of the vector v.

                VECTOR VALUE PRIMES
                2 PRIMES PUSH  3 PRIMES PUSH  5 PRIMES PUSH
                PRIMES ' . EACH  \ 2 3 5

            The vector gets more memory in large steps when it's full, so adding to it many times is still quick, and its address stays the same.
            It can hold up to 16777215 items, and PUSH throws exception -61 after that.
            The vector has to be in memory reserved by ALLOCATE, as the ones from VECTOR, MAP and FILTER are, so that it can grow.

            PUSH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: POP, VECTOR, NTH
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var vector = stateStack.Pop();
                var value = stateStack.Pop();
                var memory = state.Memory;

                if (!TryGetVector(state, vector, out var length)) {
                    return NotVector();
                }

                if (!memory.TryGetSize(vector, out var size)) {
                    return new Error(Errors.InvalidAddress, "Requires a vector in memory from ALLOCATE.");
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
            }),

        ["POP", """
            ( v -- x )

            Takes the last item off the end of the vector v and leaves it.

                VECTOR VALUE PILE
                1 PILE PUSH  2 PILE PUSH
                PILE POP .  \ 2
                PILE POP .  \ 1

            It throws exception -4 if the vector is empty, as DROP does when the stack is.

            POP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PUSH, VECTOR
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

        ["NTH", """
            ( n v -- addr )

            Leaves the address of item n of the vector v, counting from 0, so you can read it with @ or change it with !.

                VECTOR VALUE DAYS
                31 DAYS PUSH  28 DAYS PUSH  31 DAYS PUSH
                1 DAYS NTH @ .  \ 28
                29 1 DAYS NTH !
                1 DAYS NTH @ .  \ 29

            It throws exception -24 if the vector has no item n.

            NTH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PUSH, VECTOR, @, !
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
                    return Errors.Argument(length == 0 ? "Requires a vector with at least 1 item." : $"Requires an index from 0 to {length - 1}.");
                }

                stateStack.Push(vector + 1 + index);

                return Result.Ok;
            }),

        ["EACH", """
            ( v xt -- )

            Runs the word with the execution token xt on each item of the vector v, from the first to the last.
            The word takes ( x -- ).

                VECTOR VALUE SIZES
                3 SIZES PUSH  1 SIZES PUSH  4 SIZES PUSH
                SIZES ' . EACH  \ 3 1 4

            The word can also use what's under the vector on the stack, so this adds up the items:

                0 SIZES ' + EACH .  \ 8

            EACH goes through the items that were in the vector when it started, so the word can change the vector without upsetting it.
            A vector made with CREATE works too, as long as nothing adds to it:

                CREATE PRIMES  4 , 2 , 3 , 5 , 7 ,
                PRIMES ' . EACH  \ 2 3 5 7

            EACH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAP, FILTER, REDUCE, VECTOR, EACH-KEY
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

                if (!TryGetItems(state, stateStack.Pop(), out var items)) {
                    return NotVector();
                }

                foreach (var item in items) {
                    stateStack.Push(item);

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }
                }

                return Result.Ok;
            }),

        ["MAP", """
            ( v1 xt -- v2 )

            Makes a new vector of the results of running the word with the execution token xt on each item of v1.
            The word takes ( x -- y ).

                VECTOR VALUE PRICES
                10 PRICES PUSH  25 PRICES PUSH
                : DOUBLE ( n -- n2 )  2* ;
                PRICES ' DOUBLE MAP VALUE DOUBLED
                DOUBLED ' . EACH  \ 20 50

            v1 stays as it was.
            v2 is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            If the word throws an exception, MAP gives back the new vector's memory and passes the exception on.

            MAP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH, FILTER, REDUCE, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var transform)) {
                    return Errors.Token();
                }

                if (!TryGetItems(state, stateStack.Pop(), out var items)) {
                    return NotVector();
                }

                var memory = state.Memory;
                memory.TryAllocate(Math.Max(8, 1 + items.Length), out var mapped);

                for (var index = 0; index < items.Length; index++) {
                    stateStack.Push(items[index]);

                    var result = transform.Call(state);

                    if (result is Ok && stateStack.Count < 1) {
                        result = Errors.Underflow(1);
                    }

                    if (result is not Ok) {
                        memory.TryFree(mapped);
                        return result;
                    }

                    memory[mapped + 1 + index] = stateStack.Pop();
                }

                memory[mapped] = items.Length;
                stateStack.Push(mapped);

                return Result.Ok;
            }),

        ["FILTER", """
            ( v1 xt -- v2 )

            Makes a new vector of the items of v1 that the word with the execution token xt picks, in the same order.
            The word takes ( x -- flag ), and leaves true for the items to keep.

                VECTOR VALUE AGES
                12 AGES PUSH  34 AGES PUSH  17 AGES PUSH  56 AGES PUSH
                : ADULT? ( n -- flag )  17 > ;
                AGES ' ADULT? FILTER VALUE ADULTS
                ADULTS ' . EACH  \ 34 56

            v1 stays as it was.
            v2 is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            If the word throws an exception, FILTER gives back the new vector's memory and passes the exception on.

            FILTER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAP, EACH, REDUCE, VECTOR
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var keep)) {
                    return Errors.Token();
                }

                if (!TryGetItems(state, stateStack.Pop(), out var items)) {
                    return NotVector();
                }

                var memory = state.Memory;
                memory.TryAllocate(Math.Max(8, 1 + items.Length), out var kept);
                var count = 0;

                foreach (var item in items) {
                    stateStack.Push(item);

                    var result = keep.Call(state);

                    if (result is Ok && stateStack.Count < 1) {
                        result = Errors.Underflow(1);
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
                stateStack.Push(kept);

                return Result.Ok;
            }),

        ["REDUCE", """
            ( v x1 xt -- x2 )

            Combines the items of the vector v into one value, starting from x1.
            The word with the execution token xt takes ( x1 x -- x2 ): the result so far and the next item, and it leaves the new result.

                VECTOR VALUE SCORES
                3 SCORES PUSH  9 SCORES PUSH  4 SCORES PUSH
                SCORES 0 ' + REDUCE .  \ 16
                SCORES 0 ' MAX REDUCE .  \ 9

            It leaves x1 if the vector is empty.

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

                var initial = stateStack.Pop();

                if (!TryGetItems(state, stateStack.Pop(), out var items)) {
                    return NotVector();
                }

                stateStack.Push(initial);

                foreach (var item in items) {
                    stateStack.Push(item);

                    if (combine.Call(state) is not Ok and var result) {
                        return result;
                    }
                }

                return Result.Ok;
            }),

        ["TABLE", """
            ( -- t )

            Makes an empty table, which keeps a value under each string you give it, and leaves its address.

                TABLE VALUE AGES
                36 S" Ada" AGES TABLE!
                85 S" Grace" AGES TABLE!
                S" Grace" AGES TABLE@ DROP .  \ 85

            The strings are called keys.
            The table keeps its own copy of each key, and capitals matter, so Ada and ADA are different keys.
            EACH-KEY goes through them in the order they were first stored.

            The address is a handle: the table is kept outside Forth's memory, and only the words that work on tables can use it.
            FREE gives back the table and everything in it.

            TABLE isn't part of the Forth 2012 standard, so other Forths may not have it.
            In Gforth, TABLE makes a word list instead.

            See also: TABLE!, TABLE@, HAS?, REMOVE, #KEYS, EACH-KEY, VECTOR, FREE
            """
        ] =
            new(state => {
                state.Stack.Push(state.Memory.Attach(new Table()));

                return Result.Ok;
            }),

        ["TABLE!", """
            ( x addr u t -- )

            Stores x under the key addr u in the table t, in place of what was stored under it before.

                TABLE VALUE COLORS
                $FF0000 S" red" COLORS TABLE!
                S" red" COLORS TABLE@ DROP HEX.  \ $FF0000

            The table keeps its own copy of the key, so the string can change afterwards.
            A key keeps its place in the order EACH-KEY goes through when you store something new under it.

            TABLE! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE@, TABLE, REMOVE
            """
        ] =
            Keyed(4, (state, table, key) => table.Set(key, state.Stack.Pop())),

        ["TABLE@", """
            ( addr u t -- x flag )

            Leaves what's stored under the key addr u in the table t and true, or 0 and false if the table doesn't have that key.

                TABLE VALUE STOCK
                12 S" apples" STOCK TABLE!
                S" apples" STOCK TABLE@ . .  \ -1 12
                S" pears" STOCK TABLE@ . .  \ 0 0

            Because it leaves 0 for a key that isn't there, counting needs no special case for the first time a key turns up:

                TABLE VALUE COUNTS
                : TALLY ( addr u -- )  2DUP COUNTS TABLE@ DROP 1+ -ROT COUNTS TABLE! ;
                S" red blue red" BL ' TALLY SPLIT
                S" red" COUNTS TABLE@ DROP .  \ 2

            TABLE@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE!, HAS?, TABLE, EACH-KEY
            """
        ] =
            Keyed(3, (state, table, key) => {
                var found = table.TryGetValue(key, out var value);
                state.Stack.Push(value, Flag(found));
            }),

        ["HAS?", """
            ( addr u t -- flag )

            Leaves true if the table t has the key addr u, or false if it doesn't.

                TABLE VALUE SEEN
                1 S" ada" SEEN TABLE!
                S" ada" SEEN HAS? .  \ -1
                S" bob" SEEN HAS? .  \ 0

            HAS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE@, TABLE!, REMOVE, TABLE
            """
        ] =
            Keyed(3, (state, table, key) => state.Stack.Push(Flag(table.ContainsKey(key)))),

        ["REMOVE", """
            ( addr u t -- )

            Removes the key addr u, and what's stored under it, from the table t.
            It does nothing if the table doesn't have that key.

                TABLE VALUE CHORES
                1 S" shop" CHORES TABLE!  2 S" cook" CHORES TABLE!
                S" shop" CHORES REMOVE
                CHORES #KEYS .  \ 1

            REMOVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE!, HAS?, #KEYS, TABLE
            """
        ] =
            Keyed(3, (state, table, key) => table.Remove(key)),

        ["#KEYS", """
            ( t -- n )

            Leaves the number of keys in the table t.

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

        ["EACH-KEY", """
            ( t xt -- )

            Runs the word with the execution token xt on each key in the table t and what's stored under it, in the order the keys were first stored.
            The word takes ( addr u x -- ).

                TABLE VALUE AGES
                36 S" Ada" AGES TABLE!  85 S" Grace" AGES TABLE!
                : .AGE ( addr u n -- )  -ROT TYPE ." : " . ;
                AGES ' .AGE EACH-KEY  \ Ada: 36 Grace: 85

            The key's string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            EACH-KEY goes through the keys that were in the table when it started, so the word can store and remove keys without upsetting it.

            EACH-KEY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TABLE, TABLE@, #KEYS, EACH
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

                if (!state.Memory.TryGetHandle<Table>(stateStack.Pop(), out var table)) {
                    return NotTable();
                }

                foreach (var (key, value) in table.ToArray()) {
                    if (state.Transient(key, out var address, out var length) is Error error) {
                        return error;
                    }

                    stateStack.Push(address, length, value);

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }
                }

                return Result.Ok;
            }),
    };

    private static bool TryGetVector(State state, long vector, out long length) {
        var memory = state.Memory;
        length = memory.Contains(vector) ? memory[vector] : -1;

        return length >= 0 && memory.Contains(vector + 1, length);
    }

    private static bool TryGetItems(State state, long vector, out long[] items) {
        items = [];

        if (!TryGetVector(state, vector, out var length)) {
            return false;
        }

        items = state.Memory.Span(vector + 1, (int)length).ToArray();

        return true;
    }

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

    private static Error NotVector() =>
        new(Errors.InvalidAddress, "Requires a vector.");

    private static Error NotTable() =>
        new(Errors.InvalidHandle, "Requires a table.");
}
