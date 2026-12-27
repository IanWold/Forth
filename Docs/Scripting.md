Ian's Forth runs programs from the command line as well as at the prompt, so you can use it for the small tools and scripts you might otherwise write for a shell. This guide assumes you've read the [tutorial](Tutorial.md), or know some Forth already.

For what a script can do with the text it reads, such as matching it or reading JSON and CSV, see [Text and Data](Data.md).

## Running a program

Give Ian's Forth a file, and it runs it and then leaves:

```sh
ians-forth hello.fth
```

With more than one file, it runs them in order, so a file can use the words that an earlier one defined.

On Linux and macOS, start a file with `#!/usr/bin/env ians-forth` to run it like any other command. Save this as `hello.fth`:

```forth hello.fth
#!/usr/bin/env ians-forth
.( Hello from a script) CR
```

Then make it executable and run it:

```console
$ chmod +x hello.fth
$ ./hello.fth
Hello from a script
```

When a program gets to the end, Ian's Forth leaves with exit status 0, which tells the shell that it worked. When an error isn't caught, it prints the error on standard error with the file, line and column it happened on, and leaves with exit status 1. Save this as `oops.fth`:

```forth oops.fth
.( Starting) CR
1 0 /
.( Never gets here) CR
```

```console
$ ians-forth oops.fth; echo "Exit status $?"
Starting
oops.fth:2:5: error: /: Division by zero. [-10]
Exit status 1
```

The number in brackets is the error's code, the one `CATCH` would leave. Editors such as VS Code and CI systems such as GitHub Actions read this form, so they can mark the line. When the error happens inside words defined in files, a line under it for each word says where that word was when the error passed through it, and [Finding mistakes](Tutorial.md#finding-mistakes) goes through reading them.

To choose the exit status yourself, use `(BYE)`, as in `3 (BYE)`. Otherwise the exit status is one of these, for a program built with `--build` as well:

| Status | When |
|---|---|
| 0 | The program got to the end, or left with `BYE` |
| 1 | An error wasn't caught, a task failed and nothing joined it, a test failed, `--check` found an error, `--check` or `--portability` couldn't read a file, or `--help`, `--search` or `--words` found nothing |
| 2 | An option or an argument was wrong, as `PARSE-OPTIONS` and `USAGE-ERROR` report, and as `ians-forth` reports for its own, such as an option it doesn't have, a command without the files it needs, as in `--test` or `--portability` on its own, `--json` or `--markdown` with a command it doesn't work with, or a line that no test starts on |
| 130 | Ctrl+C stopped it, by sending SIGINT |
| 143 | SIGTERM stopped it, as `kill`, docker and systemd send |
| 129 | SIGHUP stopped it, as a terminal sends when it closes |
| 141 | Its standard output was a pipe that was closed, as `head` closes it once it has its lines |
| n | `(BYE)` left with n |

130, 143, 129 and 141 are 128 plus the number of SIGINT, SIGTERM, SIGHUP or SIGPIPE, which is the status a shell gives a program that the signal ended, and the one `$?` leaves for a command that a program runs. A signal stops a program in order, so its scopes and its tasks' cleanup run first, and it prints no error, since being asked to stop isn't one. Then it ends as killed by the signal, as other commands do, so a shell loop that runs it stops at Ctrl+C, and a closed standard output ends it as killed by SIGPIPE. On Windows, which has no signals to end with, it leaves with 130, 143 or 141 instead. [Stopping when asked](Tasks.md#stopping-when-asked) shows how, and how a program can take the signals itself instead. A program that SIGKILL ends, as the system does when it runs out of memory, leaves 137, with no chance to run anything first.

## Code on the command line

`-e` runs the code that follows it, so a quick calculation doesn't need a file:

```console
$ ians-forth -e "2 3 + ."
5
```

`-e` can be used more than once and mixed with files, and they all run in order. Save this as `square.fth`:

```forth square.fth
: SQUARE ( n -- n*n )  DUP * ;
```

```console
$ ians-forth square.fth -e "12 SQUARE ."
144
```

`-n` runs its code once for each line of standard input, with the line on the stack as a string. This prints the lines that have `error` in them:

```console
$ printf 'ok\nerror: disk full\nok\n' | ians-forth -n '2DUP S" error" SEARCH NIP NIP IF TYPE CR ELSE 2DROP THEN'
error: disk full
```

The code is compiled once before the first line, as if it were a definition, so it can use `IF`, loops, and any word you've defined. The string only lasts until the code finishes with that line, so copy it with `MOVE` if you need it for longer.

A `-e` before `-n` runs before the first line, and a `-e` after it runs once standard input ends. The stack carries over from line to line, so this counts the lines:

```console
$ printf 'one\ntwo\nthree\n' | ians-forth -e 0 -n '2DROP 1+' -e .
3
```

If the code fails on a line, the error says which line of standard input it was on, as in `stdin:3:`.

## Arguments and the environment

Anything after a file is passed to the program. `NEXT-ARG` uses up the next argument and leaves it as a string, or leaves `0 0` once they've all been used. Save this as `greet.fth`:

```forth greet.fth
: GREET-ALL ( -- )
    BEGIN NEXT-ARG DUP WHILE ." Hello, " TYPE ." !" CR REPEAT 2DROP ;
GREET-ALL
```

```console
$ ians-forth greet.fth Ada Grace
Hello, Ada!
Hello, Grace!
```

Before the first file, an argument that starts with `--` is one of Ian's Forth's own options, so a misspelled one is reported rather than looked for as a file, and Ian's Forth leaves with exit status 2 without running anything after it:

```console
$ ians-forth --verison; echo "Exit status $?"
Unknown option --verison.
Did you mean --version?
Exit status 2
```

`ARG` leaves an argument without using it up: `1 ARG` is the next one, and `0 ARG` is the name of the program, `ians-forth`. `ARGC @` is how many there are, counting `0 ARG`. When a program ends, Ian's Forth runs any arguments that are left as programs too, so use up the ones that are meant for yours. For options such as `-v` and `--port 9000`, see the section on options at the end.

`GETENV` leaves the value of an environment variable, or an empty string if there isn't one with that name:

```console
$ GREETING=Hi ians-forth -e 'S" GREETING" GETENV TYPE'
Hi
```

`SETENV` sets one, taking the value first and then the name, as `!` takes the value and then the address. The programs that it runs see it too, whether `RUN` starts them or the shell does, and an empty value removes it:

```forth
S" Ada" S" GREETING_NAME" SETENV
S" printenv" S" GREETING_NAME" 2 RUN  2DUP TYPE  DROP FREE THROW  \ Ada
S" echo Hello, $GREETING_NAME" SYSTEM  \ Hello, Ada
S" " S" GREETING_NAME" SETENV
```

The environment belongs to the whole program, so a variable that one task sets is set for every task. To give a variable only to the programs that one word starts, `PROGRAM-ENV-EXECUTE` runs the word with it, as [Running other commands](#running-other-commands) shows.

`HOME-DIR` leaves the folder that's yours on the computer. `CONFIG-DIR` leaves the folder where programs keep their settings, and `CACHE-DIR` the one where they keep files that they could make again, such as downloads. They're in different places on Linux, macOS and Windows, so a program that uses them keeps its files where people expect them on each.

## Standard input and output

`STDIN`, `STDOUT`, and `STDERR` stand for standard input, output, and error, and the file words work on them as if they were files. `EACH-LINE` runs a word on every line that's left in a file, so this numbers the lines that are piped into it. Save this as `number.fth`:

```forth number.fth
VARIABLE #LINES
: NUMBERED ( addr u -- )  1 #LINES +!  #LINES @ 3 .R SPACE TYPE CR ;
STDIN ' NUMBERED EACH-LINE
```

```console
$ printf 'first\nsecond\n' | ians-forth number.fth
  1 first
  2 second
```

`READ-LINE` reads one line at a time instead, and `SLURP-FID` leaves everything that's left as one string.

Messages that aren't part of a program's output belong on standard error, so they still show up when the output is piped somewhere else:

```forth
S" Something went wrong" STDERR WRITE-LINE THROW  \ Something went wrong
```

A pipe or a file gets exactly what the program wrote to standard output, text or bytes, so a program that writes a gzip stream through `STDOUT >BYTES` can go in front of `gzip -dc`, and one that prints `42` without `CR` leaves just `42` in the file. On a terminal, Ian's Forth ends a line that the program left unfinished, when the program ends and before it prints an error or a warning, so the shell's prompt and the message each start on a line of their own. When standard output and standard error go to the same pipe or file, as they do with `2>&1`, a message that comes after an unfinished line starts partway along it, as it would for other commands.

When standard output is a pipe and the command at the other end stops reading, as `head` does once it has its lines, printing throws exception -308. A program that doesn't catch it ends straight away, without an error message, as killed by SIGPIPE, as other commands do, so the shell shows exit status 141, and a program that prints for ever can still go in front of `head`:

```console
$ ians-forth -e ': AGREE ( -- )  BEGIN ." y" CR AGAIN ;  AGREE' | head -n 2
y
y
```

## Errors

To stop with a message of its own, a program can make an exception with `EXCEPTION`, which leaves a number for `THROW`. When nothing catches it, Ian's Forth prints the message, and a program run from the command line ends with exit status 1:

```forth
S" Requires a file name." EXCEPTION CONSTANT NO-FILE
: FILE-ARG ( -- addr u )  NEXT-ARG DUP 0= IF NO-FILE THROW THEN ;
' FILE-ARG CATCH NO-FILE = .  \ -1
```

`CATCH` can tell each exception apart from Forth's own, since each one has a number of its own.

`THROW$` throws a number with a message that the program makes as it runs, so the message can say which value was wrong. It takes the number first, as `THROW` does, and 0 throws nothing:

```forth
: CHECK-DAYS ( n -- n )  DUP 1 15 WITHIN 0= IF -24 S" Requires from 1 to 14 days." THROW$ THEN ;
30 CHECK-DAYS  \ CHECK-DAYS: Requires from 1 to 14 days.
```

Given the number of the error that `CATCH` just caught, `THROW$` throws that error again with the new text in front. The message then says what the program was doing and still says why it failed, and the trace still shows where. Save this as `stations.fth`:

```forth stations.fth
: LOAD-STATIONS ( -- )  S" stations.json" SLURP-FILE 2DROP ;
: SETUP ( -- )  ['] LOAD-STATIONS CATCH ?DUP IF S" Unable to load the stations." THROW$ THEN ;
SETUP
```

```console
$ ians-forth stations.fth
stations.fth:3:1: error: Unable to load the stations: SLURP-FILE: File not found: stations.json [-38]
  at LOAD-STATIONS (stations.fth:1:43)
  at THROW$ (built in)
  at SETUP (stations.fth:2:82)
```

A program that carries on after an error can log it instead. `ERROR$` leaves the message of the error with a number that the task caught last, and `ERROR-LOCATION` leaves where it happened, as the trace's lines show it:

```forth
: LOAD-STATIONS ( -- )  S" stations.json" SLURP-FILE 2DROP ;
: SETUP ( -- )  ['] LOAD-STATIONS CATCH ?DUP IF S" Unable to load the stations." THROW$ THEN ;
: LOG-FAILURE ( n -- )  DUP ERROR-LOCATION S" at" LOG-FIELD  ERROR$ LOG-ERROR ;
: START ( -- )  ['] SETUP CATCH ?DUP IF LOG-FAILURE THEN ;
START  \ 2026-12-14T09:30:00Z ERROR Unable to load the stations: File not found: stations.json at=LOAD-STATIONS
```

In a file, the place has the file, line and column too, such as `LOAD-STATIONS (stations.fth:1:43)`.

An error that a task passes on through `JOIN` keeps the task's trace, with an `in task` line where the task's part of it ends, and `ERROR-LOCATION` ends with the task's name. An error in a package's words starts with the package's name, such as `tides: Requires a station other than 0.`, so it's clear which package it came from, and it leaves out the words the package keeps private, so it names the word that the program called. And a program that runs out of memory throws -59, which `CATCH` can catch as it catches any other error.

## Files

`SPIT-FILE` writes a string to a file, replacing what was in it, and `SLURP-FILE` reads a whole file back as a string:

```forth
S\" milk\neggs\n" S" shopping.txt" SPIT-FILE
S" shopping.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ milk
\ eggs
```

`SLURP-FILE` puts the string in memory reserved by `ALLOCATE`, so give it back with `FREE` once you've finished with it.

To work through a file a line at a time, open it and use `EACH-LINE`:

```forth
: ITEM ( addr u -- )  ." - " TYPE CR ;
S" shopping.txt" R/O OPEN-FILE THROW VALUE SHOPPING
SHOPPING ' ITEM EACH-LINE  \ - milk
\ - eggs
SHOPPING CLOSE-FILE THROW
```

The word comes last, so inside a definition a quotation can take its place:

```forth
: SHOUT ( n -- )  [: ." - " TYPE ." !" CR ;] EACH-LINE ;
S" shopping.txt" R/O OPEN-FILE THROW TO SHOPPING
SHOPPING SHOUT  \ - milk!
\ - eggs!
SHOPPING CLOSE-FILE THROW
```

A line can be as long as a string can, which is too long to keep for a file that came from somewhere else, such as a log or an upload. `EACH-LINE-UP-TO` keeps at most so many characters of each line, and gives its word a flag that's true for a line that was longer, whose rest it reads and leaves out:

```forth
: SHORT-ITEM ( addr u flag -- )  >R  ." - " TYPE  R> IF ." ..." THEN CR ;
S" shopping.txt" R/O OPEN-FILE THROW TO SHOPPING
SHOPPING 3 ' SHORT-ITEM EACH-LINE-UP-TO  \ - mil...
\ - egg...
SHOPPING CLOSE-FILE THROW
```

If reading a line fails, as it can for a file that isn't UTF-8 under `UTF8 STRICT`, both words say which line it was.

`OPEN-FILE-EXECUTE` opens a file, runs a word with the file id on top of the stack, and closes the file when the word ends, even if it throws an exception, so a word can't leave it open:

```forth
S" shopping.txt" R/O ' SHOUT OPEN-FILE-EXECUTE  \ - milk!
\ - eggs!
```

[Memory and Resources](Memory.md) has more words like it, for memory, tables and the other things that a program gives back.

The standard file words, such as `OPEN-FILE`, `READ-LINE`, and `WRITE-LINE`, work too. Files are UTF-8 text, unless they're opened with `BIN`, which reads and writes one byte at a time, and [Streams](#streams) shows how sockets, serial ports and other programs carry bytes.

`COPY-FILE` copies a file, and `COPY-FID` copies the rest of an open file into another, which could be `STDOUT`, a socket or a pipe:

```forth
S" shopping.txt" S" shopping-copy.txt" COPY-FILE THROW
S" shopping-copy.txt" R/O OPEN-FILE THROW TO SHOPPING
SHOPPING STDOUT COPY-FID THROW  \ milk
\ eggs
SHOPPING CLOSE-FILE THROW
```

`S>FILE` turns a string into a file that the file words read, so `EACH-LINE` works through text that's already in memory, such as what `SH-GET` leaves. `$>FILE` turns a variable into a file that adds whatever's written to it to the string in the variable:

```forth
VARIABLE GROCERIES
GROCERIES $>FILE VALUE GROCERY-FILE
S" bread" GROCERY-FILE WRITE-LINE THROW
S" jam" GROCERY-FILE WRITE-LINE THROW
GROCERY-FILE CLOSE-FILE THROW
GROCERIES $@ S>FILE TO SHOPPING
SHOPPING ' ITEM EACH-LINE  \ - bread
\ - jam
SHOPPING CLOSE-FILE THROW
GROCERIES $FREE
```

`FILE-MODIFIED` leaves when a file was last changed, as Unix time that the [date words](Data.md#dates-and-times) read. `FILE-MODE` and `SET-FILE-MODE` read and change who may read, write and run a file, written in octal as `chmod` writes it, so a program can make a script that it writes runnable:

```forth
S\" #!/bin/sh\necho Hi\n" S" hi.sh" SPIT-FILE
8 BASE !  755 S" hi.sh" SET-FILE-MODE THROW  DECIMAL
S" ./hi.sh" 1 RUN  2DUP TYPE  DROP FREE THROW  \ Hi
```

`SPIT-FILE` writes over a file as it goes, so a program stopped partway leaves only part of the new text in it, and another program that reads the file at the wrong moment, such as one reading its settings, finds it half-written. `REPLACE-FILE-EXECUTE` writes a new file beside the old one instead and runs a word with its file id, and when the word returns, it renames the new file over the old one, so whatever reads it finds the old file or the new one, whole. If the word throws, it deletes the new file and leaves the old one as it was:

```forth
: SAVE-UNITS ( fileid -- )  S" units=metric" ROT WRITE-LINE THROW ;
S" settings.txt" W/O ' SAVE-UNITS REPLACE-FILE-EXECUTE
S" settings.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ units=metric
```

The rename is one step on Linux and macOS, while Windows doesn't promise that, and refuses while another program has either file open. A power cut can still lose what the system hasn't written to the disk yet, so `SYNC-FILE` waits until the disk has it, and calling it before the word returns means even a power cut leaves the old file or the new one:

```forth
: SAVE-UNITS-SAFELY ( fileid -- )  DUP SAVE-UNITS  SYNC-FILE THROW ;
S" settings.txt" W/O ' SAVE-UNITS-SAFELY REPLACE-FILE-EXECUTE
```

`REPLACE-FILE` renames one file over another in the same way, where `RENAME-FILE` refuses when there's already a file with the new name.

`TEMP-FILE` makes a new, empty file that only you can read, and leaves its name, for a file that a program only needs for a while. `TEMP-FILE-EXECUTE` makes one, runs a word with its name, and deletes the file when the word ends, even if it throws:

```forth
: DRAFT ( addr u -- )  2DUP S" Halfway there" 2SWAP SPIT-FILE  SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
' DRAFT TEMP-FILE-EXECUTE  \ Halfway there
```

When a file has to last longer than the word that made it, `DELETE-LATER` registers it to be deleted as the scope around it ends, as `FREE-LATER` does for memory, so it can be handed over or given to a task in the same ways, as [Memory and Resources](Memory.md) shows. Nothing can delete a file when a program is killed with SIGKILL, so the names that `TEMP-FILE` and `TEMP-DIR` make start with `ians-forth-`, which makes what's left behind easy to find.

## Making a file id in Forth

Files, pipes, sockets and strings are all file ids because each is a value of four interfaces whose selectors are the standard file words: `READER` has `READ-FILE`, `WRITER` has `WRITE-FILE` and `FLUSH-FILE`, `CLOSER` has `CLOSE-FILE`, and `SEEKER` has `FILE-POSITION`, `REPOSITION-FILE`, `FILE-SIZE` and `RESIZE-FILE`. A program can implement them as it would any [interface](Interfaces.md), and every word that takes a file id then works on its values, from `READ-LINE` and `EACH-LINE` to `OUTFILE-EXECUTE` and `LOG-FID`.

This writer sends what's written to it on to two other files, as `tee` does. Its value is made from the address of the two file ids, and each method leaves a nonzero ior if either file fails:

```forth
BEGIN-IMPLEMENTATION TEE
    WRITER IMPLEMENTATION
    : WRITE-FILE ( addr u pair -- ior )
        >R  2DUP R@ @ WRITE-FILE  -ROT  R> CELL+ @ WRITE-FILE  OR ;
    : FLUSH-FILE ( pair -- ior )  DUP @ FLUSH-FILE  SWAP CELL+ @ FLUSH-FILE  OR ;
END-IMPLEMENTATION
CREATE SCREEN-AND-LOG  STDOUT ,  S" run.log" W/O CREATE-FILE THROW ,
: REPORT ( -- )  ." 3 files copied" CR ;
' REPORT  SCREEN-AND-LOG TEE  OUTFILE-EXECUTE  \ 3 files copied
SCREEN-AND-LOG CELL+ @ CLOSE-FILE THROW
S" run.log" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ 3 files copied
```

Inside a method, the file word's own name still means the built-in word, since a definition can't find itself until it's finished, so `TEE`'s `WRITE-FILE` writes to the files it was given. A definition that comes after it in the implementation finds the method instead.

`TEE` is here to show how a file id is made: Ian's Forth has this writer already, as `OPEN-FANOUT`, which takes any number of file ids, as [Streams](#streams) shows.

A `READ-FILE` method stores up to u1 characters at addr and leaves how many it stored, with 0 for the end of the file. It can store fewer than u1 and more the next time, as text arriving over a network does, and the words that read lines put the pieces back together. This reader gives another file's text four characters at a time, which makes a good test for a word that reads lines, and the iotest package's `OPEN-TRICKLE`, in [Testing](Testing.md#testing-with-streams), gives as few as you ask:

```forth
BEGIN-IMPLEMENTATION TRICKLE
    READER IMPLEMENTATION
    CLOSER IMPLEMENTATION
    : READ-FILE ( addr u1 fileid -- u2 ior )  >R 4 MIN R> READ-FILE ;
    : CLOSE-FILE ( fileid -- ior )  CLOSE-FILE ;
END-IMPLEMENTATION
S\" milk\neggs\nbread\n" S>FILE TRICKLE TO SHOPPING
SHOPPING ' ITEM EACH-LINE  \ - milk
\ - eggs
\ - bread
SHOPPING CLOSE-FILE THROW
```

`CLOSE-FILE` runs the `CLOSE-FILE` method, which closes the string it reads, and then gives back the value, so closing a file id made in Forth takes one step, as it does for any other file id.

A nonzero ior from a method comes out of `READ-FILE`, `READ-LINE` and the other words that leave an ior, and words that don't, such as `EACH-LINE` and `OUTFILE-EXECUTE`, throw it. A word given a value without the interface it needs leaves or throws -269, so `FILE-POSITION` fails on a `TRICKLE` value, which isn't a `SEEKER`. `IMPLEMENTS?` tells which interfaces a file id has, so a word can check first:

```forth
STDIN SEEKER IMPLEMENTS? .  \ 0
S" shopping.txt" R/O OPEN-FILE THROW  DUP SEEKER IMPLEMENTS? .  CLOSE-FILE THROW  \ -1
```

## Paths

`BASENAME` leaves the last part of a path, and `DIRNAME` everything before it, so that the two together are the whole path. `EXTENSION` leaves the end of a name from its last dot, and `PATH-JOIN` puts two paths together with a `/` between them:

```forth
S" notes/2026/first.txt" BASENAME TYPE  \ first.txt
S" notes/2026/first.txt" DIRNAME TYPE  \ notes/2026/
S" notes/2026/first.txt" EXTENSION TYPE  \ .txt
S" notes" S" 2026/first.txt" PATH-JOIN TYPE  \ notes/2026/first.txt
```

They work on the text alone, so the files don't have to exist. A name that starts with a dot, such as `.bashrc`, has no extension, and `PATH-JOIN` leaves the second path as it is if it starts from the root.

`PATH-CLEAN` tidies a path, taking out each `.` and doubled `/`, and each `..` along with the name before it. `RELATIVE-PATH` leaves the way from a folder to a path, such as the link from a page to its style sheet, and `FULL-PATH` makes a path start from the top of the disk, from the current folder:

```forth
S" notes/./2026//../first.txt" PATH-CLEAN TYPE  \ notes/first.txt
S" site/style.css" S" site/posts" RELATIVE-PATH TYPE  \ ../style.css
S" notes" FULL-PATH BASENAME TYPE  \ notes
```

They work on the text alone too, so a `..` after a link can lead somewhere else, as [Folders](#folders) shows.

## Folders

`MAKE-DIR` makes a folder, along with any folders it's in that don't exist yet. `FILE-EXISTS?` and `DIR-EXISTS?` check whether a file or folder is there:

```forth
S" notes/2026" MAKE-DIR THROW
S" Hello" S" notes/2026/first.txt" SPIT-FILE
S" Again" S" notes/2026/second.txt" SPIT-FILE
S" notes/2026/first.txt" FILE-EXISTS? .  \ -1
```

`GLOB` runs a word on every path that matches a pattern, in order. In the pattern, `*` matches any number of characters in a name, `?` matches any one, and `**` matches any number of folders:

```forth
: .NAME ( addr u -- )  TYPE SPACE ;
S" notes/**/*.txt" ' .NAME GLOB  \ notes/2026/first.txt notes/2026/second.txt
```

`EACH-PATH` walks a folder instead, running a word on every file, folder and link inside it, each folder before what's in it. The word gets the path, what kind of path it is, and an ior for anything that went wrong with it, and leaves 0 to go on, so this one prints every path under `notes`:

```forth
: .PATH ( addr u kind ior -- n )  2DROP TYPE SPACE 0 ;
S" notes" ' .PATH EACH-PATH THROW  \ notes/2026 notes/2026/first.txt notes/2026/second.txt
```

Where `GLOB` treats a folder it can't read as empty and says nothing, `EACH-PATH` gives the word that folder with ior -306, and the word decides whether to carry on. It leaves `SKIP-DIR` to skip what's in a folder, such as a `.git` folder, `SKIP-ALL` to stop early, and any other number to stop with that number as `EACH-PATH`'s ior, so the `THROW` above reports the word's own failure as well as one reading `notes` itself.

`EACH-PATH` doesn't follow links, so a link comes to the word as `PATH-LINK`, whether it leads to a file, a folder or nowhere. Links are also where the file words and other programs can disagree about a path. The file words read a path as `PATH-CLEAN` leaves it, from the text alone, while a program that `RUN` starts gets the path as it is, and the system follows a link before the `..` after it. `REAL-PATH` asks the system, so a path that goes both to the file words and to a program names the same place for both once it has been through `REAL-PATH`:

```forth
S" ln" S" -s" S" notes/2026" S" this-year" 4 RUN DROP FREE THROW
S" this-year/.." PATH-CLEAN TYPE  \ .
S" this-year/.." REAL-PATH THROW BASENAME TYPE  \ notes
```

`SET-DIR` changes the current folder, which is where file names that don't start from the root are looked for, and where the programs that the script runs start, and `GET-DIR` leaves it. Like the environment, it's the whole program's, so it changes for every task at once:

```forth
S" notes" SET-DIR THROW
S" 2026/f*" ' .NAME GLOB  \ 2026/first.txt
S" .." SET-DIR THROW
```

If the current folder is deleted, by the program or by anything else, names that don't start from the root lead nowhere until `SET-DIR` is given a full path, so the file words give them the ior they give a missing file. Everything else carries on as before, and an error still shows where it happened.

`OPEN-DIR`, `READ-DIR`, and `CLOSE-DIR` list a folder one name at a time, `DELETE-DIR` deletes an empty folder, and `FILENAME-MATCH?` checks a name against a pattern.

`DELETE-TREE` deletes a folder with everything in it, so use it with care. `TEMP-DIR` makes a new, empty folder that only you can read, which suits files that a program makes while it works and deletes afterwards. Its name is short-lived, as the other names that Ian's Forth reads from outside are, so copy it with `SAVE-MEM` to use it more than once:

```forth
TEMP-DIR SAVE-MEM 2CONSTANT WORKSPACE
S" Working" WORKSPACE S" scratch.txt" PATH-JOIN SPIT-FILE
WORKSPACE DELETE-TREE THROW  WORKSPACE DROP FREE THROW
```

`TEMP-DIR-EXECUTE` makes one for a word, runs the word with its name, and deletes the folder with everything in it when the word ends, even if it throws, so nothing needs copying or deleting by hand:

```forth
: SCRATCH-WORK ( addr u -- )  S" scratch.txt" PATH-JOIN  S" Working" 2SWAP SPIT-FILE ;
' SCRATCH-WORK TEMP-DIR-EXECUTE
```

## File systems

The words that read files by name, from `OPEN-FILE` and `SLURP-FILE` to `GLOB` and `INCLUDED`, read them from the disk. `FILE-SYSTEM-EXECUTE` runs a word with another file system in its place, so the same word reads files in memory, in a zip or tar file, or somewhere a program decides for itself.

`MEMORY-SYSTEM` makes a file system that keeps its files in memory. A test can put in it the files that a word reads, and run the word there, without touching the disk:

```forth
: LIST-SHOPPING ( -- )  S" shopping.txt" R/O OPEN-FILE THROW  DUP ['] ITEM EACH-LINE  CLOSE-FILE THROW ;
MEMORY-SYSTEM VALUE TEST-FILES
: SETUP ( -- )  S\" apples\npears\n" S" shopping.txt" SPIT-FILE ;
TEST-FILES ' SETUP FILE-SYSTEM-EXECUTE
TEST-FILES ' LIST-SHOPPING FILE-SYSTEM-EXECUTE  \ - apples
\ - pears
LIST-SHOPPING  \ - milk
\ - eggs
```

`SPIT-FILE`, `MAKE-DIR`, `DELETE-FILE` and the other words that change files change a memory file system's files as they would the disk's, so the test can look at what the word wrote too. `FILE-MODIFIED` and `FILE-MODE` work on them as well, with times from the clock of the task that wrote each file, so a test under `FAKE-CLOCK-EXECUTE` sees the fake time. Its files last until `FREE` gives it back, and after that the words that would read it throw -269 or give an ior, rather than read files that are gone.

Afterwards, the words go back to the file system they used before, even if the word throws an exception. A task that the word starts uses the same file system, as a task started under `FAKE-CLOCK-EXECUTE` uses the fake clock, so a test can run a server on a memory file system, while tasks that were already running keep theirs. `DISK` leaves the disk, so a word can still reach it with another `FILE-SYSTEM-EXECUTE`. `ZIP-SYSTEM` and `TAR-SYSTEM` read an open zip or tar file as a file system, and `CREATE-ZIP-SYSTEM` and `CREATE-TAR-SYSTEM` write one, as [Compressed files and archives](Data.md#compressed-files-and-archives) shows.

A file system is a value of the [interface](Interfaces.md) `FILE-SYSTEM`, whose selectors are `FS-OPEN`, `FS-DIR` and `FS-STATUS`, so a program can make one of its own. This one shows only the `notes` folder, with paths inside it, by passing each path on to the disk with `notes/` in front of it:

```forth
: IN-NOTES ( addr u -- addr2 u2 )  S" notes/%s" FORMAT ;
BEGIN-IMPLEMENTATION NOTES-ONLY
    FILE-SYSTEM IMPLEMENTATION
    : FS-OPEN ( addr u fam fs -- fileid ior )  DROP >R IN-NOTES R> DISK FS-OPEN ;
    : FS-DIR ( addr u fs xt -- ior )  NIP >R IN-NOTES DISK R> FS-DIR ;
    : FS-STATUS ( addr u fs -- flag ior )  DROP IN-NOTES DISK FS-STATUS ;
END-IMPLEMENTATION
0 NOTES-ONLY VALUE NOTES-VIEW
: .TEXT ( -- )  S" **/*.txt" ['] .NAME GLOB ;
NOTES-VIEW ' .TEXT FILE-SYSTEM-EXECUTE  \ 2026/first.txt 2026/second.txt
```

Each method gets a path with `/` between folders and `.` for the top folder, and never one that starts with `/` or has `..` in it, so a word can't use it to reach a file outside `notes`. A file system made in Forth only reads, so the words that change files leave their ior or throw, and a word given `NOTES-VIEW` can't change the notes either:

```forth
: TIDY ( -- ior )  S" 2026/first.txt" DELETE-FILE ;
NOTES-VIEW ' TIDY FILE-SYSTEM-EXECUTE .  \ -64
```

## Running other commands

`SYSTEM` runs a command as if it was typed into the shell, which is `sh` on Linux and macOS and `cmd` on Windows. What the command prints goes to standard output, and afterwards `$?` leaves its exit status:

```forth
S" echo Hello" SYSTEM  \ Hello
S" exit 3" SYSTEM $? .  \ 3
```

`SH-GET` runs a command and leaves what it printed as a string, in memory reserved by `ALLOCATE`:

```forth
S" echo Hello" SH-GET  2DUP TYPE  DROP FREE THROW  \ Hello
```

The shell reads characters such as `;`, `$` and quotes as part of the command, so text from outside the program, such as a file name someone typed, needs `SH-QUOTE` before `FORMAT` puts it in a command:

```forth
S\" one\ntwo\n" S" Ada's notes.txt" SPIT-FILE
: COUNT-LINES ( addr u -- )  SH-QUOTE S" wc -l < %s" FORMAT SYSTEM ;
S" Ada's notes.txt" COUNT-LINES  \ 2
```

Without it, the shell would take the `'` in the name as the start of a quote.

`RUN` runs a program without a shell, so there's nothing to quote. The program's name and its arguments go on the stack as strings, followed by how many there are, and each argument reaches the program as it is:

```forth
S" ls" S" Ada's notes.txt" 2 RUN  2DUP TYPE  DROP FREE THROW  \ Ada's notes.txt
```

Ian's Forth finds the program in the folders that `PATH` names, as a shell does. If it can't find the program or start it, `RUN` throws exception -291 with the reason, where a shell would set `$?` instead. Afterwards, `$?` leaves the program's exit status, as it does after `SYSTEM`.

`RUN-WITH` hands the program a string as its standard input, so a script can pass text to a tool such as `sort` or `jq` and read the answer:

```forth
S\" pear\napple\n" S" sort" 1 RUN-WITH  2DUP TYPE  DROP FREE THROW  \ apple
\ pear
```

What a program prints to standard error goes to the screen, as it does for the commands that `SYSTEM` runs. `RUN-ERRORS` leaves it as a second string instead, for when the errors are part of the answer, such as a compiler's messages.

`OPEN-PIPE` starts a command and gives you a file to read what it prints, with `R/O`, or to write what it reads, with `W/O`. `CLOSE-PIPE` waits for the command to finish and leaves its exit status:

```forth
S" sort" W/O OPEN-PIPE THROW VALUE SORTER
S" pear" SORTER WRITE-LINE THROW
S" apple" SORTER WRITE-LINE THROW
SORTER CLOSE-PIPE THROW .  \ apple
\ pear
\ 0
```

With `W/O`, what the command prints goes straight to standard output, as it does for `SYSTEM`. When the task's output goes somewhere else, as it does under `>STRING-EXECUTE` or `OUTFILE-EXECUTE`, Ian's Forth catches what the command prints and passes it on there, each time `WRITE-FILE` sends the command something and when `CLOSE-PIPE` closes it.

`OPEN-PROGRAM` starts a program without a shell, and with `R/W` it gives you a file that writes to the program and reads what it prints, both at once. `CLOSE-INPUT` tells the program that its input has ended, which a program such as `tr` or `sort` waits for before it finishes, and leaves an ior as `CLOSE-FILE` does:

```forth
S" tr" S" a-z" S" A-Z" 3 R/W OPEN-PROGRAM THROW VALUE SHOUTER
S" hello" SHOUTER WRITE-LINE THROW
SHOUTER CLOSE-INPUT THROW
SHOUTER SLURP-FID  2DUP TYPE  DROP FREE THROW  \ HELLO
SHOUTER CLOSE-PIPE THROW .  \ 0
```

What the program prints is read as it comes, so a program can write as much as it likes to the file before it reads anything back. Ian's Forth keeps up to about 64 KB of it that hasn't been read, and then the program waits until some is, so a program that prints far more than is read doesn't fill the memory. While a write to the program waits, there's no limit, so writing everything first never gets stuck. A pipe carries bytes rather than text, which makes no difference to ASCII text such as this, and the next section shows how to read and write other text through one.

`PIPE-ERRORS`, after the fam, keeps what a program prints to standard error for `PROGRAM-ERRORS`, which leaves a file id that reads it. A program that prints a lot to both waits once either has 64 KB unread, so a script reads them in two [tasks](Tasks.md), one each:

```forth
VARIABLE PROBLEMS
: KEEP-ERRORS ( fileid -- )  SLURP-FID  2DUP PROBLEMS $!  DROP FREE THROW ;
TASK ERRAND  ERRAND CONSTRUCT
S" sh" S" -c" S" echo Built; echo Warning >&2" 3 R/O PIPE-ERRORS OPEN-PROGRAM THROW VALUE BUILD
BUILD PROGRAM-ERRORS  1 ' KEEP-ERRORS ERRAND START-TASK-WITH
BUILD SLURP-FID  ERRAND JOIN
2DUP TYPE  DROP FREE THROW  \ Built
PROBLEMS $@ TYPE  \ Warning
BUILD CLOSE-PIPE THROW .  \ 0
```

Other tasks take their turns while a command or program runs, and while reading or writing waits for one, so several tasks can run commands at once. Each task has its own `$?`.

The current folder and the environment belong to the whole program, so `SET-DIR` and `SETENV` change them for every task. `PROGRAM-DIR-EXECUTE` runs a word with the programs that it starts starting in another folder, and `PROGRAM-ENV-EXECUTE` runs one with a variable set for them, taking the value and then the name as `SETENV` does. Neither changes anything for the rest of the program, so tasks that run programs at the same time can each give theirs a folder and variables of their own:

```forth
S" reports" MAKE-DIR THROW  S" Done" S" reports/june.txt" SPIT-FILE
: LIST-REPORTS ( -- )  S" ls" 1 RUN  2DUP TYPE  DROP FREE THROW ;
S" reports" ' LIST-REPORTS PROGRAM-DIR-EXECUTE  \ june.txt
: SHOW-NAME ( -- )  S" printenv" S" GREETING_NAME" 2 RUN  2DUP TYPE  DROP FREE THROW ;
S" Grace" S" GREETING_NAME" ' SHOW-NAME PROGRAM-ENV-EXECUTE  \ Grace
```

Inside another, they add to what the outer one gave: a folder that doesn't start from the root is inside the outer one's, and the inner value of a variable wins. An empty value removes a variable. They last until the word ends, even if it throws an exception, and a task that the word starts doesn't get them. The folder isn't checked until a program starts, and then `RUN` throws exception -291 if it isn't there. The system reads its name as it is, as it reads a program's arguments, so a `..` after a link leads where `REAL-PATH` says, as [Folders](#folders) shows.

`TIMEOUT-EXECUTE` gives a word a time limit, in milliseconds. If the word is still running when the time is up, it throws exception -292 and stops the program that the word was waiting for, so a script doesn't hang on a command that never finishes:

```forth
: SLOW ( -- )  S" sleep" S" 10" 2 RUN  DROP FREE THROW ;
: TRY-SLOW ( -- )  200 ['] SLOW TIMEOUT-EXECUTE ;
' TRY-SLOW CATCH .  $? .  \ -292 137
```

The limit stops loops, `MS`, sockets, HTTP requests and the regex words too. Ctrl+C throws -28 instead, so `CATCH` can tell the two apart.

It stops the program as SIGKILL does, with every program that it started, such as the commands that a shell runs, and after `RUN` or `SYSTEM`, `$?` leaves 137. That's 128 plus SIGKILL's number, as a shell gives it for a program that a signal ended: 143 is SIGTERM, and 141 is SIGPIPE, which can end a program that writes to a pipe that's been closed, as when `CLOSE-PIPE` closes a program before it has printed everything. Programs start with SIGPIPE ignored, though, so many print an error message and leave a status of their own instead, often 1. Ctrl+C and `KILL` stop a program that a word waits for the same way, and `RUN` stops one that prints more than a string can hold, throwing exception -59.

`STOP-PROGRAM` asks a program from `OPEN-PROGRAM` or `OPEN-PIPE` to stop, by sending it SIGTERM, so it can tidy up first, and doesn't wait. `CLOSE-PIPE` waits for it afterwards:

```forth
S" sleep" S" 60" 2 R/O OPEN-PROGRAM THROW VALUE NAPPING
NAPPING STOP-PROGRAM THROW
NAPPING CLOSE-PIPE THROW .  \ 143
```

`OPEN-PROGRAM-EXECUTE` and `OPEN-PIPE-EXECUTE` close the program when their word ends, and so does a scope that it was registered in with `CLOSE-LATER`. When the word ends with an exception, they stop the program as SIGKILL does, rather than waiting for it, and `$?` leaves 137. A program that's still open when Ian's Forth ends keeps running on its own, so a script closes the programs that it needs to finish.

## Streams

Files, sockets, serial ports and programs all carry bytes, and a program says when they're text. A file opened without `BIN` is text already, as [Files](#files) shows, but a socket, a serial port and a program's pipe give each byte as a character from 0 to 255, and take one byte for each character, so a binary protocol or a compressed download reads exactly what was sent. Text that only has ASCII characters is the same as its bytes, so a program that sends and reads ASCII lines, as most devices and many protocols do, reads them as lines either way:

```forth
S" printf" S" humidity 52\n" 2 R/O OPEN-PROGRAM THROW VALUE READING
PAD 80 READING READ-LINE THROW DROP  PAD SWAP TYPE  \ humidity 52
READING CLOSE-PIPE THROW DROP
```

`OPEN-TEXT` puts a layer of text over any file id. It decodes UTF-8 as it reads and encodes it as it writes, so é is two bytes in the stream and one character to the program. `UTF8` puts U+FFFD in place of bytes that aren't UTF-8, as a file opened without `BIN` does, and `OPEN-TEXT-EXECUTE` closes the layer when its word ends:

```forth
: FIRST-LINE ( fileid -- )  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
: AS-TEXT ( fileid -- )  UTF8 ['] FIRST-LINE OPEN-TEXT-EXECUTE ;
S" printf" S" caf\303\251\n" 2 R/O ' AS-TEXT OPEN-PROGRAM-EXECUTE  \ café
```

Without the layer, `FIRST-LINE` would leave the five bytes of café, and `TYPE` would show the last two as Ã©. Writing without one sends each character as a byte, so é goes as the single byte 233, which isn't UTF-8, and ☕, which is above 255, throws exception -12 before anything is written. `UTF8 STRICT` checks the text instead of replacing it: `READ-FILE` leaves the text before the first bad byte, and the next read leaves 0 and -273, with the bad bytes still in the stream.

The layer reads from the stream's own buffer and never ahead of what it gives, so a program can read a header as text and the rest from the stream itself as bytes, as an HTTP response or a file format with a text header needs. Closing the layer closes only the layer, so close the stream afterwards, or open both with `-EXECUTE` words, as above, or register both with `CLOSE-LATER` in a scope, which closes the newest first. `OPEN-GUNZIP` works the same way, and always gives bytes, so a compressed text file needs `OPEN-TEXT` over it too.

Standard input, output and error stay text, since that's what a pipeline passes along, and `>BYTES` leaves the bytes beneath them, or beneath any text file id, so a script can hash or unpack what's piped into it. Save this as `hash.fth`:

```forth hash.fth
STDIN >BYTES SLURP-FID  2DUP SHA256 >HEX TYPE CR  DROP FREE THROW
```

```console
$ printf 'hello' | ians-forth hash.fth
2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824
```

The file id that `>BYTES` leaves belongs to the one it was given, so close only that one, when you've finished with both.

`EACH-TAR-ENTRY` reads a tar file, compressed with gzip or not, from start to end in one pass, so it reads one that's piped in, where `TAR-SYSTEM` needs a file it can seek in. It runs a word on each file in the tar file, with the file's name and a file id that reads what's in it. It takes `STDIN >BYTES` rather than `STDIN`, so it reads the bytes that are piped in, though `OPEN-GUNZIP` takes either. Save this as `sizes.fth`:

```forth sizes.fth
: .SIZE ( addr u fileid -- )  SLURP-FID  DUP 6 .R SPACE  DROP FREE THROW  TYPE CR ;
STDIN >BYTES ' .SIZE EACH-TAR-ENTRY
```

```console
$ mkdir -p readings && printf 'temp,12\n' > readings/monday.csv && printf 'temp,14\ntemp,9\n' > readings/tuesday.csv
$ tar czf - readings/monday.csv readings/tuesday.csv | ians-forth sizes.fth
     8 readings/monday.csv
    15 readings/tuesday.csv
```

A read from a socket, a pipe or a serial port leaves what has arrived, which can be less than was asked for, and the next read leaves more. `READ-LINE`, `EACH-LINE` and `SLURP-FID` put the pieces together, and `READ-LINE` ends a line at a carriage return without waiting to see whether a line feed follows, so a device that ends its lines with a carriage return is answered at once. `READ-EXACTLY` waits for as many characters as it's asked for, which a protocol with a length in front of each message needs, and leaves -39 if the stream ends first. A `TRICKLE` value, from [Making a file id in Forth](#making-a-file-id-in-forth), shows both:

```forth
S" abcdef" S>FILE TRICKLE TO SHOPPING
PAD 6 SHOPPING READ-FILE THROW .  \ 4
PAD 2 SHOPPING READ-EXACTLY THROW .  \ 2
SHOPPING CLOSE-FILE THROW
```

A file, a string or a file in a file system has the rest of its data already, so `READ-FILE` on one leaves as much as it's asked for until the end, as the standard says.

A stream can pass through other file ids on its way, each a layer over the one beneath it, as `OPEN-TEXT` is. `OPEN-CONCAT` reads several streams one after another, `OPEN-LIMIT` ends after so many characters, `OPEN-COUNTING` adds what passes through to a cell, and `OPEN-TEE` writes what it reads into another file id as well, as Go's `io.TeeReader` does. `OPEN-HASH` makes a file id that hashes what's written to it, and `DIGEST` leaves the hash so far, so a tee into one hashes a stream while the program reads it, rather than reading it twice:

```forth
: LATER ( fileid -- fileid )  DUP CLOSE-LATER DROP ;
VARIABLE PASSED
' SHA256 OPEN-HASH VALUE HASHED
: .WORD ( addr u -- )  TYPE SPACE ;
: READ-BOTH ( -- )
    S\" north 12\n" S>FILE LATER  S\" south 9\n" S>FILE LATER  2 OPEN-CONCAT THROW LATER
    PASSED OPEN-COUNTING THROW LATER  HASHED OPEN-TEE THROW LATER
    ['] .WORD EACH-LINE ;
' READ-BOTH SCOPE-EXECUTE  \ north 12 south 9
PASSED ?  \ 17
HASHED DIGEST >HEX TYPE  \ 1a0b7de547064d70de13e4f884a1856e07079ff3b71003783a23b860f385871e
HASHED CLOSE-FILE THROW
```

Each layer leaves the file id beneath it open, and yours, as `OPEN-TEXT` does, so `CLOSE-LATER` in a scope suits them: it closes the newest first, each layer before what it reads, even when reading fails partway. The files that a program leaves open are closed newest first when it ends, too, so a layer that writes, such as `OPEN-GZIP`, finishes before the file under it. Each has an `-EXECUTE` form too, such as `OPEN-LIMIT-EXECUTE`, which closes the layer when its word ends. `OPEN-SLICE` reads part of a file that seeks, so many characters from a position, and seeks within that part, so a word that reads a whole file reads one record of a bigger one. The [access logs example](https://github.com/IanWold/Forth/tree/main/Examples/logs) reads a set of rotated logs, some of them gzipped, as one stream this way, with a limit, a count and a hash.

The layers read what they're asked for and no more, so a tee or a count holds what the program has read. A word that reads lines reads a block ahead to find where each line ends, so beneath `READ-LINE` and `EACH-LINE` they run ahead by up to a block, as they would under any reader.

`OPEN-FANOUT` is the writer's side of `OPEN-TEE`: what's written to it goes to each file id it was given, as `TEE` in [Making a file id in Forth](#making-a-file-id-in-forth) does for two. A write stops at the first file id that fails and leaves its ior, and `FLUSH-FILE` flushes every one and leaves the first ior that isn't 0:

```forth
S" copy.txt" W/O CREATE-FILE THROW VALUE KEPT-COPY
STDOUT KEPT-COPY 2 OPEN-FANOUT THROW VALUE BOTH-WAYS
: ANNOUNCE ( -- )  ." 3 files copied" ;
' ANNOUNCE BOTH-WAYS OUTFILE-EXECUTE  \ 3 files copied
BOTH-WAYS CLOSE-FILE THROW  KEPT-COPY CLOSE-FILE THROW
S" copy.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ 3 files copied
```

A write to a socket or a program's pipe goes out as it's made, one call to the system each, so a program that prints into one a number or a character at a time spends most of its time making calls. `OPEN-BUFFERED` keeps up to 4,096 characters and writes them together, when it's full, at `FLUSH-FILE` and when it's closed, which made a million short writes to a socket more than twice as fast. A file has a buffer of its own already, and a second one only slows it down, so `OPEN-BUFFERED` refuses a file id that seeks with -21:

```forth
VARIABLE NUMBERS
NUMBERS $>FILE VALUE INTO-NUMBERS
INTO-NUMBERS OPEN-BUFFERED THROW VALUE GATHERED
: COUNT-TO ( n -- )  1+ 1 DO  I .  LOOP ;
5 ' COUNT-TO GATHERED OUTFILE-EXECUTE
NUMBERS $@ NIP .  \ 0
GATHERED CLOSE-FILE THROW  NUMBERS $@ TYPE  \ 1 2 3 4 5
INTO-NUMBERS CLOSE-FILE THROW  NUMBERS $FREE
```

`MEMORY-PIPE` joins two tasks as a pipe joins two programs. It leaves two file ids, the end to read and the end to write, with room for so many characters between them, so a writer waits while it's full and a reader waits while it's empty, and neither task gets far ahead of the other. Closing the writing end lets the reader read what's left and then the end, and closing the reading end makes the next write leave -76, as a socket whose other end has closed does. The two ends usually belong to two tasks, so each closes its own:

```forth
TASK PRODUCER  PRODUCER CONSTRUCT
: PRODUCE ( fileid -- )  DUP CLOSE-LATER DROP  4 1 DO  I N>S 2 PICK WRITE-LINE THROW  LOOP  DROP ;
64 MEMORY-PIPE  1 ' PRODUCE PRODUCER START-TASK-WITH  VALUE FROM-PRODUCER
FROM-PRODUCER ' .WORD EACH-LINE  \ 1 2 3
FROM-PRODUCER CLOSE-FILE THROW  PRODUCER JOIN
```

The waits are those of channels, so `TIMEOUT-EXECUTE`, `KILL` and the fake clock work on them, and a task that fills a pipe that no other task reads throws -261 rather than waiting forever.

`COPY-FID` copies to the end, and `COPY-EXACTLY` copies so many characters and leaves -39 if the stream ends first, as `READ-EXACTLY` does, so a protocol that sends a length and then that many bytes can pass them on. `OPEN-LIMIT` and then `COPY-FID` copies at most so many instead:

```forth
S" abcdefgh" S>FILE VALUE LETTERS
VARIABLE FIRST-FIVE
FIRST-FIVE $>FILE VALUE INTO-FIVE
LETTERS INTO-FIVE 5 COPY-EXACTLY . .  \ 0 5
FIRST-FIVE $@ TYPE  \ abcde
LETTERS INTO-FIVE 5 COPY-EXACTLY . .  \ -39 3
INTO-FIVE CLOSE-FILE THROW  LETTERS CLOSE-FILE THROW  FIRST-FIVE $FREE
```

## Watching a program as you write it

`--watch` runs a program, and then runs it again each time you save it:

```sh
ians-forth --watch game.fth
```

Each run starts afresh, in a new Ian's Forth, and the screen is cleared before it. Changes to the files that the program includes count too, and anything after the file is passed to the program as usual.

If a file changes while the program is still running, Ian's Forth stops it and starts again. An error is printed as usual, and Ian's Forth carries on watching, so you can fix the mistake and save again. Press Ctrl+C to stop watching, which stops a run that's still going in order first, as it would stop the program on its own.

## Checking a program without running it

`--check` reads a program and reports what's wrong with it, without running any of it:

```forth rainfall.fth
: INCHES ( mm -- in )  10 * 254 / ;
: TOTAL ( mm1 mm2 -- in )  + INCHS ;
: AVERAGE ( mm1 mm2 -- mm )  + 2 ;
```

```console
$ ians-forth --check rainfall.fth; echo "Exit status $?"
rainfall.fth:2:30: error: INCHS: Unable to recognize word. [-13]
rainfall.fth:3:1: warning: AVERAGE says ( mm1 mm2 -- mm ) but leaves 2 items. [stack-comment]
Exit status 1
```

Running the file would stop at the first error, but `--check` carries on and reports every unknown word, every control structure or comment that isn't closed, and the warnings that running would give, such as a stack comment that doesn't match its code. It follows `INCLUDE`, `REQUIRE` and the project's packages by reading them too, as long as they're in the project's folder, or in the script's own folder and your own packages folder when there's no project, and checks each file named after it. It exits with status 1 if it found an error, so it can stop a CI job.

It finds definitions by reading for the defining words it knows, such as `:`, `VARIABLE`, `CREATE` and `VALUE`. A word made by a defining word of the program's own, or by `EVALUATE`, is unknown to it, since that would mean running the program. In a program that has such words, an unknown word is a note rather than an error.

Editors get the same from `ians-forth --lsp`, a language server that talks to an editor over standard input and output. As you type, it gives the same errors and warnings, colors words as the prompt does, shows a word's help or stack comment when you hover over it, completes the words in scope, and goes to a definition or finds every use of a word. [Editing Ian's Forth](Editing.md) sets it up in VS Code, Neovim and Helix.

## Finding a word

`ians-forth --help` with a word's name explains the word, as `HELP` does at the prompt. When the name isn't a word, it suggests the names that are spelled most like it, as the prompt does, and leaves with exit status 1:

```console
$ ians-forth --help dupp; echo "Exit status $?"
Unable to recognize dupp.
Did you mean dump or dup?
Exit status 1
```

When no name is that close, it suggests `--search` instead, which finds words by what they do, for when you know what you want but not what it's called. It lists the words whose names have the text in them first, then the words whose help has its words, with the ones that have more of them, or have them in their name or their help's first sentence, ahead of the rest. Each line is a word's stack effect and the first sentence of its help:

```console
$ ians-forth --search square root | head -3
SQRT ( F: r1 -- r2 )  Leaves the square root of a floating-point number.
BSQRT ( B: b1 -- b2 )  Leaves the square root of a big integer, rounded down to a whole number.
FSQRT ( F: r1 -- r2 )  Leaves the square root of a floating-point number.
```

It prints the first 20 and says how many more there are, and when nothing matches, it says so and leaves with exit status 1. Some words' help says what other Forths call them, so searching for another Forth's name often finds the word to use here, as `ians-forth --search STR=` finds `COMPARE`.

`--words` lists the word sets, under the [layer](Design.md#layers) that each belongs to, with how many words each one has. Given a set's name, in any case, or a package's name, it lists the set's words with their stack effects:

```console
$ ians-forth --words 'random numbers'
RANDOM ( -- u )
CHOOSE ( u1 -- u2 )
FRANDOM ( F: -- r )
FNORMAL ( F: -- r )
SHUFFLE ( addr u -- )
SEED ( -- x )
RANDOM-BYTES ( u -- addr u )
UUID ( -- addr u )
UUID7 ( -- addr u )
S>UUID? ( addr1 u1 -- addr2 u2 flag )
```

In a project, all three know the words of the packages that `project.fth` names too, once `ians-forth --get` has fetched them. They read the packages as `--check` does, without running them, and say which packages they couldn't read and why. In a package's own folder, `--words` also takes the package's name, which is the name of the file that `MAIN` names without its `.fth`, and lists the package's public words.

## Output for other programs

With `--json`, `--version`, `--help`, `--search`, `--words`, `--portability`, `--check` and `--test` print one JSON document on one line in place of their text, for a script or a coding agent to read, and so does a program run from a file or with `-e` or `-n`. `--json` can go before or after the rest, as in `ians-forth --help DUP --json`, but a program's own arguments come after its file, so for a program it goes before the file, as in `ians-forth --json report.fth`. Standard output has nothing else on it, with no colors or prompts, even when the command line is wrong, and the exit status is the one the command leaves without `--json`, from the table in [Running a program](#running-a-program). The other commands, such as `--build` and `--debug`, aren't made for other programs to read, so `--json` with one of them is a mistake in the command line, and the document says so. A coding agent can have the same documents from `ians-forth --mcp`, as the results of tools, which [The commands as MCP tools](CodingAgents.md#the-commands-as-mcp-tools) sets up.

Every document starts with `format` and `release`, and ends with `diagnostics`. `format` is 1, and changes only when a document changes in a way that could break a program that reads it. `release` is the release of Ian's Forth that printed the document, such as `"0.11.0"`, or null for a build without a version. A fact that Ian's Forth doesn't know, such as the file of an error in code from `-e`, is null rather than a guess.

`diagnostics` lists the errors and warnings, each with the same seven members, which are the parts of what the text form prints:

| Member | What it says |
|---|---|
| `code` | The error's exception number, such as `-13`, or the warning's name, such as `"stack-comment"`, which is what the text form shows in brackets, or null when it has neither, as for a mistake in the command line |
| `severity` | `error`, `warning`, or `note` for an unknown word that `--check` can't be sure of, as [Checking a program without running it](#checking-a-program-without-running-it) explains |
| `file`, `line` and `column` | Where it happened, counting from 1, or null when that's not in a file |
| `message` | What went wrong, without the place |
| `trace` | What the text form prints under the error, as records, innermost first |

Each of the trace's records has a `kind`, a `name`, a `file`, `line` and `column`, and `times`. A `word` is a word defined in a file that the error passed through, with the place in its definition, and `times` says how many times in a row it was there, for a word that calls itself. A `built-in` is a built-in word that ran the code, such as `EVALUATE`. An `include` is a file that loaded the one the error happened in, at the line that loaded it, a `task` is the task that the error happened in, named in `name`, and `more` stands for the outer records that a long trace leaves out. A member that doesn't apply to a record's kind is null.

Between them, each command gives its own members:

| Command | Members |
|---|---|
| `--help WORD` | `words`, with the word's record, or with nothing when it isn't a word, and then `suggestions`, with the records of up to three names spelled like it |
| `--search TEXT` | `query`, `total`, which counts every match, and `words`, with the records of the first 20 |
| `--words` | `sets` |
| `--words SET` | `set`, and the records of its words in `words` |
| `--help` | `options`, with the `usage` and what it `does` for each line that `ians-forth --help` prints |
| `--version` | `sets` and `options` |
| `--portability FILE...` | `files`, with the files it read, `words`, with a record for each use of a word from outside the standard, in the order that the text lists them, and `complete`, which is false when some of the program can't be followed without running it, so there may be more |
| `--check FILE...` | Nothing more, since what it finds is the `diagnostics` |
| `FILE`, `-e CODE` or `-n CODE` | `output`, with what the program printed |
| `--test FILE...` | `tests`, `totals`, `leaks`, `coverage` and `output` |

A word's record is what its help says, in parts:

| Member | What it says |
|---|---|
| `name` | The word's name |
| `wordList` | The word list that has it, such as `FORTH`, `JSON`, or a package's name |
| `set` | Its word set, or the name of a package of the project's |
| `layer` | `core-language`, `standard-library`, `official-package`, or `package` for a package of the project's |
| `origin` | `standard` for a word of the Forth 2012 standard, `ians-forth` for one of Ian's Forth's own, and `package` for one of a package of the project's |
| `package` | The package that `REQUIRE` loads to define it, or null for a built-in word |
| `effect` | Its stack effect, or null when it has no stack comment |
| `checked` | What the stack-effect checker found: `agreed`, `disagreed`, `unchecked` when it couldn't count the items, or `uncommented`. It's `contract` for a built-in word, whose stack effect is part of what it is rather than a comment to compare with code, `skipped` for a word that isn't a colon definition, such as a variable, and null when its package couldn't be read |
| `help` | Its help, as `--help` prints it |
| `examples` | The examples in its help |
| `seeAlso` | The names after "See also:" |
| `reference` | Its address in the [reference](https://ian.wold.guru/Forth/reference.html), or null for a package of the project's |
| `file` and `line` | Where its package defines it, or null for a built-in word |

A set has its `name`, `layer`, `wordList` and `package`, and a `count` of its words. When a package of the project's can't be read, its `count` is null, and `problem` says why.

A record of `--portability`'s has the word's `name`, its `group`, which is `ians-forth`, `package`, `platform`, `tested` or `unknown`, for the headings of the text, the `package` and the `platform` it comes from, or null, the `file`, `line` and `column` where it's used, and the `message` that the language server shows for it.

A program that runs with `--json` prints into `output` rather than onto standard output, so what it prints can't spoil the document, even when it looks like JSON or has control characters in it. An error that nothing catches, a task that fails, and every warning go in `diagnostics` rather than on standard error, but what the program writes to standard error itself is left there, as it's written. `output` is text, so bytes that aren't UTF-8 become U+FFFD, the replacement character. It has what the commands that `SYSTEM` and `RUN` start print too, but not what a C library that the program calls prints for itself, as `printf` does, since that goes straight to standard output, ahead of the document.

`--test` lists every test that ran in `tests`, in the order they ran, each as a record:

| Member | What it says |
|---|---|
| `file`, `line` and `column` | Where the test's `T{` or `FOR-ALL` is |
| `label` | What the last `TESTING` before it said, or null |
| `kind` | `T{` or `FOR-ALL` |
| `result` | `passed`, `failed`, or `threw` when its code threw an exception. A `T{` that threw ends its file, as an error that nothing catches does, and the error is in `diagnostics` too |
| `problem` | What was wrong, or null for a test that passed. That's `INCORRECT RESULT`, `WRONG NUMBER OF RESULTS`, `INCORRECT FP RESULT` or `WRONG NUMBER OF FP RESULTS`, the message of the error that a test threw, or for a `FOR-ALL`, the run that failed and how |
| `expected` and `actual` | What the test expected and what its code left, as text, in decimal, with the floating-point numbers after `F:`, or null when it threw. For a `FOR-ALL`, `expected` is null, and `actual` is the input that failed, or null when none did |
| `seed` | For a `FOR-ALL` that failed, what to set `SEED` to for the input that failed to come first, and for one that passed, the seed it started with, as text, since it can be larger than some JSON readers allow for a number |

`totals` has the counts of tests `passed` and `failed`, as the text form's last line does. `leaks` has a record for each file of tests that left memory allocated or files open, with its `file`, the `memory` and `files` it left, and the `places` that made them, each with a `file`, `line`, `word` and `task`. `coverage` is null without `--cover`, and with it has how many `definitions` there were, how many `ran`, and the ones that were `missed`, each with its `file`, `line` and `name`. `output` is what the files of tests printed, as it is for a program.

With `--markdown`, `--help WORD` and `--words SET` print Markdown instead, laid out as the [reference](https://ian.wold.guru/Forth/reference.html)'s pages are, with a heading for each word and its stack effect, and its examples as Forth code:

```console
$ ians-forth --help ABS --markdown | head -n 3
## `ABS ( n -- u )`

Leaves the absolute value of a number, which is the number without its sign.
```

A word named in See also links to its place in the reference, or is left as code when it belongs to a package that the reference doesn't have. Standard output has only the Markdown on it, and with any other command, `--markdown` says what it works with and leaves with exit status 2. It can't be used with `--json`. It's how a package gets a reference of its own: in the package's folder, `ians-forth --words NAME --markdown > REFERENCE.md` writes a page of its public words and their help, as the [package tutorial](WritePackage.md#the-rest-of-the-template) does.

## Building a program to share

`--build` makes a program into a command of its own, which runs without Ian's Forth installed:

```console
$ ians-forth --build greet.fth -o greet
$ ./greet Ada
Hello, Ada!
```

The new file is a copy of `ians-forth` with the program attached to the end, so it's about the same size, and it runs anywhere that `ians-forth` itself would.

Every `.fth` file in the program's folder, and in the folders inside it, is attached as well, apart from folders whose names start with a dot. `INCLUDE` and `REQUIRE` look for files among the attached ones before they look on the disk, so a program that's split across several files still works.

Other files, such as templates, web pages and data that the program reads, are attached only when `--embed` names them. The program then finds them with `PROGRAM-PATH`, which turns a path relative to the program's main file into a full one. Save a banner beside a program that prints it:

```text banner.txt
Welcome aboard!
```

```forth welcome.fth
S" banner.txt" PROGRAM-PATH SLURP-FILE  2DUP TYPE  DROP FREE THROW
```

```console
$ ians-forth welcome.fth
Welcome aboard!
$ ians-forth --build welcome.fth -o welcome --embed banner.txt
$ rm banner.txt
$ ./welcome
Welcome aboard!
```

Before the program is built, `PROGRAM-PATH` leads to the file beside `welcome.fth`, so the program works from any folder. Once it's built, the path leads inside the program, as if the program were a folder that held its files, and `SLURP-FILE`, `OPEN-FILE`, `TEMPLATE-FILE`, `INCLUDED`, `GLOB` and the other file words read them from there. They can't be changed, so opening one for writing leaves an ior. A path without `PROGRAM-PATH` still leads to a file on the disk, relative to the current folder, so a built program can read the user's own files even when they have the same names as the ones inside it.

`--embed` takes a pattern like the ones `GLOB` takes, relative to the main file's folder, and can be given as many times as you need, as in `--embed 'templates/*.html' --embed static`. A pattern that matches a folder takes everything in it, apart from names that start with a dot. Put quotes around a pattern with `*` in it, so the shell leaves it for `--build`. If a pattern doesn't match anything, the build stops and says so. The files are attached as they are, so the program's size grows by theirs, and it reads each one only when the program opens it.

All the arguments go to the program, even ones like `--help`, so a built program answers `--help` only when it declares its options and reads them with `PARSE-OPTIONS`, as [Options and settings](#options-and-settings) shows. `0 ARG` is the new command's own name. Otherwise it runs as `ians-forth` runs its file, with the same standard input and output, exit statuses and signals. On Windows, give it a name that ends in `.exe`. On macOS, `--build` signs it with `codesign`, which macOS requires before it will run it.

## Options and settings

A command that other people use usually takes options as well as arguments, such as `-v` for more detail or `--port 9000`. `SWITCH`, `NUMBER-OPTION`, `DURATION-OPTION` and `TEXT-OPTION` declare them, each with what it's for, its default unless it's a switch, and its forms, and make a word that leaves the option's value. `PARSE-OPTIONS` then reads them from the arguments, and leaves the others for `NEXT-ARG`. Save this as `greeter.fth`:

```forth greeter.fth
S" Say it loudly" S" -l --loud" SWITCH LOUD
S" How many times to say it" 1 S" -t --times" NUMBER-OPTION TIMES
S" The greeting to use" S" Hello" S" -g --greeting" TEXT-OPTION GREETING
PARSE-OPTIONS
: GREET ( addr u -- )
    TIMES 0 ?DO  GREETING TYPE ." , " 2DUP TYPE  LOUD IF ." !" ELSE ." ." THEN CR  LOOP 2DROP ;
: GREET-ALL ( -- )  BEGIN NEXT-ARG DUP WHILE GREET REPEAT 2DROP ;
GREET-ALL
```

```console
$ ians-forth greeter.fth Ada --greeting=Hi --loud
Hi, Ada!
$ ians-forth greeter.fth -t 2 Grace
Hello, Grace.
Hello, Grace.
```

Options can come before, between or after the other arguments, and a value follows its option after a space or an `=`. Everything after `--` is left for `NEXT-ARG`, even if it starts with `-`. `DURATION-OPTION` reads a duration such as `30s` or `1h30m`, as `S>DURATION?` does, and leaves it in milliseconds, ready for `MS`.

`--help` prints what the options are for, and leaves with exit status 0:

```console
$ ians-forth greeter.fth --help
Options:
  -l, --loud           Say it loudly
  -t, --times=N        How many times to say it (default 1)
  -g, --greeting=TEXT  The greeting to use (default Hello)
  -h, --help           Print this help
```

An option that wasn't declared, or a value that's wrong, such as `--times many`, prints what's wrong and the same list on standard error, and leaves with exit status 2, as other commands do. When there's more than one problem, it prints each of them before the list. `.USAGE` prints the list too, so a program that declares `-h` and `--help` itself can print a line about its other arguments first.

Once `PARSE-OPTIONS` has run, the arguments that are left are the program's own, for `NEXT-ARG`, so Ian's Forth doesn't run them as programs when the program ends.

Built with `--build`, the program is a command like any other, and its options work the same way:

```console
$ ians-forth --build greeter.fth -o greeter
$ ./greeter --loud Ada
Hello, Ada!
```

A program that runs on its own, such as one that cron starts every morning, usually takes its settings from a file or the environment as well as from options. `PARSE-SETTINGS` reads the same options from a JSON file, then from environment variables, then from the command line, each overriding the one before. `MANDATORY` marks the option declared just before it as one that has to come from one of them. Save this as `tides.fth`:

```forth tides.fth
S" The tide station's id, such as 9414290" S" " S" -s --station" TEXT-OPTION STATION  MANDATORY
S" How many days to show, from 1 to 14" 3 S" -d --days" NUMBER-OPTION DAYS
S" tides.json" S" TIDES" PARSE-SETTINGS
DAYS 1 15 WITHIN 0= [IF] DAYS S" --days needs a number from 1 to 14, not %d." FORMAT USAGE-ERROR [THEN]
STATION DAYS S" Station %s, %d days" FORMAT TYPE CR
```

Without a station, it says where one could come from:

```console
$ ians-forth tides.fth
Requires --station, TIDES_STATION, or "station" in tides.json.

Options:
  -s, --station=TEXT  The tide station's id, such as 9414290 (required)
  -d, --days=N        How many days to show, from 1 to 14 (default 3)
  --config=FILE       Where to read settings from (default tides.json)
  -h, --help          Print this help

Settings come from tides.json, then environment variables such as TIDES_STATION, then these options, each overriding the one before.
```

A setting's name comes from its long option, so `--days` is `"days"` in the file and `TIDES_DAYS` in the environment. Save this as `tides.json`:

```json tides.json
{
  "station": "9414290",
  "days": 7
}
```

```console
$ ians-forth tides.fth
Station 9414290, 7 days
$ TIDES_DAYS=2 ians-forth tides.fth
Station 9414290, 2 days
$ TIDES_DAYS=2 ians-forth tides.fth --days 5
Station 9414290, 5 days
```

In the file, a number is a JSON number, a switch is `true` or `false`, and a duration or text is a string, such as `"30m"`. Keys that aren't settings are left alone, so a newer file still works with an older program. In the environment, a switch is `1`, `0`, `true` or `false`, and a variable that's empty counts as not set.

`PARSE-SETTINGS` adds a `--config` option, as it adds `--help`, that names another file to read instead, as `TIDES_CONFIG` does too. It's fine for `tides.json` not to be there, but a file that `--config` names has to be. To keep the file in the folder where the user's settings go, name it with `CONFIG-DIR`, as in `CONFIG-DIR S" tides/settings.json" PATH-JOIN S" TIDES" PARSE-SETTINGS`.

Every problem, in the file, the environment or the options, is printed before the list, and the program leaves with exit status 2. `USAGE-ERROR` does the same for what the program checks itself, such as a number that's out of range:

```console
$ ians-forth tides.fth --days 30
--days needs a number from 1 to 14, not 30.

Options:
  -s, --station=TEXT  The tide station's id, such as 9414290 (required)
  -d, --days=N        How many days to show, from 1 to 14 (default 3)
  --config=FILE       Where to read settings from (default tides.json)
  -h, --help          Print this help

Settings come from tides.json, then environment variables such as TIDES_STATION, then these options, each overriding the one before.
```

A program's tests can run it with arguments, as its users do, since `EXECUTABLE-PATH` leaves the path of the `ians-forth` that's running them. Save this as `tides-test.fth`:

```forth tides-test.fth
: TIDES ( addr u -- )  2>R EXECUTABLE-PATH S" tides.fth" PROGRAM-PATH 2R> 3 RUN  2DUP TYPE  DROP FREE THROW ;
T{ S" --station=8518750" S\" Station 8518750, 7 days\n" ' TIDES PRINTS? -> TRUE }T
```

```console
$ ians-forth --test tides-test.fth
1 test passed.
```

## Logging

A program that runs for a while, such as a server or a nightly job, can keep a log of what it does. `LOG-INFO` writes a line on standard error with the time in UTC, the level and a message, and `LOG-DEBUG`, `LOG-WARN` and `LOG-ERROR` write lines at the other levels:

```forth
S" Backup started" LOG-INFO  \ 2026-12-14T09:30:00Z INFO Backup started
S" Disk almost full" LOG-WARN  \ 2026-12-14T09:30:00Z WARN Disk almost full
```

`LOG-FIELD` and `LOG-FIELD#` add a value with a key to the next line, so the lines can be searched and counted later. Each takes the value first, as `!` does, and a value with spaces in it goes in quotes:

```forth
: COPIED ( addr u n -- )  S" bytes" LOG-FIELD#  S" file" LOG-FIELD  S" Copied" LOG-INFO ;
S" notes.txt" 1024 COPIED  \ 2026-12-14T09:30:00Z INFO Copied bytes=1024 file=notes.txt
S" to do.txt" 300 COPIED  \ 2026-12-14T09:30:00Z INFO Copied bytes=300 file="to do.txt"
```

Each task keeps its own fields until its next line, so tasks that log at the same time don't mix them up.

`LOG-LEVEL` is the lowest level that's written. It's 1, for info, at first, so debug lines show up only when a program sets it to 0, such as with a `--verbose` switch. Save this as `chatty.fth`:

```forth chatty.fth
S" Write debugging lines too" S" -v --verbose" SWITCH VERBOSE
PARSE-OPTIONS
VERBOSE [IF] 0 TO LOG-LEVEL [THEN]
S" Reading settings" LOG-DEBUG
S" Started" LOG-INFO
```

```console
$ ians-forth chatty.fth
2026-12-14T09:30:00Z INFO Started
$ ians-forth chatty.fth --verbose
2026-12-14T09:30:00Z DEBUG Reading settings
2026-12-14T09:30:00Z INFO Started
```

`LOG-JSON` writes each line as a JSON object instead, the way services that collect logs read them, and `LOG-FID` sends the lines to a file, or anywhere else a file id leads:

```forth
TRUE TO LOG-JSON
S" notes.txt" S" file" LOG-FIELD  S" Backup finished" LOG-INFO  \ {"time":"2026-12-14T09:30:00Z","level":"INFO","msg":"Backup finished","file":"notes.txt"}
FALSE TO LOG-JSON
```

A line logged by any task but the main one has a `task` field with the task's name, right after the message, so lines from tasks that run at the same time can be told apart:

```forth
TASK SAMPLER  SAMPLER CONSTRUCT
: SAMPLE-RAIN ( -- )  S" Sampled" LOG-INFO ;
' SAMPLE-RAIN SAMPLER START-TASK  SAMPLER JOIN  \ 2026-12-14T09:30:00Z INFO Sampled task=SAMPLER
```

`LOG-FID` is the same for every task, so changing it moves the whole program's log. `LOGFILE-EXECUTE` sends only one task's lines somewhere else while a word runs, which lets a test read back what that word logs:

```forth
VARIABLE RAIN-LOG
RAIN-LOG $>FILE VALUE RAIN-FILE
RAIN-FILE ' SAMPLE-RAIN LOGFILE-EXECUTE  RAIN-FILE CLOSE-FILE THROW
RAIN-LOG $@ TYPE  \ 2026-12-14T09:30:00Z INFO Sampled
```
