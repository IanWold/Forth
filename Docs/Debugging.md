When a program doesn't do what you expect, the prompt is where you find out why. In this guide, we'll read an error, watch the stack while a program runs, stop a program where it failed or wherever you choose, step through its words, go to the code that needs fixing, look at what its tasks are doing, and find what makes it slow. It assumes you've read [Learning Forth](Tutorial.md), or know some Forth already.

## Reading an error

This program finds the fastest leg of a trip, from each leg's distance in kilometers and its time in hours. Save it as `trip.fth`:

```forth trip.fth
CREATE DISTANCES  120 , 90 , 45 , 60 ,
CREATE HOURS  2 , 1 , 0 , 1 ,
: LEG ( n -- km hours )  CELLS DUP DISTANCES + @  SWAP HOURS + @ ;
: SPEED ( km hours -- km/h )  / ;
: FASTEST ( -- km/h )  0  4 0 DO  I LEG SPEED MAX  LOOP ;
FASTEST .
```

It fails:

```console
$ ians-forth trip.fth; echo "Exit status $?"
trip.fth:6:1: error: /: Division by zero. [-10]
  at SPEED (trip.fth:4:31)
  at FASTEST (trip.fth:5:41)
Exit status 1
```

The first line starts with the file, line and column that Ian's Forth was reading, which is `FASTEST` on line 6, and then says what went wrong, with the error's number in brackets. Each line under it is one of your words that the error happened inside, starting with the innermost, and where in that word it was: `/` in `SPEED`, which `FASTEST` ran on line 5. Editors such as VS Code and CI systems such as GitHub Actions understand this form, so they can take you to each place. The exit status of 1 tells a script that runs the program that it failed.

Two errors come up more than any others. A word that Ian's Forth doesn't know, such as one spelled wrong, stops the program with -13, and a word that finds fewer numbers on the stack than it takes stops it with -4. Save these as `typo.fth` and `short.fth`:

```forth typo.fth
: SPEED ( km hours -- km/h )  / ;
120 2 SPED .
```

```forth short.fth
: SPEED ( km hours -- km/h )  / ;
120 SPEED .
```

```console
$ ians-forth typo.fth
typo.fth:2:7: error: SPED: Unable to recognize word. [-13]
$ ians-forth short.fth
short.fth:2:5: error: /: Requires 2 values on the stack. [-4]
  at SPEED (short.fth:1:31)
```

The first never got as far as running `SPEED`, so there's no `at` line, and in the second, `/` found only the 120.

At the prompt, an error also marks the word that failed in the line that you typed, and suggests words with a similar name when it's one that Ian's Forth doesn't know, as the [tutorial](Tutorial.md#finding-mistakes) shows. [Errors](Errors.md) lists every error's number, with what causes it and what to do about it.

## Watching the stack

The error says where the program failed, but not why. `~~` prints where it is and what's on the stack whenever the program gets to it, and then carries on as if it wasn't there. Put it in `FASTEST`, just before `SPEED`:

```forth trip.fth
CREATE DISTANCES  120 , 90 , 45 , 60 ,
CREATE HOURS  2 , 1 , 0 , 1 ,
: LEG ( n -- km hours )  CELLS DUP DISTANCES + @  SWAP HOURS + @ ;
: SPEED ( km hours -- km/h )  / ;
: FASTEST ( -- km/h )  0  4 0 DO  I LEG ~~ SPEED MAX  LOOP ;
FASTEST .
```

```console
$ ians-forth trip.fth
trip.fth:5: <3> 0 120 2
trip.fth:5: <3> 60 90 1
trip.fth:5: <3> 90 45 0
trip.fth:6:1: error: /: Division by zero. [-10]
  at SPEED (trip.fth:4:31)
  at FASTEST (trip.fth:5:44)
```

Each line is one time around the loop, with the fastest speed so far, then the leg's distance and its hours. The third leg took 0 hours, so the mistake is in the data rather than in the words. `~~` never stops a program, so it's safe anywhere, but take it out once you've found what you were looking for. To look at memory rather than the stack, such as a buffer that a word filled, `DUMP` prints the cells from an address, four to a line.

## Stopping where it failed

Take `~~` back out, and run the program with `--debug`. When an error isn't caught, rather than ending, the program stops at a prompt where it failed, with its stacks as they were and every word defined:

```
$ ians-forth --debug trip.fth
trip.fth:6:1: error: /: Division by zero. [-10]
  at SPEED (trip.fth:4:31)
  at FASTEST (trip.fth:5:41)
Stopped where the program failed, with its stacks as they were. Other tasks wait while you're here, and leaving ends the program.
<1> 90
||> 2 LEG .S
    <3> 90 45 0
<3> 90 45 0
||> 2DROP  1 HOURS 2 CELLS + !
<1> 90
||> FASTEST .
    90
<1> 90
||> exit
```

The `90` is the fastest speed that `FASTEST` had found when it failed. `/` takes its two numbers before it fails, so they're gone, but `2 LEG` gets the third leg again. Changing its hours to 1 shows that `FASTEST` works once the data is right. Then you can fix `trip.fth` to match, as [Finding the code](#finding-the-code) does.

A line that fails at this prompt is reported as at any other, and the stacks go back to how they were before it, so a mistake doesn't lose what you were looking at. `exit` or Ctrl+D leaves the prompt and ends the program as the error would have, with exit status 1, and `BYE` ends it as `BYE` always does. If you've used Gforth, its `--debug` means something else, but I chose the name anyway, since people expect a debugger from it.

## Stepping through a word

`DBG` runs a word one step at a time. Before each step, it shows what's on the stack and the rest of the line that's about to run, and then waits for you to type a line:

```
||> 45 0 DBG SPEED
    Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
    : SPEED
    <2> 45 0 | / ;
||> DROP 1
    <2> 45 1 | / ;
||>
    <1> 45 | ;
<1> 45
```

An empty line runs the next step. `i` goes into the next word if it's one that you defined, and steps through that too, `o` finishes the word that you're in and stops after it, `c` runs the rest without stopping, and `q` stops right away and leaves the stacks as they are. Any other line runs as Forth with the stacks as they are at that step, as `DROP 1` did here, and then the step is shown again. A line that fails is reported, and the stacks go back to how they were before it, so you're still at the same step.

## Stopping partway

`DBG` starts at the beginning of a word that you type at the prompt. To stop in the middle of a program instead, put `BREAK:` in a definition where you want it to stop:

```forth trip.fth
CREATE DISTANCES  120 , 90 , 45 , 60 ,
CREATE HOURS  2 , 1 , 0 , 1 ,
: LEG ( n -- km hours )  CELLS DUP DISTANCES + @  SWAP HOURS + @ ;
: SPEED ( km hours -- km/h )  / ;
: FASTEST ( -- km/h )  0  4 0 DO  I LEG BREAK: SPEED MAX  LOOP ;
FASTEST .
```

When the program gets there, it says where it stopped, and then steps through the rest of the definition as `DBG` does. `c` carries on until the program gets to `BREAK:` again, which here is the next time around the loop:

```
$ ians-forth trip.fth
Stopped at BREAK: in FASTEST (trip.fth:5:41). Other tasks wait until you carry on.
Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
<3> 0 120 2 | SPEED MAX  LOOP ;
||> c
Stopped at BREAK: in FASTEST (trip.fth:5:41). Other tasks wait until you carry on.
Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
<3> 60 90 1 | SPEED MAX  LOOP ;
||> c
Stopped at BREAK: in FASTEST (trip.fth:5:41). Other tasks wait until you carry on.
Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
<3> 90 45 0 | SPEED MAX  LOOP ;
||> q
```

`q` stops the program as `QUIT` does. `BREAK:` stops only where there's someone to stop for: at the prompt, in a program run with `--debug`, and when Ian's Forth's input and output are a terminal. Anywhere else it does nothing, so a program that still has one in it runs as usual in a pipeline or as a service:

```console
$ ians-forth trip.fth | cat
trip.fth:6:1: error: /: Division by zero. [-10]
  at SPEED (trip.fth:4:31)
  at FASTEST (trip.fth:5:48)
```

`BREAK:` can only be used inside a definition, and it works inside a quotation and after `DOES>` too.

## Finding the code

Once you know which word to change, `LOCATE` shows the file and the line where it was defined, along with its definition, and `WHERE` lists each line of your definitions that uses it. Here they look at `trip.fth` with its data fixed, and without its `BREAK:`:

```forth trip.fth
CREATE DISTANCES  120 , 90 , 45 , 60 ,
CREATE HOURS  2 , 1 , 1 , 1 ,
: LEG ( n -- km hours )  CELLS DUP DISTANCES + @  SWAP HOURS + @ ;
: SPEED ( km hours -- km/h )  / ;
: FASTEST ( -- km/h )  0  4 0 DO  I LEG SPEED MAX  LOOP ;
FASTEST .
```

```forth
INCLUDE trip.fth  \ 90
LOCATE SPEED
\ trip.fth:4
\ : SPEED ( km hours -- km/h )  / ;
WHERE SPEED  \ trip.fth:5: : FASTEST ( -- km/h )  0  4 0 DO  I LEG SPEED MAX  LOOP ;
```

`EDIT SPEED` opens the file in your text editor at that line, and `SEE SPEED` shows only the definition, which works for a word defined at the prompt too, where there's no file to show.

Once a bug is fixed, a test keeps it from coming back, as the [testing guide](Testing.md) shows.

## Tasks

A program with tasks fails in more ways, since a task can fail while the others carry on, or get stuck waiting for a task that has failed. This program gives out 8 slices of pizza between the guests at each party, with a task that takes the parties from a channel, as [Tasks and Channels](Tasks.md) explains:

```forth party.fth
1 CHANNEL VALUE PARTIES
: SLICES ( guests -- each )  8 SWAP / ;
: SERVING ( -- )  BEGIN PARTIES RECEIVE WHILE SLICES . CR REPEAT DROP ;
TASK WAITER  WAITER CONSTRUCT  ' SERVING WAITER START-TASK
4 PARTIES SEND  2 PARTIES SEND  0 PARTIES SEND  1 PARTIES SEND  8 PARTIES SEND
PARTIES CLOSE-CHANNEL
```

```console
$ ians-forth party.fth
2
4
party.fth:5:59: error: /: Division by zero. [-10]
  at SLICES (party.fth:2:37)
  at SERVING (party.fth:3:47)
  in task WAITER
party.fth:5:75: error: SEND: No task can run: operator waits to send. [-261]
```

The party of 0 makes `WAITER` fail, and then the main task, `OPERATOR`, waits forever to send the last party, since nothing takes parties from the channel any more. Ian's Forth sees that no task can run, and says what each one was waiting for.

With `--debug`, a task that fails stops in that task, with its stacks as they were. `.TASKS` lists the tasks, with what each one is doing, and what it's waiting for if it's waiting:

```
$ ians-forth --debug party.fth
2
4
party.fth:5:59: error: /: Division by zero. [-10]
  at SLICES (party.fth:2:37)
  at SERVING (party.fth:3:47)
  in task WAITER
Stopped where task WAITER failed, with its stacks as they were. Other tasks wait while you're here, and leaving lets the task fail.
<0>
||> .TASKS
    OPERATOR  waiting  waits to send
    WAITER    running
<0>
||> exit
party.fth:5:75: error: SEND: No task can run: operator waits to send. [-261]
Stopped where the program failed, with its stacks as they were. Other tasks wait while you're here, and leaving ends the program.
<0>
||> exit
```

Leaving the task's prompt lets the task fail as it would have, and then the program carries on until it stops again where the main task got stuck.

While a program is stopped, at `BREAK:`, in `DBG` or with `--debug`, the other tasks don't get a turn, so nothing changes while you look around. A line that you type there can still give them one, as `PAUSE` and `MS` do. `BREAK:` in a task's word stops that task, and the line that says where it stopped ends with the task's name, as in `in task WAITER`.

## Finding what's slow

When a program works but is slower than you'd like, run it with `--profile`. It runs as usual, and when it ends, it prints a table on standard error with each word that you defined, how many times it was used, how long it spent working, and how long it spent waiting, with the one that worked longest first. This program counts the primes below 10,000 in a task, while the main task waits for the answer:

```forth primes.fth
: PRIME? ( n -- flag )
    DUP 2 < IF DROP FALSE EXIT THEN
    DUP 2 ?DO  DUP I MOD 0= IF DROP UNLOOP FALSE EXIT THEN  LOOP
    DROP TRUE ;
: PRIMES ( n -- count )  0 SWAP 0 ?DO  I PRIME? IF 1+ THEN  LOOP ;
1 CHANNEL VALUE COUNTS
: COUNTING ( -- )  10000 PRIMES COUNTS SEND ;
TASK FINDER  FINDER CONSTRUCT  ' COUNTING FINDER START-TASK
: REPORT ( -- )  COUNTS RECEIVE DROP . ." primes below 10,000" CR ;
REPORT
```

```
$ ians-forth --profile primes.fth
1229 primes below 10,000
Calls  Working  Waiting  Word
    1  71.6 ms           COUNTING
    1  71.6 ms           PRIMES
10000  71.4 ms           PRIME?
    1  5.76 µs  71.7 ms  REPORT
```

Working is how long a word took from start to finish, counting the words that it used, but not the time that it spent waiting. Waiting is the time that it spent waiting, in `MS`, for a channel, for the network or another program, or while other tasks took their turns, and it's blank when there was none. `REPORT` took as long as `COUNTING`, but nearly all of it was waiting for the count to come through the channel. The time goes in `PRIME?`, which tries every number below `n` as a divisor, when stopping at its square root would be enough.

The table comes whenever the program ends, whether it finishes, fails or leaves with `BYE`, and it goes to standard error, so the program's own output can still go to a file or a pipe. Counting takes time too, so a word that uses many short words looks slower than it is. At the prompt, `' REPORT PROFILE` does the same for one word, and `BENCH` runs a word many times and prints its average and fastest times, which is the way to compare two versions of `PRIME?`.
