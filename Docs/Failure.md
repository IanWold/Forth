Every program meets things that go wrong: a key that isn't in a table, a file that isn't there, a number out of range. When your words fail in the same few ways that Ian's Forth's own words do, whoever calls them knows what to check. This guide, part of Idiomatic Ian's Forth, is about failing well: choosing between a flag, an ior and an exception, catching an error only where something can be done about it, leaving nothing half done when a word fails partway, and giving back what a word opened, whether it fails or not. It assumes you've read the [tutorial](Tutorial.md), and [Memory and Resources](Memory.md) explains the words for giving things back.

## How a word fails

[Design Principles](Design.md#how-words-fail) gives the rule that Ian's Forth's words follow, and it works for a program's words too. Something that may simply not be there, such as a key in a table or a number in some text, gives a flag, and the word's name ends in `?`. Something outside the program, such as a file or a connection, gives an ior, since it can fail at any time. And a mistake, such as an argument out of range or something missing that the program counted on, throws an exception.

A word that leaves a special number when something isn't there, rather than a flag, leaves its callers a number they have to remember to check. Here a price of -1 means the item has no price, and a basket that forgets to check comes out a cent cheaper:

```forth
TABLE VALUE PRICES
250 S" bread" PRICES TABLE!
120 S" roll" PRICES TABLE!
: PRICE ( addr u -- cents )  PRICES TABLE@ 0= IF  DROP -1  THEN ;
: BASKET ( -- cents )  S" bread" PRICE  S" cake" PRICE + ;
BASKET .  \ 249
```

With a flag, the caller has to decide what a missing price means. A basket that needs every price says so with a word that throws, and a word that can carry on without one uses the flag:

```forth
S" Requires a price for every item." EXCEPTION CONSTANT UNPRICED
: PRICE? ( addr u -- cents flag )  PRICES TABLE@ ;
: PRICE ( addr u -- cents )  PRICE? 0= IF  UNPRICED THROW  THEN ;
: BASKET ( -- cents )  S" bread" PRICE  S" cake" PRICE + ;
' BASKET CATCH UNPRICED = .  \ -1
```

A word leaves the same number of items whether it succeeds or not, as `PRICE?` leaves a price of 0 and a false flag, so a caller's stack is the same shape either way. And a word that leaves an ior, as `READ-LINE` does, usually has callers in the middle of the program that throw it straight away with `THROW`, and only the word that can do something about it catches it.

Throwing the ior straight away keeps what went wrong, too. The word that left it remembers why it failed, and `THROW` in the same definition throws that, so the message says which file wasn't there, or what was wrong with what it read, rather than only that `OPEN-FILE` failed:

```forth
: .FIRST-RECIPE ( -- )  S" no-such-recipes.txt" R/O OPEN-FILE THROW  >R  PAD 80 R@ READ-LINE THROW DROP  PAD SWAP TYPE  R> CLOSE-FILE THROW ;
' .FIRST-RECIPE CATCH ERROR$ TYPE  \ File not found: no-such-recipes.txt
```

That lasts as a caught error does, until the definition ends or starts a `CATCH`. A definition that ends with the ior on top of the stack passes it to its caller. A word of your own that opens a file then fails the way `OPEN-FILE` does:

```forth
: OPEN-RECIPES ( -- fileid ior )  S" no-such-recipes.txt" R/O OPEN-FILE ;
: .RECIPES ( -- )  OPEN-RECIPES THROW  CLOSE-FILE THROW ;
' .RECIPES CATCH ERROR$ TYPE  \ File not found: no-such-recipes.txt
```

`IOR$` gives an ior a reason of your own. The word's callers then throw it the same way:

```forth
: OPEN-RECIPE ( n -- fileid ior )
    DUP 1 10 WITHIN IF  S" recipe-%d.txt" FORMAT R/O OPEN-FILE EXIT  THEN
    S" Requires a recipe from 1 to 9, not %d." FORMAT  0 -24 2SWAP IOR$ ;
: .TWELFTH ( -- )  12 OPEN-RECIPE THROW  CLOSE-FILE THROW ;
' .TWELFTH CATCH ERROR$ TYPE  \ Requires a recipe from 1 to 9, not 12.
```

## Errors of your own

An error the program can make gets a number of its own from `EXCEPTION`, with a message, in a constant named for what went wrong, as `UNPRICED` is. Then the message is what's printed when nothing catches it, and a `CATCH` can tell it apart from every other error.

When the message should say which value was wrong, `THROW$` throws the number with a message made as the program runs. Here `PRICE` says which item has no price, and the error is still `UNPRICED`, so a `CATCH` tells it apart as before:

```forth
: PRICE ( addr u -- cents )  2DUP PRICE? IF  NIP NIP  ELSE  DROP  S" Requires a price for %s." FORMAT  UNPRICED -ROT THROW$  THEN ;
: BASKET ( -- cents )  S" bread" PRICE  S" cake" PRICE + ;
' BASKET CATCH DUP UNPRICED = .  ERROR$ TYPE  \ -1 Requires a price for cake.
```

[Reporting Errors](ReportingErrors.md) shows both words, and what Ian's Forth prints when nothing catches the error.

## Catching an error

Catch an error only where something can be done about it: trying again, using a default, carrying on with the next item, or saying what the program was doing when it failed. A `CATCH` that throws an error of its own in place of the one it caught loses the reason:

```forth
S" Unable to load the recipes." EXCEPTION CONSTANT NO-RECIPES
: LOAD-RECIPES ( -- )  S" recipes.txt" SLURP-FILE  DROP FREE THROW ;
: SETUP ( -- )  ['] LOAD-RECIPES CATCH IF  NO-RECIPES THROW  THEN ;
' SETUP CATCH ERROR$ TYPE  \ Unable to load the recipes.
```

`THROW$`, given the number of the error just caught, puts what the program was doing in front of it, and keeps the error's number, its reason and where it happened:

```forth
: SETUP ( -- )  ['] LOAD-RECIPES CATCH ?DUP IF  S" Unable to load the recipes." THROW$  THEN ;
' SETUP CATCH ERROR$ TYPE  \ Unable to load the recipes: File not found: recipes.txt
```

An ior isn't an error that was caught, so `THROW$` straight after `OPEN-FILE` throws a new error with only its own message, where `THROW` would say which file wasn't there.

A `CATCH` that catches every error should throw -299 again, which is how a task is cancelled, so that cancelling still works, as [Concurrent Programs](Concurrency.md#cancelling-and-deadlines) shows.

## Failing partway

A word that changes several things, and can fail in between, can leave some of them changed. Here a transfer pays into savings and then takes the money out of checking, which fails when there isn't enough, so the money that went into savings came from nowhere:

```forth
VARIABLE CHECKING
VARIABLE SAVINGS
S" Requires enough money in the account." EXCEPTION CONSTANT OVERDRAWN
: WITHDRAW ( n addr -- )  2DUP @ > IF  OVERDRAWN THROW  THEN  SWAP NEGATE SWAP +! ;
: TRANSFER ( n -- )  DUP SAVINGS +!  CHECKING WITHDRAW ;
100 CHECKING !  0 SAVINGS !
500 ' TRANSFER CATCH NIP OVERDRAWN = .  SAVINGS ?  \ -1 500
```

The step that can fail goes first, and the steps that can't come after it, so a failure leaves nothing changed:

```forth
: TRANSFER ( n -- )  DUP CHECKING WITHDRAW  SAVINGS +! ;
0 SAVINGS !
500 ' TRANSFER CATCH NIP OVERDRAWN = .  SAVINGS ?  \ -1 0
60 TRANSFER  SAVINGS ? CHECKING ?  \ 60 40
```

When the order can't be changed, such as when a word writes a file that a reader might see half written, it can do the work somewhere else first, such as in a temporary file, and make the change with one step that can't fail partway, such as `RENAME-FILE`. And a word's help says what's left after it fails, as `BIN`'s says that writing a character above 255 to a file opened with it throws and writes nothing.

## Who owns what

Each thing a word opens or allocates has one owner, who gives it back, and every word that leaves something says in its help who that is, and how. Give a thing back with a scope, which gives it back however the word ends. To see why, save this as `poem.txt`:

```text poem.txt
Shall I compare thee
to a summer day
Thou art more lovely and more temperate
```

This `LONGEST` opens the file, finds the length of its longest line, and closes it at the end, so if anything in between throws, the file stays open:

```forth
: LONGEST ( addr u -- u )
    R/O OPEN-FILE THROW  >R
    0 R@ [: NIP MAX ;] EACH-LINE
    R> CLOSE-FILE THROW ;
S" poem.txt" LONGEST .  \ 39
```

Register the release as soon as there's something to release, with `FREE-LATER`, `CLOSE-LATER` or `EXECUTE-LATER` inside `SCOPE-EXECUTE`, or use the word that opens the thing for another word and gives it back afterwards, such as `OPEN-FILE-EXECUTE`. Then the word that does the work only gets the file, and can't forget to close it:

```forth
: LONGEST-IN ( fileid -- u )  0 SWAP [: NIP MAX ;] EACH-LINE ;
: LONGEST ( addr u -- u )  R/O ['] LONGEST-IN OPEN-FILE-EXECUTE ;
S" poem.txt" LONGEST .  \ 39
```

`LONGEST-IN` takes a file id, so it works as well on a string read as a file with `S>FILE`, which is how a test gives it lines without a file on the disk, as [The Shape of a Program](Programs.md) shows.

A word that wraps something it was given, as `OPEN-GUNZIP` wraps a file id, doesn't take it over, so whoever opened it still closes it. Something a program sends to another task, through a channel or otherwise, is the other task's to give back from then on, and `GIVE` moves a scope's registration of it there. And a short-lived string, such as what `N>S` or `FORMAT` leaves, belongs to no one, and lasts until its task runs another word that might make one, so a word copies it with `SAVE-MEM` or into a string variable before it keeps it. `ians-forth --test` lists what each file of tests left allocated or open, which is where a word that forgets shows up.
