An error in Ian's Forth is a number, and usually a message to go with it. `THROW` throws the number, and `CATCH` leaves it, so a program tells one error from another by its number, while the message is for whoever reads it. When nothing catches an error, Ian's Forth prints the message with the file, line and column where it happened, and a line for each of your words that it passed through on the way out. [Errors](Errors.md) lists every number that Ian's Forth throws, with what causes each.

This guide is about errors of your own: making one with a message that says what was wrong, adding to the message of one you caught so that it says what the program was doing too, and logging one when a program should carry on.

## Errors of your own

To stop with a message of its own, a program can make an exception with `EXCEPTION`, which leaves a number for `THROW`. When nothing catches it, Ian's Forth prints the message, and a program run from the command line ends with exit status 1:

```forth
S" Requires a file name." EXCEPTION CONSTANT NO-FILE
: FILE-ARG ( -- addr u )  NEXT-ARG DUP 0= IF NO-FILE THROW THEN ;
' FILE-ARG CATCH NO-FILE = .  \ -1
```

`CATCH` can tell each exception apart from Forth's own, since each one has a number of its own. Uncaught, it looks like this. Save this as `report.fth`:

```forth report.fth
S" Requires a file name." EXCEPTION CONSTANT NO-FILE
: FILE-ARG ( -- addr u )  NEXT-ARG DUP 0= IF NO-FILE THROW THEN ;
FILE-ARG SLURP-FILE TYPE
```

```console
$ ians-forth report.fth; echo "Exit status $?"
report.fth:3:1: error: Requires a file name. [-2048]
  at FILE-ARG (report.fth:2:54)
Exit status 1
```

The number in brackets is the one that `EXCEPTION` gave it.

`THROW$` throws a number with a message that the program makes as it runs, so the message can say which value was wrong. It takes the number first, as `THROW` does, and 0 throws nothing:

```forth
: CHECK-DAYS ( n -- n )  DUP 1 15 WITHIN 0= IF -24 S" Requires from 1 to 14 days." THROW$ THEN ;
30 CHECK-DAYS  \ CHECK-DAYS: Requires from 1 to 14 days.
```

## Rewording an error you caught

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

## Logging an error and carrying on

A program that carries on after an error can log it instead. `ERROR$` leaves the message of the error with a number that the task caught last, and `ERROR-LOCATION` leaves where it happened, as the trace's lines show it:

```forth
: LOAD-STATIONS ( -- )  S" stations.json" SLURP-FILE 2DROP ;
: SETUP ( -- )  ['] LOAD-STATIONS CATCH ?DUP IF S" Unable to load the stations." THROW$ THEN ;
: LOG-FAILURE ( n -- )  DUP ERROR-LOCATION S" at" LOG-FIELD  ERROR$ LOG-ERROR ;
: START ( -- )  ['] SETUP CATCH ?DUP IF LOG-FAILURE THEN ;
START  \ 2026-12-14T09:30:00Z ERROR Unable to load the stations: File not found: stations.json at=LOAD-STATIONS
```

In a file, the place has the file, line and column too, such as `LOAD-STATIONS (stations.fth:1:43)`.

## Errors from tasks and packages

An error that a task passes on through `JOIN` keeps the task's trace, with an `in task` line where the task's part of it ends, and `ERROR-LOCATION` ends with the task's name. Save this as `tally.fth`:

```forth tally.fth
TASK TALLIER  TALLIER CONSTRUCT
: TALLY ( -- )  0 0 / DROP ;
' TALLY TALLIER START-TASK
TALLIER JOIN
```

```console
$ ians-forth tally.fth
tally.fth:4:9: error: /: Division by zero. [-10]
  at TALLY (tally.fth:2:21)
  in task TALLIER
  at JOIN (built in)
```

[When a task fails](Tasks.md#when-a-task-fails) says more about how they get there. An error in a package's words starts with the package's name, such as `tides: Requires a station other than 0.`, so it's clear which package it came from, and it leaves out the words the package keeps private, so it names the word that the program called. And a program that runs out of memory throws -59, which `CATCH` can catch as it catches any other error.
