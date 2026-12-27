As a program grows, its names start to collide: two files each want a helper called `RULE`, or a package brings in a word with the same name as one of yours. A name means whichever word Forth finds first, so when two words share one, which you get depends on what was loaded when. This guide, part of Idiomatic Ian's Forth, is about keeping those names straight: where a program's words go, how a file or a package keeps its helpers to itself and decides what's public, when a family of words is worth a word list of its own, and how not to hide one word with another by accident. It assumes you've read the [tutorial](Tutorial.md), and the [packages guide](Packages.md) covers the rules that this guide builds on.

## Where a program's words go

A program's definitions go in the `FORTH` word list, after the built-in words, and a name finds the newest definition that has it. Defining a word of your own again is silent: the words defined after it use the new one, and the ones defined before keep the old one. That's what makes it easy to try a change at the prompt, but in a program it means two files that each have a helper with the same name change each other's meaning without a warning. Here the report's `RULE` draws a line, and the invoice, loaded after it, has a `RULE` of its own that takes a width:

```forth
: RULE ( -- )  20 0 DO  [CHAR] - EMIT  LOOP CR ;
: .HEADING ( addr u -- )  TYPE CR RULE ;
: RULE ( n -- )  0 DO  [CHAR] = EMIT  LOOP CR ;
: .INVOICE ( -- )  ." Invoice" CR  10 RULE ;
```

`.HEADING` still draws the report's line, since it was compiled before the invoice's `RULE` came along, but any word of the report's defined after this point gets the invoice's.

A helper that only one file needs can keep out of the others' way. Give it a name that says what it's for, such as `REPORT-RULE`, or, for a file with several helpers, keep them out of sight with `PACKAGE`, `PUBLIC` and `END-PACKAGE`, which work in any file, not only in packages:

```forth
PACKAGE REPORT-HELPERS
: RULE ( -- )  20 0 DO  [CHAR] - EMIT  LOOP CR ;
PUBLIC
: .HEADING ( addr u -- )  TYPE CR RULE ;
END-PACKAGE
S" Sales" .HEADING  \ Sales
\ --------------------
```

The words after `PACKAGE` go in a word list of the file's own, `PUBLIC` sends the words after it back to `FORTH`, and `END-PACKAGE` takes the file's word list away again, so `RULE` is gone for everything that follows, and only `.HEADING` can use it.

## A name the built-in words have

A definition with the name of a built-in word gets a warning, since it's usually a clash rather than what you meant:

```forth
: ROUND ( cents -- cents )  50 + 100 / 100 * ;
\ Warning: ROUND replaces a built-in word.
```

Replacing it only changes what the words after it find. The words defined before it, and every package, still get the built-in one, so a program that replaces a word and a package that uses it disagree about what it means. Pick a name that says what your word does instead, which is usually a better name anyway:

```forth
: NEAREST-DOLLAR ( cents -- cents )  50 + 100 / 100 * ;
1249 NEAREST-DOLLAR .  \ 1200
```

`[DEFINED]` or `HELP` before you settle on a name tells you whether it's taken.

## What a package makes public

A package's public words are what the programs that use it depend on, so they're its contract: changing one, by its name, its stack effect or what it does, is a change that can break them, which needs a new major version. Keep them few, and keep everything else private. This package works out what a parcel costs to send, as [Small Words](Factoring.md) does, and only `SHIPPING` is public. Save it as `shipping/shipping.fth`:

```forth shipping/shipping.fth
PACKAGE SHIPPING-HELPERS

: PARCELS ( grams -- n )  1000 / 1+ ;
: ZONES ( km -- n )  10 / 1+ ;

PUBLIC

: SHIPPING ( grams km -- cents )  ZONES 40 *  SWAP PARCELS 250 *  +  5000 MIN ;
\G Leaves what it costs to send a parcel that weighs grams for km kilometers, which is never more than 5000 cents.
\G
\G     2500 35 SHIPPING .  \ 910

END-PACKAGE
```

Each public word has a stack comment and `\G` help, which is what the people who use the package read, rather than its code. `HELP` shows them as it does a built-in word's, so write them as the built-in words' help is written, a sentence to a line, with examples indented four spaces:

```forth
INCLUDE shipping/shipping.fth
HELP SHIPPING
\ SHIPPING ( grams km -- cents )
\ Leaves what it costs to send a parcel that weighs grams for km kilometers, which is never more than 5000 cents.
\ 2500 35 SHIPPING .  \ 910
\ Its stack comment agrees with its code.
[DEFINED] ZONES .  \ 0
```

Name the package's word list of helpers after the package, as `SHIPPING-HELPERS` is, so it's clear whose it is when it shows up in `ORDER`. When a program `REQUIRE`s the package, its public words go in a word list named for it, as the [packages guide](Packages.md#using-packages) explains.

## When one word hides another

`REQUIRE` warns when a package brings in a word that hides another of the same name, or is hidden by one, whether that's another package's word or one the program defined before the `REQUIRE`. A word that the program defines after the `REQUIRE`, though, hides the package's word without a warning, as any later definition does. So if your program `REQUIRE`s its packages at the top of a file, as [Laying Out Source](Layout.md#blank-lines-and-order) has it, check a name before you give it to a word of your own.

The built-in word lists besides `FORTH`, such as `JSON` and `SQL`, warn in the same way once a program uses them. The first time one goes into the search order, it warns about each of the program's words that it hides, and from then on, a definition with the name of one of its words warns as it's made, since the built-in word would be found first wherever that word list is searched:

```forth
: STEP ( n -- n+1 )  1+ ;
ALSO SQL PREVIOUS
\ Warning: STEP in SQL hides STEP in FORTH.
: CHANGES ( -- n )  0 ;
\ Warning: CHANGES has the name of a word in the SQL word list, so ALSO SQL hides it.
```

So a program that never searches `SQL` can have a `STEP` of its own without a warning, and a program that does can rename its word, or keep `SQL` out of the search order while it uses its own.

When two packages that a program needs both have a word with the same name, the one loaded last wins, and the warning says so. If the program needs both, it can give the first one's word a name of its own straight after loading it, before the second package comes in, as in `: HELLO-GREET ( -- )  GREET ;` between `REQUIRE hello` and `REQUIRE loud`, with the two packages from the [packages guide](Packages.md#using-packages) that both have a `GREET`. `HELLO-GREET` was compiled while `GREET` still meant `hello`'s, so it keeps meaning that after `loud` loads.

## A word list of the program's own

Most programs never need a word list of their own: `FORTH` is fine, and packages have theirs. One that's worth it is a little language, whose words belong to the text it reads rather than to the program, and shouldn't be mixed in with the program's own. `VOCABULARY` makes a word list with a name, `ALSO` and `DEFINITIONS` put the language's words in it, and `PREVIOUS` takes it out of the search order again:

```forth
VOCABULARY ROBOT
ALSO ROBOT DEFINITIONS
: LEFT ( -- )  ." turns left " ;
: STEPS ( n -- )  ." walks " . ;
PREVIOUS DEFINITIONS
```

A word that runs something with the robot's words in the search order puts the search order back afterwards, even when what it runs throws, which makes it an `-EXECUTE` word:

```forth
: ROBOT-EXECUTE ( i*x xt -- j*x )  ALSO ROBOT  CATCH  PREVIOUS  THROW ;
: RUN-ROBOT ( addr u -- )  ['] EVALUATE ROBOT-EXECUTE ;
S" 3 STEPS LEFT 1 STEPS" RUN-ROBOT  \ walks 3 turns left walks 1
[DEFINED] LEFT .  \ 0
```

`LEFT` and `STEPS` are only there while a robot's commands run, so they can't clash with anything the rest of the program defines.
