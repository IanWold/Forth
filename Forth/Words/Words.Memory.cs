namespace Forth;

public static partial class Words {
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
