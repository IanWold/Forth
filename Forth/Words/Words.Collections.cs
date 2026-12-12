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

            See also: <, U<, COMPARE, CELLS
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
    };
}
