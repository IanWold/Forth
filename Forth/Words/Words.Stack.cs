namespace Forth;

internal static partial class Words {
    private static WordSet StackWords() => new("Stack") {
        // Stack
        ["DROP", """
            ( x -- )

            Removes the top item from the stack.

                1 2 3 DROP .S  \ <2> 1 2

            Use it to discard a result you don't need.
            For example, /MOD leaves a remainder with the quotient on top of it, and this keeps only the remainder:

                17 5 /MOD DROP .  \ 2

            See also: NIP, 2DROP, CLEARSTACK
            """
        ] =
            Require((s, _) => { }),

        ["DUP", """
            ( x -- x x )

            Copies the top item on the stack.

                5 DUP .S  \ <2> 5 5

            Most words remove the items they use, so copy an item first if you'll need it again.
            This squares a number by multiplying it by a copy of itself:

                : SQUARE ( n -- n*n )  DUP * ;
                7 SQUARE .  \ 49

            See also: ?DUP, OVER, 2DUP
            """
        ] =
            Require(1, s => s.Push(s.Peek())),

        ["?DUP", """
            ( x -- 0 | x x )

            Copies the top item on the stack, unless it's zero.

                5 ?DUP . .  \ 5 5
                0 ?DUP .  \ 0

            It's mostly used before IF, which removes the item it tests.
            With ?DUP, a nonzero item is still there for the code inside the IF, and a zero doesn't leave anything behind:

                : REPORT ( n -- )  ?DUP IF . ." errors" ELSE ." No errors" THEN ;
                3 REPORT  \ 3 errors
                0 REPORT  \ No errors

            See also: DUP, IF
            """
        ] =
            Require((s, d) => {
                s.Push(d);

                if (d != 0) {
                    s.Push(d);
                }
            }),

        ["SWAP", """
            ( x1 x2 -- x2 x1 )

            Swaps the top two items on the stack.

                1 2 SWAP .S  \ <2> 2 1

            Use it when two items are in the wrong order for the next word.
            This subtracts a number from 100, so it has to put the 100 underneath:

                : REMAINING ( n -- n )  100 SWAP - ;
                30 REMAINING .  \ 70

            See also: ROT, 2SWAP
            """
        ] =
            Require(2, s => (s[1], s[0]) = (s[0], s[1])),

        ["OVER", """
            ( x1 x2 -- x1 x2 x1 )

            Copies the second item on the stack to the top.

                1 2 OVER .S  \ <3> 1 2 1

            Use it when you need the second item now and again later.
            This raises a number by a percentage, so it needs the number twice: to work out the increase, and to add the increase to.

                : RAISE ( n percent -- n )  OVER * 100 / + ;
                200 15 RAISE .  \ 230

            See also: DUP, TUCK, PICK, 2OVER
            """
        ] =
            Require(2, s => s.Push(s.PeekAt(1))),

        ["ROT", """
            ( x1 x2 x3 -- x2 x3 x1 )

            Moves the third item on the stack to the top.

                1 2 3 ROT .S  \ <3> 2 3 1

            Use it to reach an item that's under two others.
            This multiplies a price by a quantity, with a fee between them on the stack, then adds the fee:

                : TOTAL ( price fee quantity -- total )  ROT * + ;
                5 2 3 TOTAL .  \ 17

            See also: -ROT, SWAP, ROLL
            """
        ] =
            Require(3, s => (s[2], s[1], s[0]) = (s[1], s[0], s[2])),

        ["-ROT", """
            ( x1 x2 x3 -- x3 x1 x2 )

            Moves the top item on the stack below the next two.
            It's the reverse of ROT.

                1 2 3 -ROT .S  \ <3> 3 1 2

            Use it to set the top item aside while you work with the two below it.
            This multiplies a price by a quantity, then adds a fee:

                : TOTAL ( price quantity fee -- total )  -ROT * + ;
                5 3 2 TOTAL .  \ 17

            -ROT is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            ROT ROT does the same thing and works in every Forth.

            See also: ROT, TUCK
            """
        ] =
            Require(3, s => (s[2], s[1], s[0]) = (s[0], s[2], s[1])),

        ["NIP", """
            ( x1 x2 -- x2 )

            Removes the second item from the stack.

                1 2 NIP .S  \ <1> 2

            Use it to discard a result that has one you need on top of it.
            For example, /MOD leaves a remainder with the quotient on top, and this keeps only the quotient:

                17 5 /MOD NIP .  \ 3

            See also: DROP, TUCK
            """
        ] =
            Require(2, s => {
                var b = s.Pop();
                s[0] = b;
            }),

        ["TUCK", """
            ( x1 x2 -- x2 x1 x2 )

            Copies the top item on the stack and puts the copy below the second item.

                1 2 TUCK .S  \ <3> 2 1 2

            Use it to keep a copy of the top item out of the way of the next word.
            In the Fibonacci sequence, each number is the sum of the two before it.
            This adds the last two while keeping the last one for the next step:

                : STEP ( a b -- b a+b )  TUCK + ;
                CLEARSTACK 1 1 STEP STEP STEP .S  \ <2> 3 5

            See also: OVER, NIP, -ROT
            """
        ] =
            Require((s, b, a) => s.Push(b, a, b)),

        ["2DROP", """
            ( x1 x2 -- )

            Removes the top two items from the stack.

                1 2 3 4 2DROP .S  \ <2> 1 2

            Use it to discard two items that belong together, such as the address and length of a string, or the two halves of a double-cell number.

            See also: DROP, CLEARSTACK
            """
        ] =
            Require((s, _, _) => { }),

        ["2DUP", """
            ( x1 x2 -- x1 x2 x1 x2 )

            Copies the top two items on the stack.

                1 2 2DUP .S  \ <4> 1 2 1 2

            Use it when a word is about to remove two items that you'll need again, as comparisons do.
            This puts two numbers in order, smallest first:

                : IN-ORDER ( n1 n2 -- n1 n2 )  2DUP > IF SWAP THEN ;
                CLEARSTACK 8 3 IN-ORDER .S  \ <2> 3 8

            See also: DUP, 2OVER
            """
        ] =
            Require(2, s => s.Push(s.PeekAt(1), s.Peek())),

        ["2SWAP", """
            ( x1 x2 x3 x4 -- x3 x4 x1 x2 )

            Swaps the top two pairs of items on the stack.
            The two items in each pair stay in the same order.

                1 2 3 4 2SWAP .S  \ <4> 3 4 1 2

            Use it with values that take up two items, such as strings.
            Here, TYPE would print the second string first without it:

                S" Hello, " S" world!" 2SWAP TYPE TYPE  \ Hello, world!

            See also: SWAP, 2ROT
            """
        ] =
            Require((s, d, c, b, a) => s.Push(c, d, a, b)),

        ["2OVER", """
            ( x1 x2 x3 x4 -- x1 x2 x3 x4 x1 x2 )

            Copies the second pair of items on the stack to the top.

                1 2 3 4 2OVER .S  \ <6> 1 2 3 4 1 2

            Use it with values that take up two items, such as strings and double-cell numbers, when you need the second one now and again later.

            See also: OVER, 2DUP
            """
        ] =
            Require((s, d, c, b, a) => s.Push(a, b, c, d, a, b)),

        ["PICK", """
            ( xu ... x1 x0 u -- xu ... x1 x0 xu )

            Copies an item from anywhere on the stack to the top.
            The number u says how far down the item is, counting from 0 and not including u itself.

                10 20 30 2 PICK .S  \ <4> 10 20 30 10

            0 PICK is the same as DUP, and 1 PICK is the same as OVER.

            It throws exception -4 if the stack doesn't have that many items, or -24 if u is negative.

            If you often need items that are deep in the stack, local variables may be easier to follow.

            See also: DUP, OVER, ROLL, {:
            """
        ] =
            Require((s, n) => {
                if (n < 0) {
                    return Errors.Argument("Requires a non-negative integer.");
                }

                if (n >= s.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                s.Push(s.PeekAt((int)n));

                return Result.Ok;
            }),

        ["ROLL", """
            ( xu ... x1 x0 u -- xu-1 ... x1 x0 xu )

            Moves an item from anywhere on the stack to the top.
            The number u says how far down the item is, counting from 0 and not including u itself.

                10 20 30 40 3 ROLL .S  \ <4> 20 30 40 10

            0 ROLL does nothing, 1 ROLL is the same as SWAP, and 2 ROLL is the same as ROT.

            It throws exception -4 if the stack doesn't have that many items, or -24 if u is negative.

            See also: SWAP, ROT, PICK
            """
        ] =
            Require((s, n) => {
                if (n < 0) {
                    return Errors.Argument("Requires a non-negative integer.");
                }

                if (n >= s.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                var depth = (int)n;
                Span<long> above = depth <= 64 ? stackalloc long[depth] : new long[depth];

                for (var i = 0; i < depth; i++) {
                    above[i] = s.Pop();
                }

                var target = s.Pop();

                for (var i = depth - 1; i >= 0; i--) {
                    s.Push(above[i]);
                }

                s.Push(target);

                return Result.Ok;
            }),

        ["DEPTH", """
            ( -- n )

            Counts the items on the stack, not including n itself.

                10 20 30 DEPTH .  \ 3

            Floating-point numbers have their own stack, which FDEPTH counts.

            See also: .S, CLEARSTACK, FDEPTH
            """
        ] =
            Do(s => s.Push(s.Count)),

        ["CLEARSTACK", """
            ( i*x -- )

            Removes every item from the stack.

                1 2 3 CLEARSTACK .S  \ <0>

            Floating-point numbers and big integers have their own stacks, which CLEARSTACK leaves alone.

            CLEARSTACK is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DROP, DEPTH
            """
        ] =
            Do(s => s.Clear()),

        // Return stack
        [">R", """
            ( x -- ) ( R: -- x )

            Moves the top item on the stack to the return stack, which is a second stack for setting items aside.

            Use it to get an item out of the way while you work with the ones below it, then bring it back with R>.
            This multiplies the two items below the top one, then adds the top one:

                : AREA+ ( width height n -- n2 )  >R * R> + ;
                3 4 5 AREA+ .  \ 17

            Bring every item back before the end of the definition that set it aside.
            Many other Forths crash if you don't, because they also use the return stack to run definitions.

            See also: R>, R@, RDROP, 2>R, N>R
            """
        ] =
            Take((state, value) => state.ReturnStack.Push(value)),

        ["R>", """
            ( -- x ) ( R: x -- )

            Moves the top item on the return stack back to the stack.

                1 2 3 >R + R> .S  \ <2> 3 3

            It throws exception -6 if the return stack is empty.

            See also: >R, R@, RDROP, 2R>, NR>
            """
        ] =
            FromReturnStack(1, (returns, s) => s.Push(returns.Pop())),

        ["RDROP", """
            ( -- ) ( R: x -- )

            Removes the top item from the return stack.

            Use it when a definition has set an item aside with >R, and a way through the definition doesn't need it back, such as one that leaves early.
            This takes a price from a balance, unless the balance is too small:

                : PAY ( balance price -- balance2 )  >R  DUP R@ < IF  RDROP EXIT  THEN  R> - ;
                10 3 PAY .  2 3 PAY .  \ 7 2

            It throws exception -6 if the return stack is empty.

            RDROP is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            R> DROP does the same thing and works in every Forth.

            See also: >R, R>, 2R>
            """
        ] =
            FromReturnStack(1, (returns, _) => returns.Pop()),

        ["R@", """
            ( -- x ) ( R: x -- x )

            Copies the top item on the return stack to the stack.

            Use it when you need an item that you've set aside with >R more than once.
            This multiplies two numbers by the same amount:

                : SCALE ( n1 n2 n3 -- n1*n3 n2*n3 )  >R R@ * SWAP R> * SWAP ;
                2 3 10 SCALE .S  \ <2> 20 30

            It throws exception -6 if the return stack is empty.

            See also: >R, R>, 2R@
            """
        ] =
            FromReturnStack(1, (returns, s) => s.Push(returns.Peek())),

        ["2>R", """
            ( x1 x2 -- ) ( R: -- x1 x2 )

            Moves the top two items on the stack to the return stack, keeping them in the same order.

                1 2 3 4 2>R + 2R> .S  \ <3> 3 3 4

            Use it with values that take up two items, such as strings and double-cell numbers.

            See also: 2R>, 2R@, >R
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var second = stateStack.Pop();

                state.ReturnStack.Push(stateStack.Pop(), second);

                return Result.Ok;
            }),

        ["2R>", """
            ( -- x1 x2 ) ( R: x1 x2 -- )

            Moves the top two items on the return stack back to the stack, keeping them in the same order.

                1 2 3 4 2>R + 2R> .S  \ <3> 3 3 4

            It throws exception -6 if the return stack doesn't have two items.

            See also: 2>R, 2R@, R>
            """
        ] =
            FromReturnStack(2, (returns, s) => {
                var second = returns.Pop();
                s.Push(returns.Pop(), second);
            }),

        ["2R@", """
            ( -- x1 x2 ) ( R: x1 x2 -- x1 x2 )

            Copies the top two items on the return stack to the stack, keeping them in the same order.

                10 20 2>R 2R@ + 2R> .S  \ <3> 30 10 20

            It throws exception -6 if the return stack doesn't have two items.

            See also: 2>R, 2R>, R@
            """
        ] =
            FromReturnStack(2, (returns, s) => {
                var second = returns.Pop();
                var first = returns.Peek();

                returns.Push(second);
                s.Push(first, second);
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
    };

    [Inline]
    private static Word FromReturnStack(int count, Action<Stack<long>, Stack<long>> take) => new(state => {
        if (state.ReturnStack.Count < count) {
            return Errors.ReturnUnderflow(count);
        }

        take(state.ReturnStack, state.Stack);

        return Result.Ok;
    });
}
