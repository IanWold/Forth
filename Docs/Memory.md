Ian's Forth has no garbage collector. Memory, files and the other things that a program opens stay until something gives them back, as in C, and each word's help says what that is. This guide goes through the three ways that something can last, how to tell which one a word's result has, scopes, which give things back for you when a word ends, even when it throws an exception, and how to hand something on to the word that called yours or to another task. It assumes you've read [Learning Forth](Tutorial.md).

## How long things last

Every word that leaves something to give back says how long it lasts, in a sentence of its help that always has the same shape. There are three answers.

Some things are yours. `SLURP-FILE`'s help says "The string is yours, and lasts until you give it back with FREE." Nothing else gives it back, so a program that forgets to `FREE` it uses more memory with every file it reads:

```forth
S" Hello" S" note.txt" SPIT-FILE
S" note.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello
```

Files, folders and connections are yours in the same way, and the help names the word that closes each, such as `CLOSE-FILE` for the file id that `OPEN-FILE` leaves.

Some things are short-lived. `N>S`, `FORMAT`, `>BASE64` and the other words that work out a string leave one that lasts until your task runs another word that might make a short-lived string, or until the task's word ends. That's long enough to hand it to the next word, which reads it before it makes one of its own, as `>HEX` reads what `UPPER` left here:

```forth
S" abc" UPPER >HEX TYPE  \ 414243
```

It isn't long enough to keep, though. To keep a short-lived string, copy it with `SAVE-MEM`, which leaves a copy that's yours to give back with `FREE`:

```forth
42 N>S SAVE-MEM 2CONSTANT ANSWER
7 N>S TYPE  ANSWER TYPE  \ 742
ANSWER DROP FREE THROW
```

A string variable keeps a copy too, and gives it back with `$FREE`:

```forth
VARIABLE KEPT
42 N>S KEPT $!
7 N>S TYPE  KEPT $@ TYPE  \ 742
KEPT $FREE
```

The words that might make a short-lived string are the ones whose help says they leave one, the ones that run another word or read text as Forth, such as `EXECUTE`, `EVALUATE` and `EACH-LINE`, and any definition that uses one of these. So a word that calls one of your own definitions before it's done with a short-lived string copies the string first. Ian's Forth often keeps a short-lived string for longer than that, but a program can't count on it: `ians-forth --test` gives each one back as soon as its time is up, so a test that uses one too late fails with -9, as the [testing guide](Testing.md#strings-used-too-late) shows.

Each task has short-lived strings of its own, so another task that runs while yours waits can't change them, and a wait doesn't end one. `FREE` knows a short-lived string from one that's yours, and gives -60 rather than give it back, which `THROW` reports as "FREE failed.":

```forth
42 N>S DROP FREE .  \ -60
42 N>S DROP FREE THROW  \ FREE failed.
```

The strings that `S"` and `S\"` leave outside a definition have places of their own, and last until your task has read eight more of them, so a few typed at the prompt can be used together. One inside a definition lasts as long as the definition does.

The rest belong to something else, and last as long as it does. `$@`'s string is the variable's, so it lasts until the next `$!`, `$+!` or `$FREE` on that variable. The line that `EACH-LINE` gives a word lasts until the word finishes, since the next line goes in the same place, and so do the key that `EACH-KEY` gives and the path that `EACH-JSON` gives. A part of a string, such as what `/STRING`, `TRIM` and `SLICE` leave, is part of the string it came from, and lasts as long as that one does. A few strings last as long as the program, such as the arguments that `ARG` reads.

## Which is which

Whatever a word reads from outside the program, from a file, the network, another program or a channel, is yours, since it can be any size. A short name or setting read from outside, such as what `GETENV` or `HOSTNAME` leaves, is short-lived instead, since it can't be large. Whatever it works out from strings that you gave it is short-lived, so `FORMAT`, `>HEX`, `GZIP` and `TABULATE` leave strings that you don't give back. `>STRING-EXECUTE` is yours, though, since what a word prints can be any size too.

Handles are yours as well. A handle is a number that stands for something Ian's Forth keeps for you, such as a table, a scanner, a JSON document or a channel, and `FREE` gives back the handle and everything in it.

Memory that C uses is yours too, but it comes from `NATIVE-ALLOCATE` and goes back with `NATIVE-FREE` rather than `FREE`, as [Calling C](CallingC.md) explains.

## Scopes

Giving something back as soon as you've used it works until a word in between throws an exception, and then the `FREE` never runs. `SCOPE-EXECUTE` runs a word, and when the word ends, whether it returns or throws, gives back what `FREE-LATER` and `CLOSE-LATER` registered inside it, as Go's `defer` does at the end of a function. Each leaves a registration, a number for what it registered, which a word drops when it has no other use for it. Register something as soon as you have it, and it's given back however the word ends:

```forth
: SAME-FILE? ( addr1 u1 addr2 u2 -- flag )
    SLURP-FILE OVER FREE-LATER DROP  2SWAP SLURP-FILE OVER FREE-LATER DROP  COMPARE 0= ;
S" note.txt" S" note.txt" ' SAME-FILE? SCOPE-EXECUTE .  \ -1
```

If the second file is missing, the second `SLURP-FILE` throws, and the first file's string is still given back.

A word that needs two short-lived strings at once copies the first with `SAVE-MEM` and registers the copy, so that making the second can't end the first:

```forth
: SAME-HASH? ( addr1 u1 addr2 u2 -- flag )
    2SWAP SHA256 SAVE-MEM  OVER FREE-LATER DROP
    2SWAP SHA256 COMPARE 0= ;
S" one" S" one" ' SAME-HASH? SCOPE-EXECUTE .  \ -1
```

`EXECUTE-LATER` registers any word, with the value to give it, for something that a word other than `FREE` or `CLOSE-FILE` gives back, such as a folder that `CLOSE-DIR` closes. What's registered is given back newest first:

```forth
: COUNTDOWN ( -- )  1 ['] . EXECUTE-LATER DROP  2 ['] . EXECUTE-LATER DROP  3 . ;
' COUNTDOWN SCOPE-EXECUTE  \ 3 2 1
```

`DELETE-LATER` registers a file or folder to delete, for a temporary file that has to outlast the word that made it, such as one that a word hands on to its caller:

```forth
: DRAFT ( -- )  S" draft.txt" DELETE-LATER DROP  S" Half done" S" draft.txt" SPIT-FILE ;
' DRAFT SCOPE-EXECUTE  S" draft.txt" FILE-EXISTS? .  \ 0
```

Outside any `SCOPE-EXECUTE`, the whole program is the scope, so what's registered at the prompt, or outside a definition in a file, is given back when the program ends. A task's word is a scope of its own, so what a task registers is given back when its word ends.

## Opening something for a word

Most things that one word gives back have a word that opens one, runs another word with it on top of the stack, and gives it back when that word ends, built on `SCOPE-EXECUTE`. `OPEN-FILE-EXECUTE` opens a file and closes it afterwards:

```forth
: .NOTE ( fileid -- )  [: TYPE CR ;] EACH-LINE ;
S" note.txt" R/O ' .NOTE OPEN-FILE-EXECUTE  \ Hello
```

The name says which: a word named for an opening word with `-EXECUTE` after it opens what that word opens, runs your word with it, and gives it back, so `ALLOCATE-EXECUTE` gives back what `ALLOCATE` reserved, and `TABLE-EXECUTE`, `SCANNER-EXECUTE` and `S>JSON-EXECUTE` free what `TABLE`, `SCANNER` and `S>JSON` make. `ALLOCATE-EXECUTE` takes a number of cells:

```forth
: SUM-OF-TWO ( addr -- n )  3 OVER !  4 OVER CELL+ !  DUP @ SWAP CELL+ @ + ;
2 ' SUM-OF-TWO ALLOCATE-EXECUTE .  \ 7
```

`TEMP-FILE-EXECUTE` and `TEMP-DIR-EXECUTE` make a temporary file or folder for the word, and delete it, with everything in it, when the word ends. The [parser tutorial](Parser.md#putting-it-together) uses `SCANNER-EXECUTE` to give back its scanner even when the text has a mistake in it. The word only borrows what it's given, since it's closed or given back as the word ends, so the word mustn't keep it or return it.

## Handing something on

A word that opens something in a scope of its own, so that it's given back if the word fails, can still return it. `HAND-OVER` takes the registration and moves it to the scope around this one once this one returns, so the caller's scope gives it back instead:

```forth
: OPEN-NOTES ( -- fileid )  S" notes.txt" W/O CREATE-FILE THROW  DUP CLOSE-LATER HAND-OVER  S" Notes" 2 PICK WRITE-LINE THROW ;
: NOTE-TWICE ( -- )  ['] OPEN-NOTES SCOPE-EXECUTE  S" More" ROT WRITE-LINE THROW ;
' NOTE-TWICE SCOPE-EXECUTE
S" notes.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW
\ Notes
\ More
```

If `OPEN-NOTES` throws after its `HAND-OVER`, as it would if the disk were full, the file is closed there with everything else that the scope registered, so the caller never gets a file that nobody will close.

A text layer over a file, from `OPEN-TEXT`, takes a `HAND-OVER` for each, and both move or neither does. They keep their order, so the caller's scope closes the layer before the file beneath it:

```forth
: OPEN-MENU ( -- fileid )
    S" menu.txt" R/O OPEN-FILE THROW  DUP CLOSE-LATER HAND-OVER
    UTF8 OPEN-TEXT THROW  DUP CLOSE-LATER HAND-OVER ;
: .MENU ( -- )  ['] OPEN-MENU SCOPE-EXECUTE  PAD 80 ROT READ-FILE THROW  PAD SWAP TYPE ;
S" café" S" menu.txt" SPIT-FILE
' .MENU SCOPE-EXECUTE  \ café
```

`DISMISS` cancels a registration instead, for something that a word gives back itself or keeps for good. Dismiss one before giving the thing back with `FREE`, or the scope gives it back a second time:

```forth
: SCORES ( -- addr )  10 ALLOCATE THROW  DUP FREE-LATER  42 2 PICK !  DISMISS ;
' SCORES SCOPE-EXECUTE  DUP @ .  FREE THROW  \ 42
```

`HAND-OVER` and `DISMISS` throw -300 for a registration that was already given back or dismissed, and -301 for one that isn't from this scope, such as a number that was never a registration. `HAND-OVER` also throws -301 at the top of a task's word or the program, where no scope encloses this one. The message names the registration:

```forth
: DISMISS-TWICE ( -- )  0 ['] DROP EXECUTE-LATER  DUP DISMISS  DISMISS ;
' DISMISS-TWICE SCOPE-EXECUTE  \ SCOPE-EXECUTE: DISMISS-TWICE: DISMISS: Registration 13 was already released or dismissed.
```

## Tasks

A table, a vector or another handle that one task sends to another, through a channel or otherwise, is the receiving task's to give back from then on. Here the kitchen gives back the ticket once it has read the order on it:

```forth
1 CHANNEL VALUE ORDERS
: COOK ( -- )  ORDERS RECEIVE DROP  DUP FREE-LATER DROP  S" soup" ROT TABLE@ DROP . ;
TASK KITCHEN  KITCHEN CONSTRUCT  ' COOK KITCHEN START-TASK
TABLE VALUE TICKET  3 S" soup" TICKET TABLE!
TICKET ORDERS SEND  PAUSE  \ 3
ORDERS FREE THROW
```

A task that registered a table in a scope would give it back as the scope ended, maybe while the other task still reads it. `GIVE` moves the registration to the other task at once, and that task gives it back when its word ends, whether it returns, throws or is cancelled:

```forth
1 CHANNEL VALUE TICKETS
: GRILL-ONE ( -- )  TICKETS RECEIVE DROP  S" burger" ROT TABLE@ DROP . ;
TASK GRILL  GRILL CONSTRUCT  ' GRILL-ONE GRILL START-TASK
: SEND-TICKET ( -- )  TABLE  DUP FREE-LATER GRILL GIVE  2 S" burger" 3 PICK TABLE!  TICKETS SEND ;
' SEND-TICKET SCOPE-EXECUTE  GRILL JOIN  \ 2
TICKETS FREE THROW
```

`GIVE` throws -302 if the task hasn't started or has already ended, and then the registration stays where it was, so its scope still gives it back. The grill has finished its one ticket, so it can't take another:

```forth
: LATE-TICKET ( -- )  TABLE FREE-LATER GRILL GIVE ;
' LATE-TICKET SCOPE-EXECUTE  \ SCOPE-EXECUTE: LATE-TICKET: GIVE: GRILL isn't running, so it can't take registration 16.
```

Strings go from task to task as copies, as `SEND$` sends them, so each task gives back its own. A short-lived string never goes to another task as it is, since it ends once your task makes another, so send it with `SEND$`, or copy it with `SAVE-MEM` and `GIVE` the copy's registration.

## After it's given back

Once `FREE` has given memory back, its address stays wrong for good. Ian's Forth never hands out the same address twice, so a word that uses an old one throws -9, "Invalid address.", rather than reading whatever was allocated after it, and `FREE` and `RESIZE` refuse it:

```forth
100 ALLOCATE THROW VALUE SCORES
SCORES FREE THROW
100 ALLOCATE THROW VALUE TOTALS
SCORES TOTALS = .  \ 0
SCORES ' @ CATCH NIP .  \ -9
SCORES @  \ @: Invalid address.
SCORES FREE .  \ -60
TOTALS FREE THROW
```

That's where these addresses differ from C's. C's `malloc` gives a freed address to the next block that fits, so a pointer kept after `free` quietly reads someone else's data. An address from `ALLOCATE` is a number that Ian's Forth checks each time it's used, rather than a place in the computer's memory, so C can't use one, and memory from `NATIVE-ALLOCATE`, which C can use, follows C's rules instead. It works the same for handles: a table that's been given back stays given back, even once another table has been made.

There's a limit, but it's far off. When no address is left, `ALLOCATE` gives -59, as it does when the computer has no memory to give, and that takes about 8,000 years of a program doing nothing but allocating and freeing blocks of one cell, or about 60 years for blocks of 256 cells. `RESIZE` makes a block bigger or smaller in place, so its address never changes either.

## Finding what's left

`ians-forth --test` lists the memory that each test file left allocated and the files it left open, with the word that made each, as the [testing guide](Testing.md#what-the-tests-leave-behind) shows. A word that forgets to give something back still passes its tests, so that list is where it shows up. What was handed over or given isn't listed, since its new scope or task gives it back, but what was dismissed and never given back is.
