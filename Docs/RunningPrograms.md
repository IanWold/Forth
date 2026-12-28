A script often gets its work done by running other programs, such as `git`, `tar` or a compiler, and Ian's Forth runs them in one of two ways. `SYSTEM` and `SH-GET` hand a command line to the shell, which is quickest to write and lets you use pipes and wildcards, but means quoting any text that came from outside. `RUN` and `OPEN-PROGRAM` start the program themselves, with each argument as you give it, so there's nothing to quote. After `SYSTEM` or `RUN`, `$?` leaves the program's exit status, as it does in a shell, and `CLOSE-PIPE` leaves it for a program that you opened.

What a program prints comes back as a string, or through a pipe that your program reads as it goes, and a pipe carries bytes, since only you know whether the program writes text. Your other tasks take turns while a program runs, so several programs can run at once, and you can give each one a folder and variables of its own.

## Run a command and capture its output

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

## Without a shell

`RUN` runs a program without a shell, so there's nothing to quote. The program's name and its arguments go on the stack as strings, followed by how many there are, and each argument reaches the program as it is:

```forth
S" ls" S" Ada's notes.txt" 2 RUN  2DUP TYPE  DROP FREE THROW  \ Ada's notes.txt
```

Ian's Forth finds the program in the folders that `PATH` names, as a shell does. If it can't find the program or start it, `RUN` throws exception -291 with the reason, where `SYSTEM` leaves it to the shell, which prints a message of its own and sets `$?` to 127:

```forth
S" weather-tool" 1 RUN  \ RUN: Unable to find weather-tool in the folders that PATH names.
```

Afterwards, `$?` leaves the program's exit status, as it does after `SYSTEM`.

`RUN-WITH` hands the program a string as its standard input, so a script can pass text to a tool such as `sort` or `jq` and read the answer:

```forth
S\" pear\napple\n" S" sort" 1 RUN-WITH  2DUP TYPE  DROP FREE THROW  \ apple
\ pear
```

What a program prints to standard error goes to the screen, as it does for the commands that `SYSTEM` runs. `RUN-ERRORS` leaves it as a second string instead, for when the errors are part of the answer, such as a compiler's messages.

## Talking to a program as it runs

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

What the program prints is read as it comes, so a program can write as much as it likes to the file before it reads anything back. Ian's Forth keeps up to about 64 KB of it that hasn't been read, and then the program waits until some is, so a program that prints far more than is read doesn't fill the memory. While a write to the program waits, there's no limit, so writing everything first never gets stuck. A pipe carries bytes rather than text, which makes no difference to ASCII text such as this, and [Streams](Streams.md#text-and-bytes) shows how to read and write other text through one.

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

## A folder and variables of its own

The current folder and the environment belong to the whole program, so `SET-DIR` and `SETENV` change them for every task. `PROGRAM-DIR-EXECUTE` runs a word with the programs that it starts starting in another folder, and `PROGRAM-ENV-EXECUTE` runs one with a variable set for them, taking the value and then the name as `SETENV` does. Neither changes anything for the rest of the program, so tasks that run programs at the same time can each give theirs a folder and variables of their own:

```forth
S" reports" MAKE-DIR THROW  S" Done" S" reports/june.txt" SPIT-FILE
: LIST-REPORTS ( -- )  S" ls" 1 RUN  2DUP TYPE  DROP FREE THROW ;
S" reports" ' LIST-REPORTS PROGRAM-DIR-EXECUTE  \ june.txt
: SHOW-NAME ( -- )  S" printenv" S" GREETING_NAME" 2 RUN  2DUP TYPE  DROP FREE THROW ;
S" Grace" S" GREETING_NAME" ' SHOW-NAME PROGRAM-ENV-EXECUTE  \ Grace
```

Inside another, they add to what the outer one gave: a folder that doesn't start from the root is inside the outer one's, and the inner value of a variable wins. An empty value removes a variable. They last until the word ends, even if it throws an exception, and a task that the word starts doesn't get them. The folder isn't checked until a program starts, and then `RUN` throws exception -291 if it isn't there. The system reads its name as it is, as it reads a program's arguments, so a `..` after a link leads where `REAL-PATH` says, as [Folders](Folders.md#folders) shows.

## Time limits and stopping a program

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
