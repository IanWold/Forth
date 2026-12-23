Ian's Forth has no garbage collector. Memory, files and the other things that a program opens stay until something gives them back, as in C, and each word's help says what that is. This guide goes through the three ways that something can last, how to tell which one a word's result has, and scopes, which give things back for you when a word ends, even when it throws an exception. It assumes you've read the [tutorial](Tutorial.md).

## How long things last

Every word that leaves something to give back says how long it lasts, in a sentence of its help that always has the same shape. There are three answers.

Some things are yours. `SLURP-FILE`'s help says "The string is yours, and lasts until you give it back with FREE." Nothing else gives it back, so a program that forgets to `FREE` it uses more memory with every file it reads:

```forth
S" Hello" S" note.txt" SPIT-FILE
S" note.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello
```

Files, folders and connections are yours in the same way, and the help names the word that closes each, such as `CLOSE-FILE` for the file id that `OPEN-FILE` leaves.

Some things are short-lived. `N>S`, `FORMAT`, `>BASE64` and the other words that work out a string leave it in one of eight places that a task takes in turn, so it lasts until the task has made eight more short-lived strings, or until the task's word ends. That's plenty for handing it to the next word, but not for keeping it:

```forth
42 N>S 2CONSTANT ANSWER
ANSWER TYPE  \ 42
: EIGHT-MORE ( -- )  8 0 DO  I N>S 2DROP  LOOP ;
EIGHT-MORE  ANSWER TYPE  \ 72
```

The last of the eight, `7`, went where the `4` was. To keep a short-lived string, copy it somewhere that lasts, such as a string variable:

```forth
VARIABLE KEPT
42 N>S KEPT $!
EIGHT-MORE  KEPT $@ TYPE  \ 42
KEPT $FREE
```

Each task has eight places of its own, so another task that runs while yours waits can't change your strings. `FREE` knows a short-lived string from one that's yours, and gives -60 rather than give it back:

```forth
42 N>S DROP FREE .  \ -60
```

The rest belong to something else, and last as long as it does. `$@`'s string is the variable's, so it lasts until the next `$!`, `$+!` or `$FREE` on that variable. The line that `EACH-LINE` gives a word lasts until the word finishes, since the next line goes in the same place.

## Which is which

Whatever a word reads from outside the program, from a file, the network, another program or a channel, is yours, since it can be any size. A short name or setting read from outside, such as what `GETENV` or `HOSTNAME` leaves, is short-lived instead, since it can't be large. Whatever it works out from strings that you gave it is short-lived, so `FORMAT`, `>HEX`, `GZIP` and `TABULATE` leave strings that you don't give back. `>STRING-EXECUTE` is yours, though, since what a word prints can be any size too.

Handles are yours as well. A handle is a number that stands for something Ian's Forth keeps for you, such as a table, a scanner, a JSON document or a channel, and `FREE` gives back the handle and everything in it.

Memory that C uses is yours too, but it comes from `NATIVE-ALLOCATE` and goes back with `NATIVE-FREE` rather than `FREE`, as [Calling C](CallingC.md) explains.

## Scopes

Giving something back as soon as you've used it works until a word in between throws an exception, and then the `FREE` never runs. `SCOPE-EXECUTE` runs a word, and when the word ends, whether it returns or throws, gives back what `FREE-LATER` and `CLOSE-LATER` registered inside it, as Go's `defer` does at the end of a function. Register something as soon as you have it, and it's given back however the word ends:

```forth
: SAME-FILE? ( addr1 u1 addr2 u2 -- flag )
    SLURP-FILE OVER FREE-LATER  2SWAP SLURP-FILE OVER FREE-LATER  COMPARE 0= ;
S" note.txt" S" note.txt" ' SAME-FILE? SCOPE-EXECUTE .  \ -1
```

If the second file is missing, the second `SLURP-FILE` throws, and the first file's string is still given back.

`EXECUTE-LATER` registers any word, with the value to give it, for something that a word other than `FREE` or `CLOSE-FILE` gives back, such as a folder that `CLOSE-DIR` closes. What's registered is given back newest first:

```forth
: COUNTDOWN ( -- )  1 ['] . EXECUTE-LATER  2 ['] . EXECUTE-LATER  3 . ;
' COUNTDOWN SCOPE-EXECUTE  \ 3 2 1
```

Outside any `SCOPE-EXECUTE`, the whole program is the scope, so what's registered at the prompt, or outside a definition in a file, is given back when the program ends. A task's word is a scope of its own, so what a task registers is given back when its word ends.

## Opening something for a word

Most things that one word gives back have a word that opens one, runs another word with it on top of the stack, and gives it back when that word ends, built on `SCOPE-EXECUTE`. `OPEN-FILE-EXECUTE` opens a file and closes it afterwards:

```forth
: .NOTE ( fileid -- )  [: TYPE CR ;] EACH-LINE ;
S" note.txt" R/O ' .NOTE OPEN-FILE-EXECUTE  \ Hello
```

`CREATE-FILE-EXECUTE`, `ALLOCATE-EXECUTE`, `TABLE-EXECUTE`, `VECTOR-EXECUTE`, `SCANNER-EXECUTE` and `S>JSON-EXECUTE` work the same way, and so do the others whose names end in `-EXECUTE` after an opening word's name. The [parser tutorial](Parser.md#putting-it-together) uses `SCANNER-EXECUTE` to give back its scanner even when the text has a mistake in it.

## Tasks

A table, a vector or another handle that one task sends to another, through a channel or otherwise, is the receiving task's to give back from then on. Here the kitchen gives back the ticket once it has read the order on it:

```forth
1 CHANNEL VALUE ORDERS
: COOK ( -- )  ORDERS RECEIVE DROP  DUP FREE-LATER  S" soup" ROT TABLE@ DROP . ;
TASK KITCHEN  KITCHEN CONSTRUCT  ' COOK KITCHEN START-TASK
TABLE VALUE TICKET  3 S" soup" TICKET TABLE!
TICKET ORDERS SEND  PAUSE  \ 3
ORDERS FREE THROW
```

Strings go from task to task as copies, as `SEND$` sends them, so each task gives back its own.

## After it's given back

Once `FREE` has given memory back, its address stays wrong for good. Ian's Forth never hands out the same address twice, so a word that uses an old one throws -9 rather than reading whatever was allocated after it, and `FREE` and `RESIZE` refuse it:

```forth
100 ALLOCATE THROW VALUE SCORES
SCORES FREE THROW
100 ALLOCATE THROW VALUE TOTALS
SCORES TOTALS = .  \ 0
SCORES ' @ CATCH NIP .  \ -9
SCORES FREE .  \ -60
TOTALS FREE THROW
```

That's where these addresses differ from C's. C's `malloc` gives a freed address to the next block that fits, so a pointer kept after `free` quietly reads someone else's data. An address from `ALLOCATE` is a number that Ian's Forth checks each time it's used, rather than a place in the computer's memory, so C can't use one, and memory from `NATIVE-ALLOCATE`, which C can use, follows C's rules instead. It works the same for handles: a table that's been given back stays given back, even once another table has been made.

There's a limit, but it's far off. When no address is left, `ALLOCATE` gives -59, as it does when the computer has no memory to give, and that takes about 8,000 years of a program doing nothing but allocating and freeing blocks of one cell, or about 60 years for blocks of 256 cells. `RESIZE` makes a block bigger or smaller in place, so its address never changes either.

## Finding what's left

`ians-forth --test` lists the memory that each test file left allocated and the files it left open, with the word that made each, as the [testing guide](Testing.md#what-the-tests-leave-behind) shows. A word that forgets to give something back still passes its tests, so that list is where it shows up.
