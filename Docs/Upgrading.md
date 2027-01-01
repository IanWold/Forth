From 1.0, only a major release breaks programs. Before 1.0, a minor release can break them when that makes the language more consistent. A patch release only fixes things. [Design Principles](Design.md#compatibility) says what counts as a break. This page lists those changes by release, newest first. Each one shows the old code with the error it gives now, and then the code to write instead.

Error codes, exit statuses and the members of `--json`'s documents stay the same from one release to the next. The text of a message can change in any release. A program or a test that checks for an error should compare its code.

## Upgrading to the next release

### Project files

A project file can have only one `MAIN`, one `OUTPUT` and one `IANS-FORTH`. A second one used to replace the first without a message. Now it throws -24 when `--get`, `--build` or `REQUIRE` reads the file. Here the program was renamed, but its old `MAIN` line stayed in:

```forth renamed/project.fth
MAIN station.fth
OUTPUT station
MAIN logger.fth
```

```console
$ cd renamed
$ ians-forth --build
project.fth:3:1: error: MAIN: Line 1 already has main. [-24]
$ cd ..
```

Keep the line you mean and delete the other:

```forth renamed/project.fth
MAIN logger.fth
OUTPUT station
```

`ians-forth --check project.fth` reports every second line in a project file at once.

### Callbacks

MARKER and the end of a program used to give back their C callbacks. Once every slot of a kind was in use, a new callback took the slot of one that was given back. A C function that still held the old pointer then ran the new callback. Now MARKER and the end of a program retire their callbacks. A C function can still call a retired one. The callback gives back 0, or ON-THROW's value. Then the call into C throws -305. The slot is never used again. So a program can run out when it repeats a MARKER. Here each round sorts two numbers with `qsort` and then forgets what it made. The 17th round has no callback left:

```forth rounds.fth
C-LIBRARY sorting
C-FUNCTION QSORT qsort a u u func -- void
END-C-LIBRARY
C-CALLBACK COMPARISON a a -- int
: BY-SIZE ( a1 a2 -- n )  SWAP NATIVE-L@ L>S  SWAP NATIVE-L@ L>S  - ;
: SORT-TWO ( -- )
    8 NATIVE-ALLOCATE THROW {: numbers :}
    2 numbers NATIVE-L!  1 numbers 4 + NATIVE-L!
    numbers 2 4 ['] BY-SIZE COMPARISON QSORT
    numbers NATIVE-FREE THROW ;
: ROUNDS ( n -- )  0 DO  S" MARKER ROUND  SORT-TWO  ROUND" EVALUATE  LOOP ;
20 ROUNDS  .( Done.) CR
```

```console
$ ians-forth rounds.fth
rounds.fth:12:4: error: COMPARISON: No callbacks left for COMPARISON. [-296]
  at SORT-TWO (rounds.fth:9:29)
  at evaluate (built in)
  at ROUNDS (rounds.fth:11:60)
```

The same goes for each file that `ians-forth --test` runs, each run of `--watch`, and each interpreter that a .NET program makes. The callbacks that it made and didn't free stay retired for the rest of the process. Free each callback with FREE-CALLBACK once C has let go of it. `qsort` lets go when it returns. A library that keeps one lets go when you close what holds it. SQLite keeps its progress handler until you close the database. Each time you made the pointer needs its own FREE-CALLBACK. The sqlite package frees its callbacks when you close the database. The net package frees its callback when a request ends.

```forth rounds.fth
C-LIBRARY sorting
C-FUNCTION QSORT qsort a u u func -- void
END-C-LIBRARY
C-CALLBACK COMPARISON a a -- int
: BY-SIZE ( a1 a2 -- n )  SWAP NATIVE-L@ L>S  SWAP NATIVE-L@ L>S  - ;
: SORT-TWO ( -- )
    ['] BY-SIZE COMPARISON  8 NATIVE-ALLOCATE THROW {: sorter numbers :}
    2 numbers NATIVE-L!  1 numbers 4 + NATIVE-L!
    numbers 2 4 sorter QSORT  sorter FREE-CALLBACK
    numbers NATIVE-FREE THROW ;
: ROUNDS ( n -- )  0 DO  S" MARKER ROUND  SORT-TWO  ROUND" EVALUATE  LOOP ;
20 ROUNDS  .( Done.) CR
```

```console
$ ians-forth rounds.fth
Done.
```

### Tests

`}T` used to check only the data and floating-point stacks. A test that left a big integer passed. The big integer stayed on its stack after the test. Now `}T` checks the big-integer stack too. This test turns a factorial into a string to compare it. Its `BDUP` leaves the factorial behind:

```forth
: FACTORIAL ( n -- ) ( B: -- b )  BIG 1  1+ 1 ?DO  I >BIG B*  LOOP ;
T{ 25 FACTORIAL BDUP B>S S" 15511210043330985984000000" STR= -> TRUE }T
\ WRONG NUMBER OF BIG-INTEGER RESULTS: T{ 25 FACTORIAL BDUP B>S S" 15511210043330985984000000" STR= -> TRUE }T
\ Actual: -1 B: 15511210043330985984000000
```

Compare the big integer itself, with `BIG` after `->`:

```forth
T{ 25 FACTORIAL -> BIG 15511210043330985984000000 }T
```

`FOR-ALL` now puts the big-integer stack back after each run too. A property that leaves a big integer no longer leaves it for the code after `FOR-ALL`.

### Lowercase words

Ian's Forth's own words used to be stored in capitals. Now they're stored in lowercase, and listings, the help and messages show them that way: `words`, `see`, `--help`, `--words`, `--search`, completion at the prompt, errors, traces and `--json`. Names still ignore case, so code written in capitals runs as it did. A program's own words are still shown as they were defined. A program that compares the name of a built-in word with text in capitals gets a different answer now:

```forth
s" dup" find-name name>string s" DUP" compare .  \ 1
```

Compare it with the name in lowercase:

```forth
s" dup" find-name name>string s" dup" compare .  \ 0
```

`--format` writes words and numbers in lowercase now, as well as laying them out. It leaves text as it was, such as strings, comments and the file name after `include`. So `--format --check` reports code in capitals until `--format` has run on it once:

```forth gauge.fth
: READING ( -- n )  42 ;
READING .
```

```console
$ ians-forth --format --check gauge.fth
gauge.fth:1:3: warning: Written READING, not reading. [lowercase]
gauge.fth:2:1: warning: Written READING, not reading. [lowercase]
$ ians-forth --format gauge.fth
gauge.fth
$ cat gauge.fth
: reading ( -- n )  42 ;
reading .
```

## Upgrading to 0.12.2

0.12.2 was a patch release, but it broke programs. A patch release doesn't do that any more.

### Random numbers

The old RANDOM is now RND, as in Gforth. CHOOSE is now RANDOM. So `6 CHOOSE` is now `6 RANDOM`. The new RANDOM takes its limit from the stack. `42 TO SEED` is now `42 SEED!`. Setup code and tests that repeat a run from the same seed need that change too. No word reads the seed any more. These are the old words, with the errors they give now:

```forth
6 CHOOSE .  \ CHOOSE: Unable to recognize word.
RANDOM 100 MOD .  \ RANDOM: Requires 1 value on the stack.
42 TO SEED  \ TO: Unable to recognize SEED.
```

These are the new ones:

```forth
42 SEED!
6 RANDOM 1+ .  \ 5
RND 1 AND .  \ 1
```

Search a program for every RANDOM, rather than wait for an error. An old RANDOM fails only when the stack is empty. When a number is already on the stack, RANDOM silently takes it as its limit. If the definition has a stack comment, the checker warns about it:

```forth
: D6 ( -- n )  RANDOM 6 MOD 1+ ;
\ Warning: D6 says ( -- n ) but takes 1 item and leaves 1.
```

### The stack, flags and colors

CLEAR is now CLEARSTACK, as in Gforth. NOT is gone, and `0=` does what it did. RESET-STYLE is gone too, and DEFAULT-COLOR does what it did.

```forth
1 2 3 CLEAR  \ CLEAR: Unable to recognize word.
5 NOT .  \ NOT: Unable to recognize word.
RESET-STYLE  \ RESET-STYLE: Unable to recognize word.
```

```forth
1 2 3 CLEARSTACK DEPTH .  \ 0
5 0= .  \ 0
DEFAULT-COLOR
```

### Floating point

The floating-point words without an F at the start are gone. Use the word that each one was another name for. SQRT is FSQRT, and POW is F**. The others are SIN, COS, TAN, ASIN, ACOS, ATAN, ATAN2, SINH, COSH, TANH, ROUND, TRUNC, EXP and LN. Each of those takes an F at the start, as FSIN does.

```forth
2E SQRT F.  \ SQRT: Unable to recognize word.
2E FSQRT F.  \ 1.4142135623731
2E 3E F** F.  \ 8.
```

### Definitions

IMMEDIATE straight after `:NONAME` used to make the word before it immediate. It now throws exception -260, since a word without a name is never found while compiling:

```forth
: HELLO ( -- )  ." Hello" ;
:NONAME ( -- )  ." Bye" ; IMMEDIATE  \ IMMEDIATE: Requires a definition with a name.
```

Put IMMEDIATE straight after the named definition that it's for:

```forth
: SHOUT ( -- )  ." Hey" ; IMMEDIATE
```

### Tools

`ians-forth --portability` lists the words that Gforth has too, such as `-ROT` and RANDOM, under "Gforth has them too:". They used to be under "Ian's Forth's own:". With `--json`, their group is `gforth`, where it was `ians-forth`. The report no longer has notes such as "(the standard's FSQRT)", since those other names are gone.

```forth dice.fth
: ROLL-DIE ( -- n )  6 RANDOM 1+ ;
```

```console
$ ians-forth --portability dice.fth
Words in dice.fth that aren't part of the Forth 2012 standard:

Gforth has them too:
  random  dice.fth:1:24

Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out
```

An error in code that [`-n`](Scripting.md#code-on-the-command-line) runs now gives its place the way an error in a file does. With `--json`, the place is in `file`, `line` and `column`, and the `message` no longer starts with it. For an error on line 3 of standard input, the message was `stdin:3: /: Division by zero.`, and the other three were null. Now the message is `/: Division by zero.`, and the place is `stdin`, 3 and 1. Without `--json`, the error reads `stdin:3:1: error: /: Division by zero. [-10]`. [JSON Output of the Command Line](JsonCliOutput.md) has the rest.

## Upgrading to 0.12.0

### Renamed words

This section has only the words that 0.12.0 renamed. Words that run an xt for each item start with EACH-, and words whose main result is a flag end in `?`. JSON-EACH is now EACH-JSON, and it takes the path before the JSON:

```forth
ALSO JSON
S\" {\"langs\":[\"en\",\"fr\"]}" S>JSON VALUE DOC
: .PATH ( addr u -- )  TYPE SPACE ;
DOC S" langs" ' .PATH JSON-EACH  \ JSON-EACH: Unable to recognize word.
S" langs" DOC ' .PATH EACH-JSON  \ langs[0] langs[1]
PREVIOUS
```

The other renamed words keep their stack effects. ZIP-FILES is EACH-ZIP-FILE, TAR-FILES is EACH-TAR-FILE, FILENAME-MATCH is FILENAME-MATCH?, and DIGEST= is DIGEST?. SERIAL-PORTS is EACH-SERIAL-PORT. It's in the serial package, and needs `REQUIRE serial` first. LOG is gone, since FLOG is the standard's name for it.

```forth
S" notes.txt" S" *.txt" FILENAME-MATCH .  \ FILENAME-MATCH: Unable to recognize word.
S" notes.txt" S" *.txt" FILENAME-MATCH? .  \ -1
1000E LOG F.  \ LOG: Unable to recognize word.
1000E FLOG F.  \ 3.
```
