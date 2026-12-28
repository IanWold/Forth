Ian's Forth runs programs from the command line as well as at the prompt, so you can use it for the small tools and scripts you might otherwise write for a shell. This guide assumes you've read [Learning Forth](Tutorial.md), or know some Forth already.

A program on the command line is one or more files, and any code given with `-e`, which Ian's Forth runs in order, so a later file can use the words that an earlier one defined. When the last one ends, Ian's Forth leaves with an exit status that tells the shell whether it worked, so a script or a CI job can stop when it didn't. The arguments after the first file are the program's to use up, and standard input, output and error are file ids, which the file words read and write as they do files. Ctrl+C stops a program in order, running its cleanup first, as [Tasks and Channels](Tasks.md#ctrlc-and-other-signals-stop-a-program-cleanly) shows. That's what lets a program work as one command among others, in a pipeline or started by cron.

For the files that a program reads and writes, see [Files and Streams](FilesAndStreams.md), and for the commands it runs, [Running Other Programs](RunningPrograms.md). [Tools](Tools.md) checks a program without running it, and runs it again each time you save it.

## Running a program

Give Ian's Forth a file, and it runs it and then leaves. Save this as `hello.fth`:

```forth hello.fth
#!/usr/bin/env ians-forth
.( Hello from a script) CR
```

```console
$ ians-forth hello.fth
Hello from a script
```

With more than one file, it runs them in order, so a file can use the words that an earlier one defined.

On Linux and macOS, a file that starts with `#!/usr/bin/env ians-forth`, as `hello.fth` does, runs like any other command. Make it executable and run it:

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

The number in brackets is the error's code, the one `CATCH` would leave, and [Errors](Errors.md) says what each one means. Editors such as VS Code and CI systems such as GitHub Actions read this form, so they can mark the line. When the error happens inside words defined in files, a line under it for each word says where that word was when the error passed through it, and [Finding Bugs](Debugging.md#reading-an-error) goes through reading them.

To choose the exit status yourself, use `(BYE)`, as in `3 (BYE)`. [Exit statuses](CommandLine.md#exit-statuses) lists the others, such as 2 for a mistake in the command line and 130 for Ctrl+C, and says how a signal stops a program in order, so that its cleanup runs first.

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

If the code fails on a line, the error says which line of standard input it was on, and the lines after it aren't read:

```console
$ printf '10\n5\n0\n4\n' | ians-forth -n 'S>N? DROP 100 SWAP / . CR'; echo "Exit status $?"
10
20
stdin:3:1: error: /: Division by zero. [-10]
Exit status 1
```

## Arguments and the environment

Anything after a file is passed to your program. `NEXT-ARG` uses up the next argument and leaves it as a string, or leaves `0 0` once they've all been used. Save this as `greet.fth`:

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

`ARG` leaves an argument without using it up: `1 ARG` is the next one, and `0 ARG` is the name of the program, `ians-forth`. `ARGC @` is how many there are, counting `0 ARG`, and `SHIFT-ARGS` uses up the next one without leaving it, for an argument you want to skip.

When a program ends, Ian's Forth runs any arguments that are left as programs too, so use up the ones that are meant for yours. `hello.fth` doesn't use its arguments, so Ian's Forth looks for a program called `Ada`:

```console
$ ians-forth hello.fth Ada; echo "Exit status $?"
Hello from a script
File not found: Ada
Exit status 1
```

For options such as `-v` and `--port 9000`, see [Options and settings](#options-and-settings).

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

The environment belongs to the whole program, so a variable that one task sets is set for every task. To give a variable only to the programs that one word starts, `PROGRAM-ENV-EXECUTE` runs the word with it, as [Running Other Programs](RunningPrograms.md#a-folder-and-variables-of-its-own) shows.

`HOME-DIR` leaves the folder that's yours on the computer. `CONFIG-DIR` leaves the folder where programs keep their settings, and `CACHE-DIR` the one where they keep files that they could make again, such as downloads. They're in different places on Linux, macOS and Windows, so a program that uses them, rather than a path you wrote out, keeps its files where people expect them on each.

## Standard input and output

`STDIN`, `STDOUT`, and `STDERR` stand for standard input, output, and error, and you read and write them with the same words as files. `EACH-LINE` runs a word on every line that's left in a file, so this numbers the lines that are piped into it. Save this as `number.fth`:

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
$ ians-forth --build welcome.fth -o welcome --embed banner.txt; echo "Exit status $?"
No files match banner.txt.
Exit status 1
```

The second build stops, since `banner.txt` is gone. Before the program is built, `PROGRAM-PATH` leads to the file beside `welcome.fth`, so the program works from any folder. Once it's built, the path leads inside the program, as if the program were a folder that held its files, and `SLURP-FILE`, `OPEN-FILE`, `TEMPLATE-FILE`, `INCLUDED`, `GLOB` and the other file words read them from there. They can't be changed, so opening one for writing leaves an ior. A path without `PROGRAM-PATH` still leads to a file on the disk, relative to the current folder, so a built program can read the user's own files even when they have the same names as the ones inside it.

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

An option that wasn't declared, or a value that's wrong, prints what's wrong and the same list on standard error, and leaves with exit status 2, as other commands do:

```console
$ ians-forth greeter.fth --times many Ada; echo "Exit status $?"
--times needs a number, not many.

Options:
  -l, --loud           Say it loudly
  -t, --times=N        How many times to say it (default 1)
  -g, --greeting=TEXT  The greeting to use (default Hello)
  -h, --help           Print this help
Exit status 2
```

When there's more than one problem, it prints each of them before the list. `.USAGE` prints the list too, so a program that declares `-h` and `--help` itself can print a line about its other arguments first.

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

In the file, a number is a JSON number, a switch is `true` or `false`, and a duration or text is a string, such as `"30m"`. I chose to leave keys that aren't settings alone, so a newer file still works with an older program. In the environment, a switch is `1`, `0`, `true` or `false`, and a variable that's empty counts as not set.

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

Your program's tests can run it with arguments, just as its users do, since `EXECUTABLE-PATH` leaves the path of the `ians-forth` that's running them. Save this as `tides-test.fth`:

```forth tides-test.fth
: TIDES ( addr u -- )  2>R EXECUTABLE-PATH S" tides.fth" PROGRAM-PATH 2R> 3 RUN  2DUP TYPE  DROP FREE THROW ;
T{ S" --station=8518750" S\" Station 8518750, 7 days\n" ' TIDES PRINTS? -> TRUE }T
```

```console
$ ians-forth --test tides-test.fth
1 test passed.
```

## Logging

A program that runs for a while, such as a server or a nightly job, is easier to look after when it keeps a log of what it does, since you weren't watching when something went wrong. `LOG-INFO` writes a line on standard error with the time in UTC, the level and a message, and `LOG-DEBUG`, `LOG-WARN` and `LOG-ERROR` write lines at the other levels:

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
