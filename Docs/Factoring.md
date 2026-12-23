When a word gets hard to read, or you find yourself shuffling items with `SWAP` and `ROT` to keep track of them, it's usually doing too much. A Forth program reads best as a vocabulary of small words, each built from the ones before it, until the last few words read like a description of the job. This guide, part of Idiomatic Ian's Forth, is about choosing those words: keeping each one small enough that its name and stack effect say what it does, ordering its inputs so that the data flows from word to word, and what to reach for when the stack gets crowded, whether that's a helper word, a local or a variable. It assumes you've read the [tutorial](Tutorial.md).

## One thing to a word

A word does one thing, which its name says, and its stack comment shows what it takes and what it leaves. When a word is hard to name, or its stack comment is hard to write, it's doing more than one thing. This one works out what a parcel costs to send, from its weight and how far it goes, with a cap on the price:

```forth
: SHIPPING ( grams km -- cents )
    SWAP 1000 / 1+ 250 *  SWAP 10 / 1+ 40 *  +  DUP 5000 > IF  DROP 5000  THEN ;
```

It's correct, but each phrase in it is a rule about shipping with no name. Given names, each rule is a word you can read, try at the prompt and test on its own, and `SHIPPING` says how they go together:

```forth
: PARCELS ( grams -- n )  1000 / 1+ ;
: ZONES ( km -- n )  10 / 1+ ;
: SHIPPING ( grams km -- cents )  ZONES 40 *  SWAP PARCELS 250 *  +  5000 MIN ;
2500 PARCELS .  \ 3
35 ZONES .  \ 4
2500 35 SHIPPING .  \ 910
```

The cap became `5000 MIN` along the way, which is the kind of thing that's easier to see once the rest of the word is out of the way.

There's no rule for how long a word can be or how many items it can use. A word is too long when you can't tell what it does at a glance, and the rest of this guide is about what reads better than a long word.

## Inputs in the order they're used

A word that takes its inputs in the order its callers have them saves each caller a `SWAP`. The rule that Ian's Forth's own words follow works for a program's words too: data first, then the thing the word works on, then an xt. Here a discount takes the percentage first, so a sale has to put it under the price:

```forth
: DISCOUNT ( percent price -- price )  SWAP OVER * 100 / - ;
: SALE ( price -- price )  25 SWAP DISCOUNT ;
80 SALE .  \ 60
```

The price is what the discount works on, so it goes first, and the percentage after it, as a setting does:

```forth
: DISCOUNT ( price percent -- price )  OVER * 100 / - ;
: SALE ( price -- price )  25 DISCOUNT ;
80 SALE .  \ 60
```

Both of the `SWAP`s have gone, from the word and from its caller. When `SWAP`, `ROT` and `OVER` come before nearly every step of a word, the items are arriving in the wrong order, and it's usually the words they come from that should change.

## When the stack gets crowded

Two or three items are about as many as a reader can follow on the stack. Past that, words such as `ROT`, `PICK` and `2SWAP` pile up, and each one is a step that does nothing but move items around. There are three ways out, and which one reads better depends on what the items are: a helper word, when some of the items belong together for a phrase; a local, when a word needs many items at once; and a variable or a value, when an item isn't really an argument at all, but something the program keeps.

## A helper word

A phrase that does something you can name, and that needs only some of the items, is a helper word, which keeps the rest out of its way. This prints the net price, the tax and the total, each as dollars and cents, with the same phrase three times:

```forth
: .TOTALS ( net tax -- )
    ." Net $" OVER S>D <# # # [CHAR] . HOLD #S #> TYPE
    ."  Tax $" DUP S>D <# # # [CHAR] . HOLD #S #> TYPE
    ."  Total $" + S>D <# # # [CHAR] . HOLD #S #> TYPE ;
```

`.DOLLARS` takes the one item that the phrase needs, and `.TOTALS` is left with only what's particular to it:

```forth
: .DOLLARS ( cents -- )  ." $" S>D <# # # [CHAR] . HOLD #S #> TYPE ;
: .TOTALS ( net tax -- )
    ." Net " OVER .DOLLARS  ."  Tax " DUP .DOLLARS  ."  Total " + .DOLLARS ;
1250 100 .TOTALS  \ Net $12.50 Tax $1.00 Total $13.50
```

A helper word is worth having even when it's used once, if its name explains a phrase that would otherwise need working out.

## A local

Some words need many items at once. This checks whether a point is inside a rectangle, which takes six numbers, and reaching each one with `PICK` means counting how deep it is:

```forth
: INSIDE? ( x y left top right bottom -- flag )
    5 PICK 4 PICK 3 PICK WITHIN
    5 PICK 4 PICK 3 PICK WITHIN  AND
    >R 2DROP 2DROP 2DROP R> ;
```

Locals give each item a name for the rest of the word, so the code says what it compares:

```forth
: INSIDE? ( x y left top right bottom -- flag )
    {: x y left top right bottom :}
    x left right WITHIN  y top bottom WITHIN  AND ;
3 4  0 0 10 10 INSIDE? .  \ -1
3 14  0 0 10 10 INSIDE? .  \ 0
```

A local reads better when a word uses four or more items, when it uses them in a different order from the one they came in, or when it uses one of them several times. In a short word that uses each item once, in order, the stack is shorter and just as clear, and locals only add names to read past:

```forth
: AREA ( width height -- n )  {: width height :} width height * ;
```

Without them, the word is one step long:

```forth
: AREA ( width height -- n )  * ;
3 4 AREA .  \ 12
```

`>R` and `R>` move an item out of the way for a phrase or two, and both belong on the same line, so the reader can see the item come back. An item that has to wait longer than that is a local.

## A variable or a value

A variable or a value holds something the program keeps, such as a setting it read when it started, a count that goes up across many calls, or a file it opened once. Words read it where they need it, rather than having it passed to every call. A value is for something that's set now and then and read often, such as a setting or a handle, and a variable is for something that words change where it is, such as a count that `+!` adds to:

```forth
2 VALUE COPIES
: .LABELS ( addr u -- )  COPIES 0 ?DO  2DUP TYPE CR  LOOP  2DROP ;
S" Fragile" .LABELS  \ Fragile
\ Fragile
```

What a variable isn't for is passing an argument from one word to the next. That hides where the data goes, and it breaks when two tasks use the words at the same time, or when a word calls itself, since they all share the one variable:

```forth
VARIABLE AMOUNT
: DOUBLE-AMOUNT ( -- )  AMOUNT @ 2* AMOUNT ! ;
: QUADRUPLE ( n -- n )  AMOUNT !  DOUBLE-AMOUNT DOUBLE-AMOUNT  AMOUNT @ ;
5 QUADRUPLE .  \ 20
```

On the stack, each word says what it takes and leaves, and works the same wherever it's called from:

```forth
: DOUBLED ( n -- n )  2* ;
: QUADRUPLE ( n -- n )  DOUBLED DOUBLED ;
5 QUADRUPLE .  \ 20
```

A program's variables are shared by all of its tasks, which [Concurrent Programs](Concurrency.md) says more about.
