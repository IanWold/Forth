A program that reads files, talks to a device or prints to the terminal can be awkward to test, since each test needs the file, the device, or a way to read what was printed. Most of a program needs none of them, though, if the words that compute are kept apart from the words that read and write. This guide, part of Idiomatic Ian's Forth, shows that division, the stand-ins that test the parts that do read and write, and how four common kinds of program are put together: a command-line tool, a data tool, a service for a device, and a network service. It assumes you've read the [tutorial](Tutorial.md) and the [testing guide](Testing.md).

## Computing apart from input and output

A word that computes takes values and leaves values, and a word at the edge of the program reads them and writes them out. Then the words that compute can be tried at the prompt and tested with `T{` and `}T`, and the edges are thin enough to need little testing. Here's a file of amounts to add up, with one line that isn't a number:

```text amounts.txt
3
4
not a number
5
```

This `.TOTAL` opens the file, adds up its lines and prints the total, all in one word, so the only way to test it is with a file on the disk, and the only way to check it is to read what it printed:

```forth
: .TOTAL ( addr u -- )
    R/O OPEN-FILE THROW  DUP CLOSE-LATER DROP
    0 SWAP [: S>N? 0= IF  DROP 0  THEN  + ;] EACH-LINE
    ." Total: " . ;
S" amounts.txt" ' .TOTAL SCOPE-EXECUTE  \ Total: 12
```

Divided up, the arithmetic is a word on its own, adding up the lines is a word that takes any file id, and only `.TOTAL` knows about files on the disk and printing:

```forth
: ADD-LINE ( n addr u -- n )  S>N? 0= IF  DROP 0  THEN  + ;
: TOTAL ( fileid -- n )  0 SWAP ['] ADD-LINE EACH-LINE ;
: .TOTAL ( addr u -- )  R/O ['] TOTAL OPEN-FILE-EXECUTE  ." Total: " . ;
S" amounts.txt" .TOTAL  \ Total: 12
```

Now each part has a test of its own, and `TOTAL`'s gives it lines from a string rather than a file:

```forth
T{ 5 S" 7" ADD-LINE -> 12 }T
T{ 5 S" seven" ADD-LINE -> 5 }T
T{ S\" 3\n4\nnot a number\n5" S>FILE  DUP TOTAL  SWAP CLOSE-FILE THROW -> 12 }T
```

## Stand-ins

When an edge does need testing, a stand-in takes the place of the outside world. `.TOTAL` opens a file by its name and prints, so its test gives it a file system in memory, from `MEMORY-SYSTEM`, and checks what it printed with `PRINTS?`. `FILE-SYSTEM-EXECUTE` puts the file system in place of the disk while a word runs. The file in memory holds different amounts from the one on the disk:

```forth
MEMORY-SYSTEM VALUE FILES
: SETUP ( -- )  S\" 10\n20" S" amounts.txt" SPIT-FILE ;
FILES ' SETUP FILE-SYSTEM-EXECUTE
: .TOTAL-IN-MEMORY ( addr u -- )  FILES ['] .TOTAL FILE-SYSTEM-EXECUTE ;
S" amounts.txt" .TOTAL-IN-MEMORY  \ Total: 30
T{ S" amounts.txt" S" Total: 30 " ' .TOTAL-IN-MEMORY PRINTS? -> TRUE }T
FILES FREE THROW
```

`.TOTAL` read the `amounts.txt` in memory rather than the one on the disk, and what `PRINTS?` runs doesn't reach the screen. `PRINTS?` compares exactly, so its string ends with the space that `.` prints after a number.

A word that takes a file id rather than a name needs less. `S>FILE` turns a string into a file id to read from, as `TOTAL`'s test does. `$>FILE` makes one that adds what's written to it to a string variable, as the network service's test below does. So the word can be tested with neither a file nor a terminal. `LOGFILE-EXECUTE` sends a word's log lines somewhere a test can read them, and `FAKE-CLOCK-EXECUTE` runs a word on a clock that doesn't make a test wait, as [Concurrent Programs](Concurrency.md#testing-words-that-wait) shows.

For anything else outside, such as a device or a service, the program talks to it through an [interface](Interfaces.md), and the tests give it an implementation of their own, as the weather station's do. [Choosing an Abstraction](Abstraction.md#interfaces) says when that's worth it.

## A command-line tool

A command-line tool's main file declares its options at the top, reads them with `PARSE-OPTIONS`, or `PARSE-SETTINGS` when they can come from a file and the environment too, checks what the options can't check themselves, and then runs one word. The words that do the work are in files of their own, as [Laying Out Source](Layout.md#a-projects-files) has it. This one prints a table of temperatures, and the words that make the table go in `temps/table.fth`:

```forth temps/table.fth
: C>F ( celsius -- fahrenheit )  9 5 */ 32 + ;
: .ROW ( celsius -- )  DUP 4 .R  C>F 6 .R CR ;

: .TEMPERATURES ( first last step -- )
    {: first last step :}
    last 1+ first ?DO  I .ROW  step +LOOP ;
```

The main file, `temps/temps.fth`, declares the options, checks the step, which its option can't check for itself, and runs `.TEMPERATURES`:

```forth temps/temps.fth
REQUIRE table.fth

S" The first temperature, in Celsius" 0 S" --from" NUMBER-OPTION LOWEST
S" The last temperature, in Celsius" 30 S" --to" NUMBER-OPTION HIGHEST
S" How far apart the temperatures are" 10 S" --step" NUMBER-OPTION STEP
PARSE-OPTIONS
STEP 1 < [IF] STEP S" --step needs a number above 0, not %d." FORMAT USAGE-ERROR [THEN]

LOWEST HIGHEST STEP .TEMPERATURES
```

It answers `--help`, and a mistake in how it's run prints what's wrong and how to run it, on standard error, and leaves with exit status 2, as other commands do:

```console
$ cd temps
$ ians-forth temps.fth --to 20
   0    32
  10    50
  20    68
$ ians-forth temps.fth --step 0; echo "Exit status $?"
--step needs a number above 0, not 0.

Options:
  --from=N    The first temperature, in Celsius
  --to=N      The last temperature, in Celsius (default 30)
  --step=N    How far apart the temperatures are (default 10)
  -h, --help  Print this help
Exit status 2
$ cd ..
```

What the program prints goes to standard output, and its errors, warnings and logs go to standard error, so it works in a pipeline. An error that nothing catches leaves with exit status 1. `ians-forth --build` makes it a command of its own, as the [scripting guide](Scripting.md#building-a-program-to-share) shows.

## A data tool

A data tool reads records, works something out from them, and writes the result. It reads a line or a row at a time, with `EACH-LINE` or `EACH-ROW`, so it works on input of any size, and it reads standard input and writes standard output, so it fits in a pipeline. The work for each record is a word that takes the record, and the word that goes through them takes a file id, so its tests give it a string. This one adds up a column of rainfall from a CSV file, and skips the header row, whose second field isn't a number. Its words go in `rain/totals.fth`:

```forth rain/totals.fth
: ADD-ROW ( mm addr1 u1 addr2 u2 n -- mm )  DROP S>N? 0= IF  DROP 0  THEN  >R 2DROP R> + ;
: RAINFALL ( fileid -- mm )  0 SWAP ['] ADD-ROW EACH-ROW ;
```

The main file, `rain/rain.fth`, gives them standard input:

```forth rain/rain.fth
REQUIRE totals.fth

." Rainfall: " STDIN RAINFALL . ." mm" CR
```

Here's some rainfall to try it on, as `rain/rain.csv`:

```text rain/rain.csv
date,mm
2026-12-01,4
2026-12-02,11
2026-12-03,0
```

Given the file on standard input, it skips the header and adds up the rest:

```console
$ cd rain
$ ians-forth rain.fth < rain.csv
Rainfall: 15 mm
$ cd ..
```

## A service for a device

A program that looks after a device, such as a sensor on a serial port, talks to it through an interface, with an implementation for the real device and one that simulates it, so the program runs and is tested on a computer without the device. A task of its own reads the device on a `TICKER`, and sends each reading down a channel to the word that logs or stores it, inside a group, so a failure in the device comes out of the word that started the task, and stopping that word stops the task too. Options say which port to use and how often to read it.

The [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather) in Examples is a service of this kind, from `station.fth`, which declares the interface and implements it for the board and for a simulation, through `sampler.fth`, which reads each station in a task of its own, and `recorder.fth`, which logs and keeps the readings, to `weather.fth`, which takes the options and runs it. Its tests plug in a stand-in for the board's serial port, a station that fails partway, and a fake clock.

## A network service

A network service's handler is a word that takes where it reads a request from and where it writes the answer, rather than a socket, so its tests can give it strings. This one answers a line with a name in it by saying hello. Save it as `converse.fth`:

```forth converse.fth
S" Requires a name of 1 to 40 characters." EXCEPTION CONSTANT BAD-NAME

: NAME ( fileid -- addr u )
    PAD 80 ROT READ-LINE THROW 0= IF  BAD-NAME THROW  THEN
    DUP 1 41 WITHIN 0= IF  BAD-NAME THROW  THEN  PAD SWAP ;

: RESPONSE ( fileid -- addr u )  ['] NAME CATCH ?DUP IF  NIP ERROR$  ELSE  S" Hello, %s" FORMAT  THEN ;
: CONVERSE ( in out -- )  >R RESPONSE R> WRITE-LINE THROW ;
```

It reads into a buffer of a fixed size, so a request can't make it use more memory than that, however long it is. And it catches the errors that a request can cause and answers with them, so one bad request gets an answer rather than stopping the server. A test gives it a string to read and a string variable to write to:

```forth
REQUIRE converse.fth
VARIABLE SENT
: TRY-CONVERSE ( addr u -- )  SENT $FREE  S>FILE  SENT $>FILE  2DUP CONVERSE  CLOSE-FILE THROW  CLOSE-FILE THROW ;
S" Ada" TRY-CONVERSE  SENT $@ TYPE  \ Hello, Ada
S" " TRY-CONVERSE  SENT $@ TYPE  \ Requires a name of 1 to 40 characters.
SENT $FREE
```

The server itself is a few lines at the edge, which give the handler the connection both to read from and to write to. Saved as `greeter.fth` beside `converse.fth`, it answers connections to port 8080 one at a time while `ians-forth greeter.fth` runs:

```forth greeter.fth
ALSO NET
REQUIRE converse.fth

: GREET ( fileid -- )  DUP CONVERSE ;
8080 ' GREET SERVE
```

A service that talks to several clients at once runs each connection in a task of its own, inside a group, as [Concurrent Programs](Concurrency.md) describes, and logs what it does to standard error, as the [scripting guide](Scripting.md#logging) shows.
