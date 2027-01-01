namespace Forth;

internal static partial class Words {
    private static WordSet BlockWords() => new("Blocks") {
        // Block
        ["blk", """
            ( -- addr )

            Leaves the address of a cell that says which block Ian's Forth is reading code from.
            It contains 0 if the code isn't coming from a block.

                BLK @ .  \ 0

            See also: LOAD, SCR, SOURCE-ID
            """
        ] =
            Constant(State.Blk),

        ["scr", """
            ( -- addr )

            Leaves the address of a cell that says which block was last shown by LIST.

                SCR @ .  \ 0

            See also: LIST, BLK
            """
        ] =
            Constant(State.Scr),

        ["block", """
            ( u -- addr )

            Reads block u, and leaves the address where it's stored in memory.

            A block is 1024 characters, and blocks are an older way to store programs and data than files.
            They're kept in a file called blocks.blk in the folder where Ian's Forth was started, and the first one is block 1.
            A block that hasn't been used yet is blank.

            This stores a program in a block, and then runs it:

                10 BLOCK 1024 BLANK
                S" 2 3 + ." 10 BLOCK SWAP MOVE UPDATE FLUSH
                10 LOAD  \ 5

            Only eight blocks are kept in memory, so the address might not be valid after you use other blocks.
            Use UPDATE after changing what's stored there, or the changes will be lost.

            It throws exception -35 if u isn't a valid block number, or -33 if the block can't be read.

            See also: UPDATE, FLUSH, LOAD, LIST, BUFFER
            """
        ] =
            Take((state, number) => Assign(state, number, read: true)),

        ["buffer", """
            ( u -- addr )

            Leaves an address in memory for block u, without reading the block.

            Use it instead of BLOCK if you're about to replace everything in the block, because the memory could contain anything.

                10 BUFFER 1024 BLANK UPDATE FLUSH

            It throws exception -35 if u isn't a valid block number.

            See also: BLOCK, UPDATE, BLANK
            """
        ] =
            Take((state, number) => Assign(state, number, read: false)),

        ["update", """
            ( -- )

            Marks the block that was used most recently as changed, so that it gets saved.

                10 BLOCK 1024 BLANK UPDATE FLUSH

            It isn't saved right away.
            That happens when you use SAVE-BUFFERS or FLUSH, or when its memory is needed for another block.

            It throws exception -35 if no blocks have been used.

            See also: BLOCK, SAVE-BUFFERS, FLUSH
            """
        ] =
            new(state => state.Blocks.Update()),

        ["save-buffers", """
            ( -- )

            Saves every block that's been marked as changed by UPDATE.

                10 BLOCK 1024 BLANK UPDATE SAVE-BUFFERS

            Blocks aren't saved when you leave Ian's Forth, so use SAVE-BUFFERS or FLUSH first.
            It throws exception -34 if a block can't be saved.

            See also: FLUSH, UPDATE, EMPTY-BUFFERS
            """
        ] =
            new(state => state.Blocks.Save()),

        ["flush", """
            ( -- )

            Saves every block that's been marked as changed by UPDATE, and then removes all blocks from memory.

                10 BLOCK 1024 BLANK UPDATE FLUSH

            Blocks aren't saved when you leave Ian's Forth, so use SAVE-BUFFERS or FLUSH first.
            It throws exception -34 if a block can't be saved.

            See also: SAVE-BUFFERS, UPDATE, EMPTY-BUFFERS
            """
        ] =
            new(state => state.Blocks.Flush()),

        ["empty-buffers", """
            ( -- )

            Removes all blocks from memory without saving them.
            Any changes that haven't been saved are lost.

                10 BLOCK 1024 BLANK UPDATE EMPTY-BUFFERS

            See also: FLUSH, SAVE-BUFFERS
            """
        ] =
            new(state => {
                state.Blocks.Empty();
                return Result.Ok;
            }),

        ["load", """
            ( i*x u -- j*x )

            Runs the code in block u.

                10 BLOCK 1024 BLANK
                S" 2 3 + ." 10 BLOCK SWAP MOVE UPDATE FLUSH
                10 LOAD  \ 5

            It throws exception -35 if u isn't a valid block number, or -33 if the block can't be read.

            See also: THRU, BLOCK, LIST, INCLUDED
            """
        ] =
            Take(Load),

        ["thru", """
            ( i*x u1 u2 -- j*x )

            Runs the code in each block from u1 to u2, including both.

                10 BLOCK 1024 BLANK S" 1 ." 10 BLOCK SWAP MOVE UPDATE
                11 BLOCK 1024 BLANK S" 2 ." 11 BLOCK SWAP MOVE UPDATE
                FLUSH
                10 11 THRU  \ 1 2

            It throws exception -35 if either one isn't a valid block number.

            See also: LOAD, BLOCK
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var last = state.Stack.Pop();
                var first = state.Stack.Pop();
            
                if (!Blocks.IsValid(first) || !Blocks.IsValid(last)) {
                    return Blocks.Invalid(Blocks.IsValid(first) ? last : first);
                }

                for (var number = first; number <= last; number++) {
                    var result = Load(state, number);
                    if (result is not Ok) {
                        return result;
                    }
                }

                return Result.Ok;
            }),

        ["list", """
            ( u -- )

            Prints what's in block u, as 16 numbered lines of 64 characters.
            It also stores u in SCR.

            It throws exception -35 if u isn't a valid block number, or -33 if the block can't be read.

            See also: BLOCK, LOAD, SCR
            """
        ] =
            Take((state, number) => {
                var result = state.Blocks.Get(number, read: true, out var address);
                if (result is not Ok) {
                    return result;
                }

                state.Memory[State.Scr] = number;
                state.Output.EndLine();
                state.Output.WriteLine($"Screen {number}");

                for (var line = 0; line < Blocks.Size / Blocks.LineLength; line++) {
                    var text = ReadText(state, address + line * Blocks.LineLength, Blocks.LineLength).ToString();
                    var shown = string.Create(text.Length, text, (span, text) => {
                        for (var i = 0; i < text.Length; i++) {
                            span[i] = char.IsControl(text[i]) ? ' ' : text[i];
                        }
                    });

                    state.Output.WriteLine($"{line,2} {shown.TrimEnd()}");
                }

                return Result.Ok;
            }),
    };

    private static Result Assign(State state, long number, bool read) {
        var result = state.Blocks.Get(number, read, out var address);
        if (result is Ok) {
            state.Stack.Push(address);
        }

        return result;
    }

    private static Result Load(State state, long number) {
        var result = ReadBlock(state, number, out var text);
        if (result is not Ok) {
            return result;
        }

        return Interpreter.Load(state, new BlockSource(number, text, next => ReadBlock(state, next, out var line) is Ok ? line : null));
    }

    private static Result ReadBlock(State state, long number, out string text) {
        var result = state.Blocks.Get(number, read: true, out var address);

        text = result is Ok ? ReadText(state, address, Blocks.Size).ToString() : "";

        return result;
    }
}
