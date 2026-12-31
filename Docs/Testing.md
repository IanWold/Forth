Ian's Forth has testing built in, so there's nothing to install before you write your first test. It has the words that the Forth standard's own tests are written with, and it can run files of tests from the command line, list the definitions that they never ran, try a property with random inputs, run code that waits on a fake clock, and check assertions inside definitions. This guide assumes you've read [Learning Forth](Tutorial.md), or know some Forth already.

## Writing a test

A test runs some code and checks what it leaves on the stack. It starts with `T{`, then has the code, then `->`, then what the code should leave, and ends with `}T`:

```forth
: SQUARE ( n -- n*n )  DUP * ;
T{ 3 SQUARE -> 9 }T
T{ 0 SQUARE -> 0 }T
```

A test that passes prints nothing. One that fails prints the test and what the code actually left:

```forth
T{ -3 SQUARE -> -9 }T
\ INCORRECT RESULT: T{ -3 SQUARE -> -9 }T
\ Actual: 9
```

When the code leaves more or fewer items than the test expects, it says so instead:

```forth
T{ 3 SQUARE -> 9 9 }T
\ WRONG NUMBER OF RESULTS: T{ 3 SQUARE -> 9 9 }T
\ Actual: 9
```

Either way, the stack goes back to how it was before `T{`, so the tests after it still work.

A test of a word that should throw runs it with `CATCH`, and checks the exception's number. `CATCH` puts the stack back as it was below the execution token, so the word's inputs are still there to drop:

```forth
: SHARE ( total people -- each )  DUP 1 < IF  -24 THROW  THEN  / ;
T{ 12 3 SHARE -> 4 }T
T{ 12 0 ' SHARE CATCH NIP NIP -> -24 }T
```

If the word returns instead, `CATCH` leaves 0, and the test fails.

Other Forths, such as Gforth, have these words in a file called `ttester.fs`, which tests load first. A file of tests that loads its own copy gets that copy's words instead, which work the same way. Loading it warns that each of its words replaces a built-in word, so put `0 WARNINGS !` before it and `-1 WARNINGS !` after it to load it quietly.

## Floating-point results

`}T` checks the floating-point stack as well, and to begin with, the numbers have to be exactly the same. That's often too strict, since floating-point arithmetic rounds:

```forth
T{ 0.1E 0.2E F+ -> 0.3E }T
\ INCORRECT FP RESULT: T{ 0.1E 0.2E F+ -> 0.3E }T
\ Actual: F: 0.30000000000000004
```

`SET-NEAR` makes the tests after it allow a tiny difference, of about one part in a trillion, and `SET-EXACT` makes them strict again:

```forth
SET-NEAR
T{ 0.1E 0.2E F+ -> 0.3E }T
SET-EXACT
```

`REL-NEAR` and `ABS-NEAR` hold how big a difference is allowed, and `HELP SET-NEAR` explains them.

## Big-integer results

`}T` checks the big-integer stack too. A big integer that the code should leave goes after `->` with `BIG`:

```forth
: FACTORIAL ( n -- ) ( B: -- b )  BIG 1  1+ 1 ?DO  I >BIG B*  LOOP ;
T{ 25 FACTORIAL -> BIG 15511210043330985984000000 }T
```

A big integer stays on its own stack even when it's small enough for a cell. A test that expects a cell then finds nothing on the stack:

```forth
T{ 20 FACTORIAL -> 2432902008176640000 }T
\ WRONG NUMBER OF RESULTS: T{ 20 FACTORIAL -> 2432902008176640000 }T
\ Actual: B: 2432902008176640000
```

A test that wants a cell moves it to the stack first, with `BIG>`, as in `T{ 20 FACTORIAL BIG> -> 2432902008176640000 }T`.

## Files of tests

Tests usually go in a file of their own, beside the code that they test. Save this as `calc.fth`:

```forth calc.fth
: SQUARE ( n -- n*n )  DUP * ;
: CUBE ( n -- n*n*n )  SQUARE DUP * ;
: AVERAGE ( n1 n2 -- n3 )  + 2/ ;
```

Then save these tests as `calc-test.fth`. `TESTING` says what the tests after it are about, and is otherwise ignored, like a comment:

```forth calc-test.fth
REQUIRE calc.fth

TESTING SQUARE
T{ 3 SQUARE -> 9 }T
T{ -3 SQUARE -> 9 }T

TESTING CUBE
T{ 2 CUBE -> 8 }T
```

`--test` runs files of tests and counts how many passed. When a test fails, it prints the test with the file, line and column where it starts, and leaves with exit status 1, so that a build script or a continuous integration service can tell:

```console
$ ians-forth --test calc-test.fth; echo "Exit status $?"
calc-test.fth:8:1: error: INCORRECT RESULT: T{ 2 CUBE -> 8 }T
  Actual: 16
2 tests passed, 1 failed.
Exit status 1
```

`CUBE` squares the square, rather than multiplying it by the number. Fix it in `calc.fth`:

```forth calc.fth
: SQUARE ( n -- n*n )  DUP * ;
: CUBE ( n -- n*n*n )  DUP SQUARE * ;
: AVERAGE ( n1 n2 -- n3 )  + 2/ ;
```

Now the tests pass:

```console
$ ians-forth --test calc-test.fth
3 tests passed.
```

Given more than one file, `--test` runs each in a fresh Ian's Forth and adds up what they counted, so `ians-forth --test tests/*.fth` runs every file in a `tests` folder. An error that isn't caught counts as a failure too, and the files after it still run.

Without `--test`, a test that fails prints the same thing, and the program goes on. `#ERRORS` counts the tests that failed, so a program that runs its own tests can check it at the end.

With `--json`, `--test` prints one JSON document instead, with a record for each test that says where it is, whether it passed, and what it expected and got, for a script or a coding agent to read. [JSON output of the command line](JsonCliOutput.md#tests) describes it.

## One test at a time

While you fix a test, the others only add to what there is to read. A file's name with a colon and the line that a test starts on runs only that test:

```console
$ ians-forth --test calc-test.fth:8
1 test passed.
```

The rest of the file still runs, so the `REQUIRE` and the definitions that the test needs are there, but the file's other tests are skipped. The line is the one with the test's `T{`, which is the line that a failure names, or the one with a `FOR-ALL`, and two tests on that line both run. Any other line is refused before anything runs, and when the line is inside a test that spans more than one, the message names the line that the test starts on, so a line from the middle of a test still leads to it:

```console
$ ians-forth --test calc-test.fth:7; echo "Exit status $?"
calc-test.fth:7: No test starts on this line.
Exit status 2
```

Give more than one, as in `ians-forth --test calc-test.fth:4 calc-test.fth:8`, to run each in a fresh Ian's Forth and add up what they counted, as for files. A test inside a definition runs wherever the definition does, so it can't be picked this way.

## What the tests miss

`--cover` lists the definitions that the tests never ran. The tests above never try `AVERAGE`:

```console
$ ians-forth --test --cover calc-test.fth
3 tests passed.
2 of 3 definitions ran. This one didn't:
calc.fth:3: AVERAGE
```

The definitions in the files of tests aren't listed, and neither are those from packages. A definition counts as run even when some of its branches never did, so one that ran isn't always tested well, but one that never ran isn't tested at all.

At the prompt, `COVERAGE` does the same while a word runs, such as one that loads the tests:

```forth
: RUN-TESTS ( -- )  S" calc-test.fth" INCLUDED ;
' RUN-TESTS COVERAGE
\ 2 of 3 definitions ran. This one didn't:
\ calc.fth:3: AVERAGE
```

## What the tests leave behind

A word that forgets to free what it allocates still passes its tests, so `--test` also lists the memory that each file left allocated and the files it left open, with the word that made each:

```forth scratch-test.fth
: SCRATCH ( -- addr )  100 ALLOCATE THROW ;
T{ SCRATCH 0<> -> TRUE }T
```

```console
$ ians-forth --test scratch-test.fth
1 test passed.
scratch-test.fth left 1 block of memory allocated:
scratch-test.fth:2: SCRATCH
```

What FREE-LATER and CLOSE-LATER registered outside any SCOPE-EXECUTE is released at the end of each file, before the list is made, so it isn't listed. Nor is memory that a package allocates while it loads, such as the room for turtle's drawing, since the package keeps it for as long as the program runs.

## Strings used too late

A short-lived string lasts until your task runs another word that might make one, as [Memory and Resources](Memory.md#how-long-things-last) explains. A normal run often keeps it for longer, so a word that uses one too late can seem to work for a long time. `--test` gives each short-lived string back as soon as its time is up, so a test of that word fails straight away with -9. This word makes its second string before it's done with the first:

```forth label-test.fth
: SAME-LABEL? ( n1 n2 -- flag )  N>S ROT N>S STR= ;
T{ 7 7 SAME-LABEL? -> TRUE }T
```

```console
$ ians-forth --test label-test.fth
label-test.fth:2:8: error: STR=: Invalid address range. [-9]
  at SAME-LABEL? (label-test.fth:1:46)
0 tests passed, 1 failed.
```

Copying the first string with `SAVE-MEM`, as `N>S SAVE-MEM OVER FREE-LATER DROP` does, makes it last until the file ends, and the test passes.

## Properties

A test with `T{` tries one input that you chose. `FOR-ALL` tries a property with many random inputs, which finds the ones you wouldn't have thought of. It takes how many times to try, a word that makes an input, and a word that takes the input and leaves true if the property holds. This checks that the average of a number and itself is the number:

```forth
: AVERAGE ( n1 n2 -- n3 )  + 2/ ;
: ANY-NUMBER ( -- n )  -1 1 RSHIFT RANDOM ;
: SAME-AVERAGE? ( n -- flag )  DUP DUP AVERAGE = ;
42 SEED!
100 ' ANY-NUMBER ' SAME-AVERAGE? FOR-ALL
\ FOR-ALL FAILED: 100 ' ANY-NUMBER ' SAME-AVERAGE? FOR-ALL
\ Run 1 of 100 failed with 6839728766377637705.
\ Put 42 SEED! before it to run it first.
```

`ANY-NUMBER` picks a number up to the largest that fits in a cell, and the first one it picked is more than half of that, so adding it to itself overflows. `FOR-ALL` stops at the first input that fails, and prints the seed to set with `SEED!` for that input to come first, so you can try it again once you've fixed the word. Writing `AVERAGE` as `2DUP AND -ROT XOR 2/ +` gets the same result without adding the numbers, and then the property holds.

An exception in either word counts as the property not holding, and `--test` counts each `FOR-ALL` as one test.

After each run, `FOR-ALL` puts the data, floating-point and big-integer stacks back as they were. When a word throws, it puts the return stack back too, as `CATCH` does. What one run leaves never reaches the next.

## Testing what's printed

`PRINTS?` runs a word and leaves true if what it printed is exactly the string you give it, so a test can check a word that prints:

```forth
: GREET ( addr u -- )  ." Hello, " TYPE ." !" ;
T{ S" Ada" S" Hello, Ada!" ' GREET PRINTS? -> TRUE }T
```

What the word prints doesn't reach the screen. It can use the items under the string, as `GREET` uses `Ada` here.

## Testing with time

A word that waits takes as long to test as it waits, and a word that reads the time gets a different answer each time it runs. `FAKE-CLOCK-EXECUTE` runs a word on a fake clock, which starts at the Unix time you give it and stands still while the word works. When the word waits, the clock jumps straight to the end of the wait, so this test of four minutes takes no time at all:

```forth
S" 2026-12-14T09:30:00Z" S>TIME? DROP CONSTANT MORNING
: IN-THE-MORNING ( i*x xt -- j*x )  MORNING SWAP FAKE-CLOCK-EXECUTE ;
: STEEP ( -- n )  4 60 * 1000 * MS  NOW ;
T{ ' STEEP IN-THE-MORNING -> MORNING 240 + }T
```

Everything that reads the time or waits for it reads the fake clock instead, from `NOW`, `COUNTER` and the time on a log line to `MS`, `TIMEOUT-EXECUTE`, `TICKER` and `ALARM`. So a test can check the exact times that a ticker gives, even when the word is slower than its ticker:

```forth
: TICK ( ticker -- ticker n )  DUP RECEIVE DROP ;
: SLOWLY ( ticker -- n1 n2 n3 )  TICK SWAP  2500 MS  TICK SWAP  2500 MS  TICK NIP ;
T{ 1000 ' SLOWLY ' TICKER-EXECUTE IN-THE-MORNING -> MORNING 1+ MORNING 2 + MORNING 4 + }T
```

The ticks are a second apart, but the word takes two and a half seconds between them, so it gets the tick it missed straight away, and the ticks between are dropped.

The tasks that the word starts are on the fake clock too, and `FAKE-CLOCK-EXECUTE` waits for them, as `TASK-GROUP-EXECUTE` does. The clock only jumps once every one of them is waiting, so tasks that pass work to each other get as far as they can before time moves. It doesn't jump while one of them waits on the outside world, such as a socket, a program or a key, since it can't tell when the answer will come, so those waits take their real time. A server waiting for its next connection is such a wait, so while one runs under `FAKE-CLOCK-EXECUTE` the clock never moves: serve outside it, or test serving on the real clock. `REAL-COUNTER` counts the real time that such waits take, and so do the limits of `SET-SOCKET-TIMEOUT`, `SET-CONNECT-TIMEOUT`, `READ-WITHIN` and the net package's `HTTP-TIMEOUT`, so they still run out under the fake clock. A loop that only `PAUSE`s never sees the clock move, so wait with `MS` instead.

A `TIMEOUT-EXECUTE` around `FAKE-CLOCK-EXECUTE` keeps to the real clock, so it still stops a test that never ends.

## Testing with streams

A word that reads from a file id gets whole strings in its tests, but a socket or a pipe gives what has arrived, which can be less than it asked for. The iotest package comes with Ian's Forth, and `REQUIRE iotest` gives a test file ids that behave as those do: `OPEN-TRICKLE` reads and writes at most so many characters at a time, `OPEN-SLOW` waits before each read and write, and `OPEN-FAILING` fails partway with the ior you give it. This word reads a station's four-letter code with `READ-FILE`, which works on a string but not on a stream that gives one character at a time:

```forth
REQUIRE iotest
: STATION-CODE ( fileid -- addr u )  PAD 4 ROT READ-FILE THROW  PAD SWAP ;
S" KMSP" S>FILE VALUE SENT
SENT 1 OPEN-TRICKLE THROW VALUE ARRIVING
T{ ARRIVING STATION-CODE S" KMSP" STR= -> TRUE }T
\ INCORRECT RESULT: T{ ARRIVING STATION-CODE S" KMSP" STR= -> TRUE }T
\ Actual: 0
ARRIVING CLOSE-FILE THROW  SENT CLOSE-FILE THROW
```

With `READ-EXACTLY` in place of `READ-FILE`, the word waits for all four, and the test passes. `OPEN-SLOW` waits on the fake clock under `FAKE-CLOCK-EXECUTE`, as [Testing with time](#testing-with-time) explains, so a test of a timeout over a slow stream takes no time at all.

`CHECK-READER` tests a file id itself, such as one made in Forth or a package's own. It reads one 1, 2, 3, 7, 64 and 4,096 characters at a time, checks that each read keeps the contracts that [Streams](Streams.md#reads-that-arrive-in-pieces) describes, and checks that each time it reads the string you give it. This reader passes its file's text on with `READ-EXACTLY`, which leaves -39 when fewer characters are left than it's asked for, where a reader should leave what's left and 0 at the end:

```forth
BEGIN-IMPLEMENTATION RECORDS
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 fileid -- u2 ior )  READ-EXACTLY ;
    : CLOSE-FILE ( fileid -- ior )  CLOSE-FILE ;
END-IMPLEMENTATION
: QUIET ( -- fileid )  S" quiet please" S>FILE RECORDS ;
' QUIET S" quiet please" ' CHECK-READER CATCH .  \ -279
-279 ERROR$ TYPE  \ iotest: Reading 1 at a time left the ior -39 after 12 characters.
```

The word that `CHECK-READER` takes makes a new file id each time, since a stream can only be read once. `CHECK-WRITER` does the same for a writer, and `CHECK-FILE-SYSTEM` walks a file system and checks each folder and file in it, as Go's testing/iotest and testing/fstest packages do. Each throws -279 with what's wrong, so they work inside `T{` and `}T` or on their own, and the tests of the [access logs example](https://github.com/IanWold/Forth/tree/main/Examples/logs) read its logs through the kit's file ids.

## Testing with files

A word that reads and writes files needs files to test it on, and its tests leave files behind, which the next run of the tests finds. `MEMORY-SYSTEM-EXECUTE` makes a new, empty file system in memory for a word, and gives it back when the word ends. `FILE-SYSTEM-EXECUTE` runs a word on it, so `SPIT-FILE`, `OPEN-FILE` and the other words that take a file's name use it in place of the disk, and the word under test needs no change:

```forth
: SAVE-SCORE ( n -- )  N>S S" score.txt" SPIT-FILE ;
: LOAD-SCORE ( -- n )  S" score.txt" SLURP-FILE  2DUP S>N? DROP  -ROT DROP FREE THROW ;
: SCORE-ROUND-TRIP ( fs -- n )  [: 120 SAVE-SCORE  LOAD-SCORE ;] FILE-SYSTEM-EXECUTE ;
T{ ' SCORE-ROUND-TRIP MEMORY-SYSTEM-EXECUTE -> 120 }T
S" score.txt" FILE-EXISTS? .  \ 0
```

Nothing reached the disk, and each test starts from an empty file system, so a test can't pass only because an earlier one left a file behind. One that reads a file that it never made finds it missing:

```forth
: FRESH-SCORE ( fs -- n )  ['] LOAD-SCORE FILE-SYSTEM-EXECUTE ;
' FRESH-SCORE MEMORY-SYSTEM-EXECUTE  \ FRESH-SCORE: LOAD-SCORE: SLURP-FILE: File not found: score.txt
```

Packages still come from the disk, and so do the files that a command run with `RUN` or `SYSTEM` reads, since it's another program. A test that needs a folder of files to read can keep them in a zip file instead, and read it with `ZIP-SYSTEM-EXECUTE`, as [File Systems](FileSystems.md) shows.

## Assertions

An assertion, from Gforth, checks something that should always be true when a definition runs. The code between `ASSERT(` and `)` should leave a flag, and when the flag is false, the assertion throws an exception that says where it is. Save this as `stock.fth`:

```forth stock.fth
VARIABLE STOCK  10 STOCK !
: TAKE ( n -- )  ASSERT( DUP STOCK @ > 0= )  NEGATE STOCK +! ;
3 TAKE  STOCK ? CR
20 TAKE
```

```console
$ ians-forth stock.fth
7
stock.fth:4:4: error: Assertion failed at stock.fth:2. [-279]
  at TAKE (stock.fth:2:43)
```

`ASSERT-LEVEL` says which assertions are compiled. It starts at 1, which compiles `ASSERT(`, and setting it to 0 before the definitions leaves them out, so they cost nothing when the definitions run. Without its assertion, `TAKE` lets the stock go below zero:

```console
$ ians-forth -e "0 ASSERT-LEVEL !" stock.fth -e "STOCK ?"
7
-13
```

`ASSERT0(` is compiled even then, for checks that matter too much to leave out. `ASSERT1(` is another name for `ASSERT(`, and `ASSERT2(` and `ASSERT3(` are only compiled when `ASSERT-LEVEL` is 2 or 3, for checks too slow to make all the time.

`HELP` explains each of these words, with more examples.
