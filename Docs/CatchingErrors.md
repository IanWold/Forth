This is the seventh part of Learning Forth. The program in [the sixth part](Organizing.md) did the same thing every time it ran, but a program that reads files and takes input meets things that go wrong: a file that isn't there, a line that isn't a number, a value out of range. This part is about what Forth does then, with exceptions, flags and iors, and about something that matters more in Forth than in a language with a garbage collector, which is giving back what a program opens, whether it fails or not.

## Throwing and catching

An exception in Forth is a number. `THROW` throws one, and `CATCH` runs a word from its xt, and leaves 0 if the word finished, or the number of the exception it threw. Here's division by zero, which is exception -10, caught:

```forth
10 2 ' / CATCH .  .  \ 0 5
10 0 ' / CATCH .  \ -10
DEPTH .  \ 2
2DROP
```

When the word throws, `CATCH` puts the stack back to the depth it had before, so the two numbers that `/` took are back as two items, though not necessarily the same ones, and the caller knows how many to drop. `ERROR$` leaves the message of the error just caught:

```forth
10 0 ' / CATCH  ERROR$ TYPE  2DROP  \ Division by zero.
```

That's the same idea as `try` and `catch` in most languages, in the shape of a word: what's tried is an xt, and what's caught is a number to test, much as a function in Go returns an error to check. An exception that nothing catches prints its error, as [the first part](Tutorial.md#finding-mistakes) showed, and goes back to the prompt, or ends a program with exit status 1. `0 THROW` does nothing, which is what makes `THROW` handy after a word that leaves 0 when it worked. [Errors](Errors.md) lists every exception and what to do about it.

## Errors of your own

An error that the program can make gets a number of its own from `EXCEPTION`, with a message, in a constant named for what went wrong. Then its message is what's printed when nothing catches it, and a `CATCH` can tell it apart from every other error:

```forth
S" Requires a percentage from 0 to 100." EXCEPTION CONSTANT NOT-A-PERCENTAGE
: PERCENTAGE ( n -- n )  DUP 0 101 WITHIN 0= IF  NOT-A-PERCENTAGE THROW  THEN ;
50 PERCENTAGE .  \ 50
150 ' PERCENTAGE CATCH NOT-A-PERCENTAGE = .  \ -1
DROP
```

`WITHIN` is true for a number from the first number up to the second, not including it. When the message should say which value was wrong, `THROW$` throws a number with a message made as the program runs, such as one that `FORMAT` fills in:

```forth
: PERCENTAGE ( n -- n )
    DUP 0 101 WITHIN IF  EXIT  THEN
    NOT-A-PERCENTAGE OVER S" Requires a percentage from 0 to 100, not %d." FORMAT THROW$ ;
150 ' PERCENTAGE CATCH ERROR$ TYPE  \ Requires a percentage from 0 to 100, not 150.
DROP
```

## Flags, iors and exceptions

Not everything that doesn't work is an exception, and Ian's Forth's words fail in one of three ways, depending on what went wrong.

Something that may simply not be there, such as a number in some text or a key in a table, gives a flag, and the word's name usually ends in `?`. `S>N?` reads a number from a string, and leaves a true flag when it found one:

```forth
S" 42" S>N? . .  \ -1 42
S" forty" S>N? . .  \ 0 0
```

Something outside the program, such as a file or a connection, can fail at any time, and gives an ior, which is 0 if it worked, or the number of an exception if it didn't. `OPEN-FILE` leaves a file id and an ior:

```forth
S" missing.txt" R/O OPEN-FILE . .  \ -69 0
```

Most of the time, the word that gets an ior throws it straight away with `THROW`, which does nothing when it's 0, and the program carries on. The message says which file it was, since `OPEN-FILE` remembers why it failed:

```forth
: OPEN-NOTES ( -- fileid )  S" missing.txt" R/O OPEN-FILE THROW ;
' OPEN-NOTES CATCH ERROR$ TYPE  \ File not found: missing.txt
```

And a mistake in the program, such as an argument out of range, throws an exception, as `PERCENTAGE` does. Either way, a word leaves the same number of items whether it works or not, as `S>N?` leaves 0 and a false flag, so a caller's stack is the same shape both ways. [Design Principles](Design.md#how-words-fail) gives the rule, and [Errors and Resources](Failure.md) shows how a program's own words follow it.

Catch an error only where something can be done about it, such as using a default, trying again, carrying on with the next item, or saying what the program was doing when it failed. Everywhere else, let it go, and the error that reaches the top says what went wrong and where.

## Who owns what

Ian's Forth has no garbage collector. Memory from `ALLOCATE`, files from `OPEN-FILE`, and the other things a program opens stay until something gives them back, as in C, and each word that leaves one says in its help who gives it back. `SLURP-FILE` reads a whole file into a string, and its help says "The string is yours, and lasts until you give it back with FREE." Save this as `todo.txt`:

```text todo.txt
Buy milk
Water the plants
Call the plumber about the sink
```

Reading it leaves a string that's ours, so we give it back once we've used it:

```forth
S" todo.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Buy milk
\ Water the plants
\ Call the plumber about the sink
```

Not everything is yours. A string that `FORMAT` leaves is short-lived, and lasts only until another word that might make one runs, so a word that wants to keep it copies it. The line that `EACH-LINE` gives a word belongs to `EACH-LINE`, and lasts until the word finishes. [Memory and Resources](Memory.md#how-long-things-last) goes through how long each kind of thing lasts, and how to tell which one a word's result is.

## Scopes

Giving something back straight after using it works until a word in between throws, and then the `FREE` or the `CLOSE-FILE` never runs. That's the problem `finally`, `defer` and `with` solve in other languages, and Ian's Forth's answer is a scope. `SCOPE-EXECUTE` runs a word, and when the word ends, whether it returns or throws, gives back what `FREE-LATER` and `CLOSE-LATER` registered inside it, as Go's `defer` does at the end of a function. Each leaves a number for what it registered, which a word drops when it has no other use for it:

```forth
: .SHOUTED ( addr u -- )  SLURP-FILE  OVER FREE-LATER DROP  UPPER TYPE ;
S" todo.txt" ' .SHOUTED SCOPE-EXECUTE  \ BUY MILK
\ WATER THE PLANTS
\ CALL THE PLUMBER ABOUT THE SINK
```

`UPPER` leaves the string in capitals. If it threw, the file's string would still be given back, since `FREE-LATER` registered it as soon as there was a string to give back.

Most things that one word gives back have a word that opens one, runs another word with it, and gives it back afterwards, built on a scope, so a program rarely needs `SCOPE-EXECUTE` itself. `OPEN-FILE-EXECUTE` opens a file, runs a word with its file id, and closes it however the word ends. This counts the lines in a file:

```forth
: LINES-IN ( fileid -- n )  0 SWAP [: 2DROP 1+ ;] EACH-LINE ;
: COUNT-LINES ( addr u -- n )  R/O ['] LINES-IN OPEN-FILE-EXECUTE ;
S" todo.txt" COUNT-LINES .  \ 3
```

`LINES-IN` only borrows the file id, and never has to close it, so it can't forget to, and it works as well on any file id, such as a string read as a file with `S>FILE`. When the file isn't there, `OPEN-FILE-EXECUTE` throws, and there's nothing to close:

```forth
S" nothing.txt" ' COUNT-LINES CATCH ERROR$ TYPE  \ File not found: nothing.txt
2DROP
```

Tests are where a word that forgets shows up, since `ians-forth --test` lists what each file of tests left allocated or open.

## Exercises

Write `SAFE-DIVIDE ( n1 n2 -- n3 )`, which leaves 0 rather than throwing when it divides by zero.

<details>
<summary>Solution</summary>

When `/` throws, `CATCH` leaves two items in place of the two numbers, and an exception's number, which is true:

```forth
: SAFE-DIVIDE ( n1 n2 -- n3 )  ['] / CATCH IF  2DROP 0  THEN ;
10 2 SAFE-DIVIDE .  \ 5
10 0 SAFE-DIVIDE .  \ 0
```

</details>

---

Write `READ-PERCENTAGE ( addr u -- n )`, which reads a percentage from a string, and throws an error of its own when the string isn't a number, with the string in the message.

<details>
<summary>Solution</summary>

`%s` puts a string into `FORMAT`'s message, and `PERCENTAGE` checks the range once it's a number:

```forth
S" Requires a number." EXCEPTION CONSTANT NOT-A-NUMBER
: READ-PERCENTAGE ( addr u -- n )
    2DUP S>N? IF  NIP NIP PERCENTAGE  EXIT  THEN
    DROP NOT-A-NUMBER -ROT S" Requires a number, not %s." FORMAT THROW$ ;
S" 25" READ-PERCENTAGE .  \ 25
S" lots" ' READ-PERCENTAGE CATCH ERROR$ TYPE  \ Requires a number, not lots.
2DROP
```

</details>

---

Write `.LONGEST-LINE ( addr u -- )`, which prints the longest line in a file, and closes the file however it ends.

<details>
<summary>Solution</summary>

A line from `EACH-LINE` only lasts until the next one, so the longest is kept as its length and a copy, in a string variable, which `$!` copies a string into, and `$@` leaves it from:

```forth
VARIABLE LONGEST
: KEEP-LONGER ( addr u -- )  DUP LONGEST $@ NIP > IF  LONGEST $!  ELSE  2DROP  THEN ;
: .LONGEST-IN ( fileid -- )  S" " LONGEST $!  ['] KEEP-LONGER EACH-LINE  LONGEST $@ TYPE ;
: .LONGEST-LINE ( addr u -- )  R/O ['] .LONGEST-IN OPEN-FILE-EXECUTE ;
S" todo.txt" .LONGEST-LINE  \ Call the plumber about the sink
LONGEST $FREE
```

</details>

---

The eighth part, [A Real Program](WeatherSummary.md), puts everything so far together into a command that reads a file of weather readings, takes options, prints a table, has tests, and builds into a program of its own.
