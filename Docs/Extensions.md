Ian's Forth combines standard Forth with practical facilities for concurrency, modularity, scripting and application development, and this page is a tour of the words it adds to the [Forth 2012 standard](Conformance.md). Where another Forth, such as Gforth, already had a word for something, Ian's Forth uses its name, and a few of the words come from the next version of the standard. [Design Principles](Design.md) explains how they're chosen and shaped. `HELP` explains any of them at the prompt, and the [reference](https://ian.wold.guru/Forth/reference.html) has them all.

## From the next standard

The next version of the standard has already accepted a few words, and Ian's Forth has them now. Quotations are the biggest: a definition without a name, written between `[:` and `;]` inside another definition, which leaves its execution token for later:

```forth
: TWICE ( xt -- )  DUP EXECUTE EXECUTE ;
: GREET ( -- )  [: ." Hello " ;] TWICE ;
GREET  \ Hello Hello
```

The others are `FIND-NAME` and `FIND-NAME-IN`, which look up words, `VOCABULARY`, which makes a word list with a name, and `CS-DROP`, which helps in defining new control structures.

Ian's Forth's own words that run a word take its execution token last, as `EACH-LINE`, `SORT` and `GLOB` do, so a quotation can follow the data it works on.

## Tasks

Tasks run words side by side, following the multitasking proposal for the next standard. They take turns: each runs until it waits, as `MS` does, or gives the others a turn with `PAUSE`. At the prompt, tasks take their turns while Ian's Forth waits for you to type.

The [tutorial](Tutorial.md) shows how to start a task, and the [tasks guide](Tasks.md) goes further. `GET` and `RELEASE` keep tasks from getting in each other's way, and `+USER` gives each task its own copy of a variable, which `CATCH-RESTORES` has `CATCH` put back when a word fails. Each task also has its own stacks, `BASE`, `PAD` and pictured numeric output, and its own redirected output, file system, HTTP headers and log fields. Each has its own text interpreter too, with its own `STATE`, input source and search order, so a task can `EVALUATE` text or define words while another task, or you at the prompt, is partway through a definition. The dictionary is shared, so a word one task defines is there for all of them as soon as its `;` runs. A task that `REQUIRE`s a package another task is still loading waits for it, so the package loads once.

`JOIN` waits for a task's word to finish, and throws the exception that stopped it, if one did. `KILL` cancels a task by throwing -299 at its next wait, so its `CATCH`es and cleanup run, and `TASK-STATE` says whether a task is running, waiting, or has ended, failed or been cancelled. When a program's file ends, Ian's Forth waits for its tasks to finish before it leaves.

`START-TASK-WITH` starts a task with values on its stack, and `EXECUTE-TASK`, from Gforth, makes a task in memory of its own and starts it, for a program that decides as it runs how many tasks it needs. `TASK-GROUP-EXECUTE` runs a word and waits for every task that it starts, as Go's errgroup does: when one of them fails, it cancels the rest and throws the first exception.

Channels pass numbers and strings from one task to another, as Go's do. `CHANNEL` makes one, `SEND` and `RECEIVE` pass numbers through it, and `SEND$` and `RECEIVE$` pass copies of strings, each waiting while the channel is full or empty. `CLOSE-CHANNEL` tells the tasks that receive that nothing more is coming, and `WAIT-CHANNELS` waits, with a time limit, for whichever of several channels has something first.

## Memory and resources

`SCOPE-EXECUTE` runs a word, and when the word ends, whether it returns or throws, gives back what `FREE-LATER`, `CLOSE-LATER` and `EXECUTE-LATER` registered inside it, as Go's `defer` does. `OPEN-FILE-EXECUTE`, `ALLOCATE-EXECUTE`, `TABLE-EXECUTE` and the other words like them open something for a word and give it back when the word ends. Each of those three leaves a registration, which `HAND-OVER` moves to the scope around this one, `GIVE` moves to another task, and `DISMISS` cancels. Every word that leaves something says in its help how long it lasts: until you give it back, as long as what it came from, or, for a short-lived string, until its task runs another word that might make one, or ends. [Memory and Resources](Memory.md) goes through them.

## Scripting

A program can be a command like any other. `NEXT-ARG` reads the arguments that come after it, `GETENV` reads environment variables, and the file words read and write standard input, output and error. `SYSTEM` runs another command, and `SH-GET` leaves what it printed. `RUN`, `RUN-WITH` and `RUN-ERRORS` run a program without a shell, so its arguments need no quoting, and `OPEN-PROGRAM` writes to a program and reads what it prints at the same time. `PIPE-ERRORS` and `PROGRAM-ERRORS` read what it prints to standard error as a file of its own, `STOP-PROGRAM` asks it to stop, and `PROGRAM-DIR-EXECUTE` and `PROGRAM-ENV-EXECUTE` give the programs that one word runs a folder and environment variables of their own. Other tasks take their turns while a command runs, and `TIMEOUT-EXECUTE` stops a word, and the command it waits for, when its time is up. `OUTFILE-EXECUTE`, from Gforth, runs a word with everything that it prints going to a file, a pipe or a socket, and `>STRING-EXECUTE` leaves what it printed as a string.

`SLURP-FILE` and `SPIT-FILE` read and write a whole file in one go, `EACH-LINE` works through a file a line at a time, `GLOB` finds files with a pattern such as `src/**/*.fth`, and `EACH-PATH` walks a folder and everything in it. `COPY-FILE`, `DELETE-TREE`, `FILE-MODIFIED` and `SET-FILE-MODE` do what `cp`, `rm -r`, `stat` and `chmod` do, and `TEMP-FILE` and `TEMP-DIR` make files that only you can read. `BASENAME`, `DIRNAME`, `EXTENSION` and `PATH-JOIN` take paths apart and put them together, `PATH-CLEAN`, `FULL-PATH`, `RELATIVE-PATH` and `REAL-PATH` tidy and resolve them, and `HOME-DIR`, `CONFIG-DIR` and `CACHE-DIR` leave the folders where a program keeps its files on each operating system. `FILE-SYSTEM-EXECUTE` runs a word with another file system in place of the disk, as Go's io/fs does, such as one in memory from `MEMORY-SYSTEM` for a test, or a zip or tar file from `ZIP-SYSTEM` or `TAR-SYSTEM`.

`S>FILE` turns a string into a file, so the words that read files read text in memory too, and `$>FILE` adds what's written to it to a string. `COPY-FID` copies the rest of one file into another, such as a download into a file, and `COPY-EXACTLY` copies so many characters of it. `OPEN-CONCAT`, `OPEN-LIMIT`, `OPEN-SLICE`, `OPEN-COUNTING`, `OPEN-TEE` and `OPEN-FANOUT` put a stream through others on its way, as Go's io package does, `OPEN-HASH` hashes what's written to it, `OPEN-BUFFERED` gathers short writes to a socket or a program, and `MEMORY-PIPE` joins two tasks as a pipe joins two programs, as [Streams](Scripting.md#streams) shows. `SETENV` sets an environment variable for the commands a program runs, and `SH-QUOTE` quotes text for the shell, so a name with spaces or quotes in it can go in a command safely. Gforth's `EXCEPTION` gives a message of a program's own a number for `THROW`, and the message is what's printed when nothing catches it. `THROW$` throws a number with a message made as the program runs, or puts what the program was doing in front of an error it just caught, and Gforth's `ERROR$` and the new `ERROR-LOCATION` give a caught error's message and place, to log them.

A program that runs for a while can keep a log, as Go's log/slog does. `LOG-INFO`, `LOG-DEBUG`, `LOG-WARN` and `LOG-ERROR` write a line on standard error with the time, the level and a message, and `LOG-FIELD` and `LOG-FIELD#` add values with keys to the next one. `LOG-LEVEL` leaves out the lines below a level, `LOG-JSON` writes them as JSON, and `LOG-FID` sends them to a file instead, or `LOGFILE-EXECUTE` sends one task's lines there while a word runs. A line from any task but the main one has the task's name in a `task` field.

The command line has more to offer too. `-e` runs code without a file, `-n` runs it on every line of standard input, `--watch` runs a program again each time you save it, `--check` reports what's wrong with a program without running it, `--lsp` gives the same to an editor, `--mcp` gives a coding agent the help, the checker and the tests as tools, `--portability` lists the words a program uses from outside the standard, and `--build` makes a program into a command of its own. `SWITCH`, `NUMBER-OPTION`, `DURATION-OPTION` and `TEXT-OPTION` declare a program's own options, and `PARSE-OPTIONS` reads them in the style of GNU's tools and answers `--help`, so a program built that way takes options as other commands do. `PARSE-SETTINGS` reads the same settings from a JSON file and environment variables too, `MANDATORY` marks one that has to be given, and `USAGE-ERROR` reports what the program checks itself. The [scripting guide](Scripting.md) shows all of these at work.

## Packages

`REQUIRE markdown` loads a package, which is a folder of Forth that someone else wrote, by its name. It finds the package through the `DEPENDS` line with that name in the program's project file, or in your own packages folder outside a project, checks its files against `project.lock`, and loads it against the built-in words, so nothing the program has defined can change what the package's code means. The package's words go in a word list named for it, which `REQUIRE` adds to the search order, and `PACKAGE-PATH` finds the package's own files.

A program's project file, `project.fth`, names the packages it uses with `DEPENDS`, and `ians-forth --get` fetches them from their git repositories, picks one version of each, and records what it got in `project.lock`. `MAIN` and `OUTPUT` tell `--build` which program to make, `EMBED` names data files to put inside it, and `IANS-FORTH` names the oldest Ian's Forth that a program or package works with. A program finds its data files with `PROGRAM-PATH`, which leads to the ones beside its main file before it's built and to the ones inside it afterwards, so it runs the same either way.

SwiftForth's `PACKAGE`, `PRIVATE`, `PUBLIC` and `END-PACKAGE` keep the words that only help a package's other words out of sight. The [packages guide](Packages.md) covers using and writing packages, and the [package tutorial](WritePackage.md) writes one from start to finish.

## Calling C

Gforth's `C-LIBRARY`, `ADD-LIB` and `C-FUNCTION` declare the functions of a C library, and the words they define call them with the stacks' values, converted by the types in the declaration:

```forth
C-LIBRARY math
C-FUNCTION HYPOTENUSE hypot r r -- r
END-C-LIBRARY
3e 4e HYPOTENUSE F.  \ 5.
```

Nothing is compiled, so a package can bind a library in Forth, as the sqlite package that comes with Ian's Forth binds SQLite, and carry a copy of the library for the platforms that lack one. `C-CALLBACK` makes a function pointer that runs a Forth word, `C-HANDLE` makes a type for the pointers that C gives back, which become handles that check their type, and `BLOCKING` lets other tasks run while a function waits. `NATIVE-ALLOCATE` and the words like `NATIVE-L@` work with memory that C can use, since Forth's memory is cells. The [Calling C guide](CallingC.md) shows each of them, and `\G` documents a binding's words so that `HELP` explains them as it does the built-in ones.

## Interfaces

An interface is a set of words that different kinds of value each do in their own way. They're for what Go's interfaces are for, but an implementation names the interfaces it implements rather than matching them by shape, and Ian's Forth checks them as a program loads and runs rather than when it compiles. Gforth's `INTERFACE`, `SELECTOR` and `END-INTERFACE` declare one, and `BEGIN-IMPLEMENTATION`, `IMPLEMENTATION` and `END-IMPLEMENTATION` say what its words do for one kind of value:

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

A word that uses `AREA` works on any shape, so a program can choose an implementation while it runs, and its tests can give it a stand-in. `IMPLEMENTS?` checks whether a value has an interface, so a word can do more for the values that can. The [interfaces guide](Interfaces.md) builds a program for a weather station that reads a board over a serial port, a simulation, or recorded readings.

File ids are values of Ian's Forth's own interfaces, `READER`, `WRITER`, `CLOSER` and `SEEKER`, whose selectors are the standard file words, so a program can [make a file id](Scripting.md#making-a-file-id-in-forth) that `READ-LINE`, `EACH-LINE`, `OUTFILE-EXECUTE` and every other word that takes one works on. File systems are values of `FILE-SYSTEM`, so a program can make [one of its own](Scripting.md#file-systems) too.

## Text and data

`FORMAT` fills in the placeholders in a string, with widths that line values up, as C's `printf` does. `TABULATE` lines up text whose cells are split by tabs, `SPLIT` breaks a string into pieces, and `$!` and `$+!` keep a string of any length in a variable:

```forth
3 10 S" %d of %d done" FORMAT TYPE  \ 3 of 10 done
S" Ada" 1815 S" [%-8s|%6d]" FORMAT TYPE  \ [Ada     |  1815]
```

`TEMPLATE` turns text with Forth code between `{{` and `}}` into a word that prints the text, with what the code prints in its place, and `TEMPLATE-FILE` reads the text from a file. The code all goes into one definition, so a loop can start in one block and end in another:

```forth
S" {{ 4 1 DO }}<li>{{ I N>S TYPE }}</li>{{ LOOP }}" TEMPLATE EXECUTE  \ <li>1</li><li>2</li><li>3</li>
```

With `HTML-ESCAPE` set, templates escape what their code prints to suit where it lands in a web page, as Go's html/template does, and `RAW-TYPE` prints HTML that the program trusts.

Regular expressions, written the way .NET writes them, find text with `MATCH?` and change it with `REPLACE-ALL`:

```forth
S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" S" $3/$2/$1" REPLACE-ALL TYPE  \ 25/12/2026
```

`SCANNER` and `SCAN?` read text a token at a time with regular expressions, in time that grows with the text's length, which is what a parser needs, and the [parser tutorial](Parser.md) writes one. Gforth's `SCAN` and `SKIP` find characters in a string, `LETTER?`, `SPACE?`, `UPPER?`, `LOWER?` and `DIGIT?` check what kind of character something is, and `XC-CATEGORY` leaves Unicode's category for it.

`NOW` leaves the time as Unix time, in seconds. `S>TIME?` reads dates as ISO 8601 and HTTP headers write them, and `TIME>S` writes them with the placeholders that the `date` command uses. `UTC-OFFSET` and `ZONE-OFFSET` turn UTC into local time, `TIME>ZONE-DATE` and `ZONE-DATE>TIME` add days and months in a time zone, and `S>DURATION?` reads durations such as `1h30m`:

```forth
S" 2026-12-14T09:30:00Z" S>TIME? DROP S" %A %-d %B" TIME>S TYPE  \ Monday 14 December
```

`CAPSCOMPARE`, from Gforth, compares strings without minding capitals, by Unicode's case folding, which `CASEFOLD` leaves, and `>NFC` and `>NFD` write text that looks the same in the same way. `EDIT-DISTANCE` counts how many letters it takes to turn one string into another, which is how Ian's Forth suggests a word when you mistype one.

A vector is a list that grows as you add to it, and a table keeps a value under each string, in the order they were stored until `SORT-TABLE` or `SORT-KEYS` sorts them. `INSERT-NTH` and `REMOVE-NTH` change a vector anywhere in it, `BINARY-SEARCH` finds an item in sorted cells and `REVERSE` turns them around, and `HEAP-PUSH` and `HEAP-POP` keep a vector as a priority queue, as Go's container/heap does. There are words to read and write JSON and CSV, to read XML, to make text safe to put in a web page with `>HTML`, and to work with bytes: UTF-8 and UTF-16, base64 and base32, slices that can't run past the end, integers and floats in a file format's byte order, checksums such as `CRC32`, hashes such as `SHA256`, keys made from passwords, and secure random bytes. [Text and Data](Data.md) goes through each of them.

`GZIP` and `GUNZIP` compress and unpack data with a deflate of Ian's Forth's own, and `OPEN-GUNZIP` unpacks a file as it's read, so `EACH-LINE` goes through a `.gz` log a line at a time. `UNZIP-FILE` and `UNTAR-FILE` read a file out of a zip or tar archive, and since a `.xlsx` spreadsheet is a zip file of XML, the XML words can read what's in it.

## Networking

`HTTP-GET` fetches a web page, over HTTP or HTTPS, and the words for the other methods, such as `HTTP-POST`, talk to web services. They're in the `net` package, which comes with Ian's Forth, after `REQUIRE net`, and go through libcurl on Linux and macOS and WinHTTP on Windows.

Sockets make TCP connections that the file words read and write as bytes, `OPEN-TEXT` puts a layer of UTF-8 text over one, and `SERVE` runs a word on every connection to a port, so a server only takes a few lines. `HTTP-SERVE` runs a word on every HTTP request instead, which reads the request with words such as `REQUEST-PATH` and `REQUEST-FORM` and answers it with `RESPOND`, so a program can serve its own pages and APIs. UDP sockets send and receive datagrams, `SET-SOCKET-TIMEOUT` keeps a read from waiting for ever, and `LOOKUP-HOST` finds the addresses that a name stands for. These words are in the `NET` word list, and [Networking](Networking.md) shows them at work, with `IP?` and `IP-IN?`, which check addresses and ranges without the network, while [Building a Web App](WebApp.md) builds a small site with them.

`OPEN-SERIAL` opens a serial port, which is how a computer talks to a microcontroller board such as an Arduino, and the file words read and write its bytes like a socket's. `EACH-SERIAL-PORT` finds the ports a computer has. They're in the `serial` package, which comes with Ian's Forth, after `REQUIRE serial`, and [Networking](Networking.md) has an example of each.

## Databases

`OPEN-DB` opens a database with a driver that it names, and `EXEC-SQL` runs SQL on it, as Go's database/sql does, so the words that use a database work the same whatever the driver. `PREPARE` makes a statement whose parameters `BIND` and the other binding words fill in, `STEP` runs it a row at a time, and `COLUMN@` and the other column words read each row, while `EACH-RESULT` runs a word on every row. `DATABASE` and `STATEMENT` are the interfaces that a driver implements, and `SQL-DRIVER` registers it. These words are in the `SQL` word list, and the `sqlite` package, which comes with Ian's Forth, adds the driver for SQLite after `REQUIRE sqlite`, over the SQLite that the system has. [Databases](Databases.md) shows them at work, writes a driver, and talks to Redis over a socket.

## The terminal

`FG` and `BG` color what's printed, and `BOLD`, `UNDERLINE` and the other styles change how it looks:

```forth
: PASSED ( -- )  GREEN FG ." passed" DEFAULT-COLOR ;
PASSED  \ passed
```

Colors only reach a terminal, so output that goes to a file stays plain. Other words move the cursor around the screen and hide it, `ALTERNATE-SCREEN` draws on the terminal's second screen, as editors do, and [Implementing the Game Snake](Snake.md) puts them to work.

`SPARKLINE` draws numbers as a row of bars, and `PLOT` draws a graph of a word with braille characters:

```forth
CREATE TEMPS  12 , 15 , 19 , 23 , 21 , 16 ,
TEMPS 6 SPARKLINE  \ ▁▃▅█▇▄
```

`PLOT-DATA`, `HISTOGRAM` and `BAR-CHART` draw charts of the numbers that a program has, and `SAVE-CHART` saves the last chart as a PNG or SVG picture. The `turtle` package, which comes with Ian's Forth, has turtle graphics, as in Logo, which draw in the terminal and save pictures as SVG or PNG, after `REQUIRE turtle`. [The Terminal](Terminal.md) has more about all of these.

## Numbers

Big integers can have millions of digits. They live on a stack of their own, like floating-point numbers, and their words start with `B`:

```forth
BIG 2 100 B** B.  \ 1267650600228229401496703205376
```

`B**MOD`, `BMODINV` and `BPRIME?` do the arithmetic that cryptography needs, and `B>BYTES` and `BYTES>B` turn big integers into bytes and back, so they meet the hashes. [Text and Data](Data.md) encrypts a message with RSA.

`HEX.`, `DEC.` and `BIN.` print a number in another base without changing `BASE`, and words such as `POPCOUNT` and `ROL` count and rotate bits:

```forth
255 HEX.  \ $FF
255 POPCOUNT .  \ 8
```

The statistics words, `FSUM`, `FMEAN`, `FMEDIAN`, `FSTDDEV` and `FPERCENTILE`, sum up floating-point numbers in cells, such as the ones that `FPUSH` adds to a vector. `FSUM` adds them without the rounding errors that adding them one at a time builds up, as Python's `math.fsum` does:

```forth
VECTOR VALUE READINGS
1E16 READINGS FPUSH  1E READINGS FPUSH  -1E16 READINGS FPUSH
READINGS CELL+ READINGS @ FSUM F.  \ 1.
1E16 1E F+ -1E16 F+ F.  \ 0.
```

`CHOOSE` picks a random number, `FRANDOM` and `FNORMAL` pick random floating-point numbers, and `SHUFFLE` puts cells in a random order. Setting `SEED` makes them the same each time, which helps when testing. `COUNTER` and `TIMER` measure how long something takes.

## Testing

The standard's own tests are written with `T{`, `->` and `}T`, which other Forths get by loading a file, and Ian's Forth has them built in. A test that passes prints nothing, and one that fails says what the code left:

```forth
T{ 1 2 SWAP -> 2 1 }T
T{ 1 2 + -> 4 }T
\ INCORRECT RESULT: T{ 1 2 + -> 4 }T
\ Actual: 3
```

`ians-forth --test` runs files of tests and counts how many passed, and `--cover`, or `COVERAGE` at the prompt, lists the definitions that they never ran. `PRINTS?` tests a word that prints, `FOR-ALL` tests a property with random inputs, and Gforth's `ASSERT(` checks something that should always be true inside a definition. [Testing](Testing.md) shows each of them at work.

## Developer tools

`~~` prints where it is and what's on the stack whenever a program gets to it, and `DBG` steps through a word one word at a time, running any line that you type between the steps. Gforth's `BREAK:` stops a program where it's put and steps on from there, and `--debug` stops a program at a prompt where it failed, with its stacks as they were, rather than ending it. `.TASKS` lists the tasks and what each one is waiting for. `LOCATE` shows where a word was defined, `WHERE` lists the lines that use it, and `EDIT` opens your text editor there. [Finding Bugs](Debugging.md) shows them at work.

`BENCH` times a word over many runs, and `PROFILE` shows which of your words ran while a word ran, how many times, how long each spent working, and how long it spent waiting, in `MS`, for a channel or for the network. `ians-forth --profile` does the same for a whole program, and prints the table when it ends.

Ian's Forth also warns you when a definition's stack comment doesn't match its code, which usually means something is missing:

```forth
: DOUBLE ( n -- n*2 )  DUP 2 ;
\ Warning: DOUBLE says ( n -- n*2 ) but leaves 3 items.
```

The [tutorial](Tutorial.md) shows these tools at work, in its section on finding mistakes.
