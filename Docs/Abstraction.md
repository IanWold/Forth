When you find yourself writing nearly the same word twice, Ian's Forth gives you several ways to write it once instead: a word that takes the difference as an argument, a quotation or an execution token, a deferred word, an interface, a defining word, and code that runs while a program compiles. Each of them costs something, in what a reader has to follow or what the tools can check, and an ordinary word does the job better more often than you might expect. This guide, part of Idiomatic Ian's Forth, says what each one is for and what it costs. It assumes you've read the [tutorial](Tutorial.md).

## Start with a word

Two words that differ only in a number or a string are one word that takes it. That's the abstraction to reach for first, since it's the one a reader, `HELP` and the checker all understand without knowing anything more. These two differ only in the time of day:

```forth
: .MORNING ( addr u -- )  ." Good morning, " TYPE ;
: .EVENING ( addr u -- )  ." Good evening, " TYPE ;
```

So the time of day becomes an argument, and one word does both:

```forth
: .GREETING ( addr1 u1 addr2 u2 -- )  ." Good " TYPE ." , " TYPE ;
S" Ada" S" morning" .GREETING  \ Good morning, Ada
```

The rest of this guide is for when what differs is code rather than data.

## Quotations

A word that runs code it's given takes an execution token, last, as `EACH-LINE`, `SORT` and the `-EXECUTE` words do, so that a quotation can follow the data it works on and read like a block. A quotation is for code that's short and used in one place, a phrase or two that would be harder to read with a name of its own somewhere else. Once one grows past that, it reads better as a word. This quotation is a whole step of its own, testing a line's length and printing it:

```forth
: .LONG-LINES ( addr u -- )
    S>FILE DUP [: DUP 20 > IF  2DUP TYPE ."  (" DUP 0 .R ." )" CR  THEN  2DROP ;] EACH-LINE  CLOSE-FILE THROW ;
```

Given a name of its own, the step is a word, and `.LONG-LINES` fits on one line:

```forth
: .LONG ( addr u -- )  DUP 20 > IF  2DUP TYPE ."  (" DUP 0 .R ." )" CR  THEN  2DROP ;
: .LONG-LINES ( addr u -- )  S>FILE DUP ['] .LONG EACH-LINE  CLOSE-FILE THROW ;
S\" short\nthis line is longer than twenty" .LONG-LINES  \ this line is longer than twenty (31)
```

A named word can be tried at the prompt, tested and given help, and its name says what `.LONG-LINES` does with each line.

## Deferred words

A deferred word is one word whose behavior the program chooses, once or now and then, such as how to print a price. `DEFER` makes it and `IS` sets it:

```forth
DEFER .PRICE ( cents -- )
: .DOLLARS ( cents -- )  ." $" S>D <# # # [CHAR] . HOLD #S #> TYPE ;
: .EUROS ( cents -- )  S>D <# [CHAR] € HOLD BL HOLD # # [CHAR] , HOLD #S #> TYPE ;
' .DOLLARS IS .PRICE
: .ITEM ( cents addr u -- )  TYPE SPACE .PRICE ;
250 S" Bread" .ITEM  \ Bread $2.50
' .EUROS IS .PRICE
250 S" Bread" .ITEM  \ Bread 2,50 €
```

What it costs is that nothing knows what a deferred word does until it runs, so the checker can't check a word that uses one:

```forth
HELP .ITEM
\ : .ITEM ( cents addr u -- )  TYPE SPACE .PRICE ;
\ Its stack comment couldn't be checked.
```

So a deferred word is for a choice that really is made as the program runs. When a word just needs to be given some code, an execution token on the stack is clearer, since the caller can see it.

## Interfaces

When a program works with several kinds of thing that each do the same few words in their own way, such as stations on a serial port and simulated ones, or alerts printed on the screen and alerts counted in a test, the alternative to an interface is a word that checks which kind it has every time:

```forth
0 CONSTANT ON-SCREEN
1 CONSTANT COUNTED
VARIABLE SEEN
: ALERT ( addr u kind -- )
    CASE
        ON-SCREEN OF  TYPE CR  ENDOF
        COUNTED OF  2DROP 1 SEEN +!  ENDOF
    ENDCASE ;
S" Frost tonight" ON-SCREEN ALERT  \ Frost tonight
```

Every new kind means changing `ALERT`, and every other word that has a `CASE` like it. An interface puts each kind's words together instead, in an implementation of its own, and a word that uses `ALERT` works with any of them:

```forth
INTERFACE
    SELECTOR ALERT ( addr u alerts -- )
END-INTERFACE ALERTS

BEGIN-IMPLEMENTATION PRINTED-ALERTS
    ALERTS IMPLEMENTATION
    : ALERT ( addr u x -- )  DROP TYPE CR ;
END-IMPLEMENTATION

BEGIN-IMPLEMENTATION COUNTED-ALERTS
    ALERTS IMPLEMENTATION
    : ALERT ( addr u counter -- )  1 SWAP +!  2DROP ;
END-IMPLEMENTATION

: FROST ( alerts -- )  S" Frost tonight" ROT ALERT ;
0 PRINTED-ALERTS FROST  \ Frost tonight
VARIABLE SEEN  SEEN COUNTED-ALERTS FROST  SEEN ?  \ 1
```

A selector's stack comment is a contract, so unlike a deferred word, the checker knows what `ALERT` takes and leaves, and checks `FROST` as it checks any other word. The [interfaces guide](Interfaces.md) shows the rest.

An interface is worth it when there are two or more kinds of thing, or one and a stand-in for tests, as the [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather) has. An interface with one implementation and no stand-in is ceremony, and an interface with one selector is often an execution token in disguise.

## Defining words

A defining word, made with `CREATE` and `DOES>`, makes a family of words that each hold some data and do the same thing with it. Units are the classic case, and a defining word makes each one a line:

```forth units.fth
: UNIT ( n "name" -- )  CREATE ,  DOES> ( n -- mg )  @ * ;
1000 UNIT GRAMS
1000000 UNIT KILOGRAMS
: PARCEL ( -- mg )  2 KILOGRAMS 500 GRAMS + ;
```

It works, but the tools can only see what `UNIT` is, not what the words it made are. `HELP` can only say how `GRAMS` was made, and `--check`, which reads a program without running it, doesn't know that `UNIT` defines a word, so it notes each use of one as a word it can't find:

```forth
INCLUDE units.fth
PARCEL .  \ 2500000
HELP GRAMS
\ CREATE GRAMS
```

```console
$ ians-forth --check units.fth
units.fth:4:23: note: KILOGRAMS: Unable to recognize word. [-13]
units.fth:4:37: note: GRAMS: Unable to recognize word. [-13]
```

For a few units, ordinary definitions are just as short to write, and every tool understands them:

```forth plain-units.fth
: GRAMS ( n -- mg )  1000 * ;
: KILOGRAMS ( n -- mg )  1000000 * ;
: PARCEL ( -- mg )  2 KILOGRAMS 500 GRAMS + ;
```

This time `--check` has nothing to say:

```console
$ ians-forth --check plain-units.fth
```

A defining word pays for itself when there are many of its words, or when each one holds data laid out the same way that's more than a number, such as a row of a table, and the words it makes are used where a reader expects them, such as in a file of data. Give the defining word a stack comment for each part, as `UNIT` has one for what it does and one after `DOES>` for what its words do.

## Code that runs while compiling

An immediate word runs while a definition is compiled, and with `POSTPONE` it can put code into the definition, as `IF` and `DO` do. It's tempting to use one to save a call:

```forth
: SQUARED ( n -- n*n )  POSTPONE DUP POSTPONE * ; IMMEDIATE
: HYPOTENUSE2 ( a b -- n )  SQUARED SWAP SQUARED + ;
3 4 HYPOTENUSE2 .  \ 25
```

But `SQUARED` isn't a word that squares anything any more. Its stack comment describes the code it compiles rather than what it does when it runs, it can't be used at the prompt, and it can't be given to a word that takes an execution token:

```forth
3 SQUARED .  \ SQUARED: Only valid inside a definition.
```

An ordinary word does the same thing, works everywhere, and is checked:

```forth
: SQUARED ( n -- n*n )  DUP * ;
: HYPOTENUSE2 ( a b -- n )  SQUARED SWAP SQUARED + ;
3 4 HYPOTENUSE2 .  \ 25
3 SQUARED .  \ 9
```

A call costs little, so measure before you make anything faster, as Ian's Forth itself does. `PROFILE` and `BENCH`, which the [guide to finding bugs](Debugging.md#finding-whats-slow) shows, say whether a word is worth the trouble. Code that runs while compiling earns its place in a parsing word for a little language, which reads the text after it, and in `[IF]` for loading one thing or another, which [Standard Forth and Ian's Forth](Portability.md) uses.
