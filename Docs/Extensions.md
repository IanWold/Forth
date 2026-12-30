This page is for you if you already know Forth. It skips the stack and goes straight to what's different here: the choices Ian's Forth makes where the standard leaves one open, the tools it comes with, where its extra words come from and which of them are worth learning first, how to bring a program over from Gforth, and what Ian's Forth isn't. Each part links to the guide that goes further, and `HELP` explains any word at the prompt.

Underneath, Ian's Forth is a Forth 2012 system, with the Core word set and all twelve of the optional ones, and the standard's own test suite runs against it on every commit. An extension never changes what a standard word does, so a standard program runs unchanged unless it counts on another answer to one of the choices below. What Ian's Forth adds is for everyday programs: files and folders, other programs, data formats, the network, a database, tasks, and a C interface.

## The system's choices

Where the standard leaves a choice to each system, a few of Ian's Forth's answers stand out. A cell is 64 bits, and it's also the address unit: each address holds a whole cell, so `1 CELLS` and `1 CHARS` are both 1. An address is the number of a cell in Ian's Forth's own memory, so one outside it, or one that `FREE` has given back, throws -9 rather than reading something else. A character is a whole Unicode code point, so `C@` leaves a whole character and a string's length counts characters, while files are UTF-8 text unless `BIN` opens them as bytes. Floating-point numbers are IEEE 754 doubles on a stack of their own, and need an exponent, so `1.5E` is a float and `1.5` is the double-cell integer 15. Names ignore case, by Unicode's case folding, though `COMPARE` and the other string words don't. And `INCLUDE` and `REQUIRE` look for a file beside the one that's loading it before they look in the current folder, while `REQUIRE` with a name of small letters, digits and hyphens loads a package rather than a file. [Standard Conformance](Conformance.md) has every choice, starting with the [differences that catch code out](Conformance.md#differences-that-catch-code-out), which include the familiar names that mean something different here:

```forth
1 CELLS .  1 CHARS .  S" naïve" NIP .  \ 1 1 5
1.5E F.  1.5 D.  2 dup * .  \ 1.5 15 4
```

## The tools

Ian's Forth comes with the tools you'd expect of a modern language, all in the one binary, and the prompt is where most of them meet. It colors what you type, with a word it doesn't know in white on red before you press Enter, and under the line it shows the stack effect and first sentence of the word that the cursor is on. Tab completes a name, Up brings back a line you typed earlier, and Ctrl+C stops a line that's running. After each line, the prompt shows what's on the stack, as `.S` would, and when a line fails, it marks the word that failed and suggests the names spelled most like it:

```prompt
||> : CUBE ( n -- n*n*n )  DUP DUP * * ;
<0>
||> 3 CUBE
<1> 27
||> 2 CUEB
      ^^^^
    CUEB: Unable to recognize word.
    Did you mean CUBE?
<0>
```

`HELP` explains any word. For a built-in word, that's its stack effect, what it does, examples that the tests run, and related words, and for one of yours, it's the source and whether the stack comment agrees with the code. `ians-forth --help` prints the same help, and the [word reference](https://ian.wold.guru/Forth/reference.html) is made from it.

That check of a stack comment happens all the time. As a definition compiles, Ian's Forth works out what it leaves, and warns when that disagrees with its comment, which usually means something is missing:

```forth
: DOUBLE ( n -- n*2 )  DUP 2 ;
\ Warning: DOUBLE says ( n -- n*2 ) but leaves 3 items.
```

From the command line, `ians-forth --check` gives the same warnings, and every error, for a whole program without running any of it, and `--lsp` gives them to your editor as you type, as [Editing Ian's Forth](Editing.md) sets up. `--test` runs files of tests written with `T{` and `}T`, which are built in rather than loaded from `ttester.fs`, and `--cover` lists the definitions that the tests never ran, as [Testing](Testing.md) shows. `--watch` runs a program again each time you save it, `--format` lays out a file, and `--build` makes a program into a command that runs without Ian's Forth installed. [Porting a program](#porting-a-program), below, puts several of them to work, and [The Command Line](CommandLine.md) has every option.

When something goes wrong, `~~` prints where it is and what's on the stack each time the program gets there. `DBG` steps through a word, and Gforth's `BREAK:` stops the program wherever you put it and steps on from there. `--debug` stops at a prompt where a program failed, with its stacks as they were, and `.TASKS` says what each task is waiting for. `PROFILE` and `--profile` show where the time goes. [Finding Bugs](Debugging.md) puts each of them to work.

## Where the extensions come from

A word that Ian's Forth adds takes its name from somewhere else whenever it can, so you'll recognize many of them. The order is the one that [Design Principles](Design.md#standard-forth-underneath) sets out: the next version of the standard first, then Gforth's name, then SwiftForth's, and only then a name of Ian's Forth's own.

Quotations, `FIND-NAME`, `VOCABULARY` and `CS-DROP` are already in the next standard, and the task words follow its proposal for multitasking, so they keep that proposal's names even where Gforth's differ. Gforth gave most of the rest, from `SLURP-FILE` and `NEXT-ARG` to the C interface, and SwiftForth gave `PACKAGE`, `PRIVATE` and `PUBLIC`, which keep a package's helper words out of sight. A borrowed name can gain a `?` to fit Ian's Forth's rules for names, as long as someone who knows the original would still recognize it, and the help says what the original is called. The help of a borrowed word often says where it's from, too:

```console
$ ians-forth --help start-task | grep -A2 "isn't part"
START-TASK isn't part of the Forth 2012 standard, so other Forths may not have it.
It follows a proposal for the next version of the standard.
Gforth and VFX call it INITIATE, and SwiftForth's ACTIVATE starts a task running the rest of the definition it's in, rather than a word's xt.
```

A word that Gforth has says so in the same sentence, and names the file that Gforth loads it from when it isn't there from the start:

```console
$ ians-forth --help slurp-file | grep 'is in Gforth'
SLURP-FILE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
$ ians-forth --help execute-task | grep 'is in Gforth'
EXECUTE-TASK is in Gforth's unix/pthread.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.
```

A borrowed word keeps the stack effect it had where it came from, even where that breaks Ian's Forth's own rules, so code that uses it keeps working. That's why `START-TASK` takes its xt below the task, and `OUTFILE-EXECUTE` takes its xt below the file id. Ian's Forth's own words take an xt last, after the data it works on, so a quotation comes at the end of the line and reads like a block. `ians-forth --portability` lists every word that a program uses from outside the standard, grouped by where it comes from, as [Standard Forth and Ian's Forth](Portability.md) shows.

## What's worth using

Most of what Ian's Forth adds is for everyday programs, and the guides take it a task at a time. The rest of the standard library covers much of what Go's does: [Command-Line Programs](Scripting.md), [Files and Streams](FilesAndStreams.md) and [Running Other Programs](RunningPrograms.md) have arguments, files, folders, other programs and streams, [Text](Text.md), [Data Formats](Data.md), [Bytes](Bytes.md) and [Numbers](Numbers.md) have everything from regular expressions and JSON to compression, hashes and big integers, and [Networking](Networking.md), [Databases](Databases.md) and [The Terminal](Terminal.md) have the rest.

A few of the additions change how you'd write Forth, though, and they're below, each with a short example and its guide. They're in the order of the [layers](Design.md#layers) that they belong to. Quotations, interfaces, scopes and tasks are part of the core language, file systems and the C interface are in the standard library, and packages, last, are how everything else arrives.

### Quotations

A quotation is a definition without a name inside another one, between `[:` and `;]`, which leaves its xt when the outer definition runs. The next standard has them, as Gforth does. Ian's Forth's own words that run a word take its xt last, so a quotation follows the data that it works on:

```forth
: SHOUT-ALL ( addr u -- )  ',' [: TYPE ." ! " ;] SPLIT ;
S" red,green,blue" SHOUT-ALL  \ red! green! blue!
```

A quotation can't see the locals of the definition around it, so it takes what it needs from the stack, as each piece that `SPLIT` gives it is. [Choosing an Abstraction](Abstraction.md) says when a quotation is the right tool, and [The Language](Language.md#quotations) has the rules.

### Interfaces

An interface is a set of selectors that each kind of value does in its own way, which is what Ian's Forth has instead of classes. Gforth's `INTERFACE`, `SELECTOR` and `END-INTERFACE` declare one, and an implementation names the interfaces that it implements, which Ian's Forth checks as the program runs:

```forth
INTERFACE
    SELECTOR AREA ( shape -- n )
END-INTERFACE SHAPE
BEGIN-IMPLEMENTATION SQUARE
    SHAPE IMPLEMENTATION
    : AREA ( side -- n )  DUP * ;
END-IMPLEMENTATION
3 SQUARE AREA .  \ 9
```

File ids are values of four of Ian's Forth's own interfaces, `READER`, `WRITER`, `CLOSER` and `SEEKER`, whose selectors are the standard's file words. So a string, a pipe, a socket and a serial port are all file ids, a program can make one of its own, and every word that takes a file id works with any of them:

```forth
: .LINE ( addr u -- )  ." [" TYPE ." ] " ;
S\" first\nsecond" S>FILE  DUP ' .LINE EACH-LINE  CLOSE-FILE THROW  \ [first] [second]
```

[Interfaces](Interfaces.md) builds a program for a weather station with them, and [Making a file id in Forth](Streams.md#making-a-file-id-in-forth) makes a file id.

### Scopes

`SCOPE-EXECUTE` runs a word, and when the word ends, whether it returns or throws, it gives back what was registered inside it, as Go's `defer` does. `FREE-LATER` and `CLOSE-LATER` register memory and files, and `EXECUTE-LATER` registers any word, with a value to give it:

```forth
: TIDY ( x -- )  DROP ." tidied " ;
: RISKY ( -- )  0 ['] TIDY EXECUTE-LATER DROP  ." working "  1 THROW ;
' RISKY ' SCOPE-EXECUTE CATCH NIP .  \ working tidied 1
```

Words such as `OPEN-FILE-EXECUTE` and `ALLOCATE-EXECUTE` open something for a word and give it back afterwards in the same way. Every word that leaves memory or a handle says in its help how long it lasts and who gives it back, and [Memory and Resources](Memory.md) goes through them.

### Tasks

Tasks run words side by side, following the proposal for multitasking in the next standard, and channels pass numbers and strings from one task to another, as Go's do. Tasks take turns: each runs until it waits, as `SEND` does when its channel is full, or gives the others a turn with `PAUSE`, so tasks can share variables without locks. Here a task sends the squares of 1 to 5 down a channel that holds four, while the main task adds them up, until `CLOSE-CHANNEL` ends its loop:

```forth
4 CHANNEL VALUE SQUARES
: SEND-SQUARES ( -- )  6 1 DO  I I * SQUARES SEND  LOOP  SQUARES CLOSE-CHANNEL ;
: TOTAL ( -- n )  0  BEGIN  SQUARES RECEIVE  WHILE  +  REPEAT  DROP ;
' SEND-SQUARES EXECUTE-TASK  TOTAL .  \ 55
DUP JOIN  FREE THROW  SQUARES FREE THROW
```

`JOIN` waits for a task to finish, and throws whatever stopped it. `KILL` cancels a task by throwing -299 at its next wait, so its cleanup runs, and `TASK-GROUP-EXECUTE` waits for every task that a word starts, and cancels the rest when one of them fails. [Tasks](Tasks.md) shows each of them, and [Concurrent Programs](Concurrency.md) how to put them together.

### File systems

The words that read files by name, from `OPEN-FILE` to `SLURP-FILE`, `GLOB` and `INCLUDED`, read them from a file system, which is the disk unless `FILE-SYSTEM-EXECUTE` gives a word another one, as Go's io/fs does. `MEMORY-SYSTEM` keeps its files in memory, which suits a test:

```forth
: GREETING ( -- )  S" greeting.txt" SLURP-FILE  OVER SWAP TYPE  FREE THROW ;
MEMORY-SYSTEM VALUE FAKE-DISK
: SETUP ( -- )  S" Hello from memory" S" greeting.txt" SPIT-FILE ;
FAKE-DISK ' SETUP FILE-SYSTEM-EXECUTE
FAKE-DISK ' GREETING FILE-SYSTEM-EXECUTE  \ Hello from memory
FAKE-DISK FREE THROW
```

`ZIP-SYSTEM` and `TAR-SYSTEM` read an archive in the same way. A file system is a value of the `FILE-SYSTEM` interface, so a program can make one of its own, as [File systems](FileSystems.md) shows.

### Calling C

Gforth's `C-LIBRARY` and `C-FUNCTION` declare the functions of a C library, with the types of their arguments and results, and the words that they define call the functions with values from the stacks. Nothing is compiled, so a binding is Forth source that loads like any other:

```forth
C-LIBRARY math
C-FUNCTION HYPOTENUSE hypot r r -- r
END-C-LIBRARY
3E 4E HYPOTENUSE F.  \ 5.
```

`C-CALLBACK` makes a function pointer that runs a Forth word, `C-HANDLE` makes a type for the pointers that C hands back, and `BLOCKING` lets other tasks run while a function waits. Forth's memory is cells, so C's memory is reached through words such as `NATIVE-ALLOCATE` and `NATIVE-L@`. [Calling C](CallingC.md) shows each of them.

### Packages

A package is a folder of Forth from a git repository. A program's project file, `project.fth`, names each package that it uses with `DEPENDS`, `ians-forth --get` fetches them and records a hash of each one's files in `project.lock`, and `REQUIRE` with a package's name loads it, after checking its files against the lock. `ians-forth --get --check` checks the whole `packages` folder against the lock without git or the network, so a CI job can tell that what's committed is what was fetched.

A package compiles against the built-in words alone, so nothing that a program defined first can change what its code means, and its words go in a word list of their own, just after `FORTH` in the search order. A few packages come with Ian's Forth and need no `DEPENDS` line, such as `turtle`, for turtle graphics:

```forth
REQUIRE turtle
ORDER
\ Search order: FORTH turtle
\ Compilation: FORTH
```

`serial` for serial ports and `sqlite` for SQLite come the same way, and so does `net` for HTTP, though `net` puts its words in the `NET` word list beside the built-in sockets, so `ALSO NET` follows `REQUIRE net`. [Packages](Packages.md) covers using and writing them, and [Making it a package](#making-it-a-package), below, turns a library into one.

## Porting a program

Most standard code runs here unchanged, and so does much of what's written for Gforth, so porting is mostly a matter of finding the few words that aren't here, and the few places where a program counts on something that the standard leaves to each system. We'll bring over a small program written for Gforth: a library that checks the check digit of an ISBN, the number on the back of a book, in its 13-digit form or the older 10-digit one, and a command that lists the numbers it's given that aren't valid. Then we'll use the library from a program of our own, test it, and make it a package.

### Running it

For an ISBN-13, the library goes through the digits of a string, counting every second one three times over, and the number is right when the sum is a multiple of ten. An ISBN-10 counts its first digit ten times, the next nine times, and so on down to the last, and the sum has to be a multiple of eleven, so its check digit can be 10, which is written as an X. The library uses three of Gforth's words: `BOUNDS`, which turns a string into the limits of a `?DO` loop over it, `UNDER+`, which adds to the item under the top of the stack, and `TOUPPER`, which turns a small letter into a capital, so that the X can be small too. Save it as `isbn.fth`, in a folder called `isbn`:

```forth isbn/isbn.fth
\ ISBN check digits, for ISBN-13 and ISBN-10.

: ISBN-13-DIGITS ( addr u -- sum count )
    0 0 2SWAP BOUNDS ?DO
        I C@ [CHAR] 0 -  DUP 10 U< IF
            OVER 1 AND IF  3 *  THEN
            UNDER+ 1+
        ELSE
            DROP
        THEN
    LOOP ;

: ISBN-10-DIGIT ( char -- n )
    TOUPPER  DUP [CHAR] X = IF  DROP 10  ELSE  [CHAR] 0 -  THEN ;

: ISBN-10-DIGITS ( addr u -- sum count )
    0 0 2SWAP BOUNDS ?DO
        I C@ ISBN-10-DIGIT  DUP 11 U< IF
            OVER 10 SWAP - *  UNDER+ 1+
        ELSE
            DROP
        THEN
    LOOP ;

: ISBN? ( addr u -- flag )
    2DUP ISBN-13-DIGITS 13 =  SWAP 10 MOD 0=  AND
    -ROT ISBN-10-DIGITS 10 =  SWAP 11 MOD 0=  AND  OR ;
\G Leaves true if the string is an ISBN-13 or an ISBN-10 whose check digit is right.
\G An ISBN-10's check digit can be X, for 10, in either case, and anything else that isn't a digit, such as a hyphen, is skipped.
```

The `\G` lines are how Gforth gives a word its help, and Ian's Forth reads them the same way. The command loads the library, and checks each argument that `NEXT-ARG`, which Gforth has too, gives it. It gathers the numbers that aren't valid in a string with `$+!`, and prints them at the end with Gforth's `$.`. Save it beside the library as `check.fth`:

```forth isbn/check.fth
\ Lists the ISBNs on the command line that aren't valid.
REQUIRE isbn.fth

VARIABLE WRONG  0 WRONG !

: CHECK ( addr u -- )
    2DUP ISBN? IF  2DROP  ELSE  S"  " WRONG $+!  WRONG $+!  THEN ;

: CHECK-ALL ( -- )
    BEGIN  NEXT-ARG  DUP WHILE  CHECK  REPEAT  2DROP
    ." Not valid:"  WRONG $. CR ;

CHECK-ALL
```

Before we run a program written for another Forth, we'll `--check` it. That reads the program and every file that it loads, without running any of them, and reports each word that it doesn't know, where running the program would stop at the first:

```console
$ cd isbn
$ ians-forth --check check.fth
check.fth:11:27: error: $.: Unable to recognize word. [-13]
isbn.fth:14:5: error: TOUPPER: Unable to recognize word. [-13]
```

`BOUNDS` and `UNDER+` are here, as they are in Gforth, so only `TOUPPER` and `$.` are missing. Each file defines the one it uses where it's missing, with `[UNDEFINED]` and `[IF]`. Gforth skips the definitions and goes on using its own words, so the files still work there:

```forth isbn/isbn.fth
\ ISBN check digits, for ISBN-13 and ISBN-10.

[UNDEFINED] TOUPPER [IF]
    : TOUPPER ( char -- char2 )  DUP [CHAR] a [CHAR] z 1+ WITHIN IF  32 -  THEN ;
[THEN]

: ISBN-13-DIGITS ( addr u -- sum count )
    0 0 2SWAP BOUNDS ?DO
        I C@ [CHAR] 0 -  DUP 10 U< IF
            OVER 1 AND IF  3 *  THEN
            UNDER+ 1+
        ELSE
            DROP
        THEN
    LOOP ;

: ISBN-10-DIGIT ( char -- n )
    TOUPPER  DUP [CHAR] X = IF  DROP 10  ELSE  [CHAR] 0 -  THEN ;

: ISBN-10-DIGITS ( addr u -- sum count )
    0 0 2SWAP BOUNDS ?DO
        I C@ ISBN-10-DIGIT  DUP 11 U< IF
            OVER 10 SWAP - *  UNDER+ 1+
        ELSE
            DROP
        THEN
    LOOP ;

: ISBN? ( addr u -- flag )
    2DUP ISBN-13-DIGITS 13 =  SWAP 10 MOD 0=  AND
    -ROT ISBN-10-DIGITS 10 =  SWAP 11 MOD 0=  AND  OR ;
\G Leaves true if the string is an ISBN-13 or an ISBN-10 whose check digit is right.
\G An ISBN-10's check digit can be X, for 10, in either case, and anything else that isn't a digit, such as a hyphen, is skipped.
```

```forth isbn/check.fth
\ Lists the ISBNs on the command line that aren't valid.
REQUIRE isbn.fth

[UNDEFINED] $. [IF]
    : $. ( $addr -- )  $@ TYPE ;
[THEN]

VARIABLE WRONG  0 WRONG !

: CHECK ( addr u -- )
    2DUP ISBN? IF  2DROP  ELSE  S"  " WRONG $+!  WRONG $+!  THEN ;

: CHECK-ALL ( -- )
    BEGIN  NEXT-ARG  DUP WHILE  CHECK  REPEAT  2DROP
    ." Not valid:"  WRONG $. CR ;

CHECK-ALL
```

Now the command runs:

```console
$ ians-forth check.fth 978-0-9958473-0-9 978-0-9958473-0-6 0-9958473-8-x 0-9958473-8-5
Not valid: 978-0-9958473-0-6 0-9958473-8-5
```

A missing word sometimes has another name here, and `ians-forth --search` with the other Forth's name often finds it, since the help of many words says what other Forths call them, as `ians-forth --search TOUPPER` finds `UPPER`, which changes the small letters of a whole string to capitals.

Missing words are the easy part, since `--check` finds every one. What no tool can find is code that counts on something the standard leaves to each system, since the words it uses are all standard. The ones that catch Gforth code out most often here are addresses that count bytes, as in `8 +` to step over a cell, where `CELL+` works everywhere, strings whose lengths are taken as their sizes in bytes, and code that changes where a word returns to, as `R> DROP` and `RDROP` do in some Forths, since the return stack holds only what a program puts there. [Differences that catch code out](Conformance.md#differences-that-catch-code-out) has all of them, along with the familiar names that mean something different here.

Some words are here mainly for code that comes from elsewhere. All of the 2012 standard is, including words that many programs never use, such as `N>R` and `NR>`, which move a counted group of items to the return stack and back, and `SUBSTITUTE`, `REPLACES` and `UNESCAPE`, which fill in named placeholders in text. `ATOMIC@`, `ATOMIC!`, `ATOMIC-XCHG` and `ATOMIC-CAS` follow a proposal for the next standard, for Forths whose tasks run at the same time, and they work here too, though with tasks that take turns, `@` and `!` can't be interrupted anyway. `<=` compares as its name says, where `> 0=` is the portable way to write it, `FRESH-LINE` starts a new line only when the output isn't at the start of one already, and `SIGNUM` leaves the sign of a float:

```forth
-2.5E SIGNUM F.  0E SIGNUM F.  2.5E SIGNUM F.  \ -1. 0. 1.
```

### Using it as a library

A program of our own can use the library's words as they are. `INCLUDE` loads a file each time it's used, and `REQUIRE` only the first time, and a path that isn't full is looked for beside the file that's loading it, and then in the current folder, so a program can load its own files from wherever it's run. Here `ISBN?` picks out the wrong numbers in a list that `SPLIT` breaks up, with a word of our own for each piece:

```forth
INCLUDE isbn/isbn.fth
: .WRONG ( addr u -- )  2DUP ISBN? IF  2DROP  ELSE  TYPE SPACE  THEN ;
S" 978-0-9958473-0-9,979-8-88841-206-1,979-8-88841-206-0" ',' ' .WRONG SPLIT  \ 979-8-88841-206-1
```

Loaded with `INCLUDE`, the library's words go in with ours, in `FORTH`. A library that defines a word with the name of a built-in word, as one written for another Forth easily might, warns that it replaces the built-in word, and from then on the name means the library's word, while the built-in words go on using their own.

### Testing it

The library's tests are written with `T{` and `}T`, as the standard's own tests are. Other Forths load those words from `ttester.fs`, and Ian's Forth has them built in, so the test file loads `ttester.fs` only where `T{` isn't defined already. Save it in the `isbn` folder as `isbn-test.fth`:

```forth isbn/isbn-test.fth
[UNDEFINED] T{ [IF]
    REQUIRE ttester.fs
[THEN]
REQUIRE isbn.fth

TESTING ISBN?
T{ S" 978-0-9958473-0-9" ISBN? -> TRUE }T
T{ S" 978-0-9958473-0-6" ISBN? -> FALSE }T
T{ S" 978-0-9958473" ISBN? -> FALSE }T
```

`--test` runs it, and `--cover` lists the definitions that the tests never ran, of which there are none here:

```console
$ ians-forth --test --cover isbn-test.fth
3 tests passed.
All 5 definitions ran.
```

A test that fails prints the test, with its file, line and column, and what the code left instead, and `--test` then leaves with exit status 1, so a CI job stops there. [Testing](Testing.md) has the rest, such as testing what a word prints, and testing a property with random inputs.

### Making it a package

Loaded with `INCLUDE`, the library works, but its words land among the program's, the program has to know where the file is, and nothing notices when the file changes. A package fixes all three. Its words go in a word list of their own, a program names it and the version it wants in its project file, and `project.lock` notices any change. A package is a git repository with its main file, named after the package, at the top, so `isbn` is nearly one already. It needs a project file of its own, to say which version of Ian's Forth it needs, and a version, which is a git tag:

```forth isbn/project.fth
\ isbn checks the check digits of ISBN-13 and ISBN-10 numbers
IANS-FORTH 0.12.0
```

```console
$ git init -q
$ git add .
$ git commit -q -m "Check ISBN numbers"
$ git tag v1.0.0
```

A program that uses the package lives in a folder with a project file of its own. Its `DEPENDS` line gives the name that the program calls the package, where its repository is, which can be a folder on your computer, and the version to use. Make a folder called `shelf` beside `isbn`, and save this in it as `project.fth`:

```forth shelf/project.fth
\ Checks the books on a shelf
DEPENDS isbn ../isbn v1.0.0
```

Then save the program beside it as `shelf.fth`. It checks each line of its standard input:

```forth shelf/shelf.fth
REQUIRE isbn

: .BOOK ( addr u -- )
    2DUP ISBN? IF  ." ok     "  ELSE  ." wrong  "  THEN  TYPE CR ;

STDIN ' .BOOK EACH-LINE
```

And save a list of books for it to check as `books.txt`:

```text shelf/books.txt
978-0-9958473-0-9
979-8-88841-206-1
0-9958473-8-X
```

`ians-forth --get` fetches the package into a `packages` folder beside the project file, and records what it got in `project.lock`. `REQUIRE isbn` then checks the package's files against the lock, and loads them:

```console
$ cd ../shelf
$ ians-forth --get
Got isbn v1.0.0
$ ians-forth shelf.fth < books.txt
ok     978-0-9958473-0-9
wrong  979-8-88841-206-1
ok     0-9958473-8-X
```

The `\G` lines are the package's help now, which `--help` shows in the project, along with which package to `REQUIRE`:

```console
$ ians-forth --help 'isbn?'
ISBN? ( addr u -- flag )

Leaves true if the string is an ISBN-13 or an ISBN-10 whose check digit is right.
An ISBN-10's check digit can be X, for 10, in either case, and anything else that isn't a digit, such as a hyphen, is skipped.

ISBN? is in the isbn package, so REQUIRE isbn first.
```

Commit the `packages` folder and `project.lock` along with the program, so that it still runs if the package's repository changes or goes away. `--get --check` then checks the `packages` folder against `project.lock`, without git or the network:

```console
$ ians-forth --get --check
Checked isbn v1.0.0 from ../isbn
```

With a `MAIN` line in its project file, `ians-forth --build` in the `shelf` folder makes the program into a command that carries the package with it. [Writing a Package](WritePackage.md) goes on from here: starting a package from the template, keeping its helper words out of sight with `PACKAGE` and `PUBLIC`, giving it a page of reference, testing it on Linux, macOS and Windows, and publishing it on GitHub for other people to use.

## What it isn't

Ian's Forth's tasks take turns rather than running at once. Each one is a thread of the operating system, but only one of them runs at a time, and it keeps the turn until it waits or uses `PAUSE`, so a long computation needs a `PAUSE` in its loop. Tasks are for waiting on several things at once, then, rather than for using more cores, and a program can count on thousands of them at once, but not tens of thousands, as [Tasks take turns](Design.md#tasks-take-turns) explains.

A package isn't a sandbox. Loading one runs its code with your authority, as loading a library does in any language, so it can read and write your files, run other programs and use the network. `--get` fetches a package without running any of it, so you can read it first, and `project.lock` makes sure that it hasn't changed since, but nothing limits what it does once it loads. [Code runs with your authority](Design.md#code-runs-with-your-authority) says where the fences are.

And some things aren't there at all. There's no assembler, so no `CODE` or `;CODE`, since Ian's Forth compiles definitions into code of its own rather than into machine code, and there's no `EDITOR`, or `FORGET`, whose job `MARKER` does. Ian's Forth isn't statically typed, and has no classes, since interfaces do their job. There's no central registry of packages, since a package is a git repository, and GUI toolkits, scientific computing and specialized protocols are left to other people's packages. [What it isn't](Design.md#what-it-isnt) says why.
