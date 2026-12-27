Once a program has several tasks, the hard part isn't starting them. It's knowing that each one has finished, failed or stopped, and that none is still running when the word that started it returns. This guide, part of Idiomatic Ian's Forth, is about putting tasks together so that the rest of the program can see all of that: starting tasks inside a group, handing them their work and taking their results through channels, keeping what one task uses from another, and cancelling them and giving them deadlines. It assumes you've read the [tasks guide](Tasks.md), which explains the words.

## Tasks are for waiting

Tasks take turns on one core, so they let a program wait for a server, a sensor and a timer at the same time, but they don't make a computation any faster. Work that only computes, split across tasks, takes as long as it did in one, plus the cost of switching between them. Reach for a task when a word has to wait for something while something else goes on.

## A group around the tasks a word starts

A word that starts tasks starts them inside `TASK-GROUP-EXECUTE`, so it doesn't return until they've all finished, and an exception in any of them comes out of the word, as an exception in a word it called would. Without a group, a program has to arrange all of that itself. Here a cook prepares a dish in a task of its own while the waiter serves what comes through the pass, and the cook's word catches its own exception into a value and closes the channel, so that the waiter stops waiting and can throw it:

```forth
TASK COOK  COOK CONSTRUCT
0 VALUE DISH
0 VALUE PROBLEM
4 CHANNEL VALUE PASS
S" The dish burnt." EXCEPTION CONSTANT BURNT

: PREPARE ( -- )  DISH 0= IF  BURNT THROW  THEN  DISH 10 * MS  DISH PASS SEND ;
: PREPARE-SAFELY ( -- )  ['] PREPARE CATCH TO PROBLEM  PASS CLOSE-CHANNEL ;

: DINNER ( dish -- )
    TO DISH  0 TO PROBLEM
    ['] PREPARE-SAFELY COOK START-TASK
    BEGIN  PASS RECEIVE  WHILE  ." Served " .  REPEAT DROP
    PROBLEM THROW ;
3 DINNER  \ Served 3
```

It works once, but the dish goes to the task through a value that every task shares, the channel stays closed afterwards so there can't be a second dinner, and if the waiter is stopped while it waits, the cook carries on alone.

We can fix all three with a group. The cook gets the dish and the channel on its stack from `START-TASK-WITH`, the channel is made for each dinner by `CHANNEL-EXECUTE` and given back after it, and an exception in the cook cancels the waiter and comes out of `DINNER`:

```forth
: PREPARE ( dish pass -- )  OVER 0= IF  BURNT THROW  THEN  OVER 10 * MS  TUCK SEND  CLOSE-CHANNEL ;
: SERVE-ALL ( pass -- )  BEGIN  DUP RECEIVE  WHILE  ." Served " .  REPEAT  2DROP ;
: KITCHEN ( dish pass -- )  DUP >R  2 ['] PREPARE COOK START-TASK-WITH  R> SERVE-ALL ;
: DINNER ( dish -- )  4 [: ['] KITCHEN TASK-GROUP-EXECUTE ;] CHANNEL-EXECUTE ;
3 DINNER  5 DINNER  \ Served 3 Served 5
0 ' DINNER CATCH NIP BURNT = .  \ -1
```

The [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather) is the same shape, with a cook for each station in `sampler.fth`, and the waiter in `recorder.fth`, which takes the readings from all of them inside one group. When the number of tasks depends on what the program reads, `EXECUTE-TASK` makes each one in memory of its own, as the [tasks guide](Tasks.md#a-pool-of-workers)'s pool of workers does.

## Channels between tasks

A channel says which task hands what to which, waits when there's nothing to take or no room for more, and says when there's no more to come, with `CLOSE-CHANNEL`. So work and results go through channels, and a task that receives stops when the channel is closed and empty, rather than when a count it was given runs out.

Tasks can share variables too, since nothing else runs between two of a task's waits, so a count that every task adds to, or a setting they all read, can be an ordinary variable. What can't be shared is anything that's in use across a wait.

## A task's own memory

A buffer that a program makes with `CREATE` is shared by every task, so a word that waits while it fills one, as `READ-LINE` does on a serial port or a socket, lets another task fill it too, and the first task reads the second one's line:

```forth
CREATE REPLY 80 CHARS ALLOT
: ANSWER ( fileid -- addr u )  REPLY 80 ROT READ-LINE THROW DROP  REPLY SWAP ;
```

Each task has a `PAD` of its own, so a word that uses `PAD` instead works the same however many tasks use it at once:

```forth
: ANSWER ( fileid -- addr u )  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP ;
S" 52" S>FILE  DUP ANSWER TYPE  CLOSE-FILE THROW  \ 52
```

For a buffer of another size, `ALLOCATE-EXECUTE` gives the word memory of its own for as long as it runs. Each task has its own stacks, locals, `BASE`, short-lived strings and redirected output too, as [Design Principles](Design.md#state-has-an-owner) lists, so what tasks share is what the program makes itself.

## Long computations

A task that computes for a long time without waiting holds up every other task, and it can't be cancelled until it waits. A loop that reads a socket or a pipe is the exception, since reading one gives the others a turn once the task has run for 10 milliseconds, even when what it reads is already there, though reading a file on disk never does, and neither does writing while there's room. A long loop gives the others a turn with `PAUSE` now and then:

```forth
: SUM-TO ( n -- sum )  0 SWAP 0 ?DO  I +  I 1000 MOD 0= IF  PAUSE  THEN  LOOP ;
10000 SUM-TO .  \ 49995000
```

## Cancelling and deadlines

A deadline belongs to the word that knows how long is too long, around everything it covers, with `TIMEOUT-EXECUTE`. When the time is up, it stops the word with exception -292, so the word's `CATCH`es and scopes run, and around a group it cancels the group's tasks and waits for their cleanup:

```forth
: SLOW-ANSWER ( -- n )  500 MS 42 ;
: ASK ( -- n )  100 ['] SLOW-ANSWER TIMEOUT-EXECUTE ;
' ASK CATCH .  \ -292
```

A word that waits several times in a row for the same deadline, such as for each of several channels, can share one `ALARM`, a channel that the clock sends the time down once, which `WAIT-CHANNELS` waits for along with the others. `HELP ALARM` shows how.

Cancelling a task with `KILL`, or a group cancelling its tasks, throws -299 at the task's next wait, once. So a `CATCH` that catches everything, to carry on past a failure, has to let the exceptions through that mean something outside the word wants it to stop: -299 for cancelling, -292 for a deadline, and -28 for Ctrl+C. One that doesn't turns a cancel into a failure that it carries on from, so a task that runs it in a loop never stops:

```forth
: TRY ( xt -- )  CATCH ?DUP IF  ." Failed with " .  THEN ;
```

This `TRY` throws those three again, and reports the rest:

```forth
: STOPPING? ( n -- flag )  DUP -299 =  OVER -292 = OR  SWAP -28 = OR ;
: TRY ( xt -- )  CATCH  DUP STOPPING? IF  THROW  THEN  ?DUP IF  ." Failed with " .  THEN ;
: BROKEN ( -- )  1 0 / DROP ;
' BROKEN TRY  \ Failed with -10
```

## Testing words that wait

A test of a word that waits shouldn't take as long as the word waits. `FAKE-CLOCK-EXECUTE` runs a word on a clock that jumps straight to the next thing it waits for, once it and its tasks are all waiting, so a word that waits for minutes finishes at once, and the times it reads are the same on every run:

```forth
: BREW-TEA ( -- )  4 60 * 1000 * MS  ." Brewed at " NOW S" %R" TIME>S TYPE ;
S" 2026-12-14T09:30:00Z" S>TIME? DROP  ' BREW-TEA FAKE-CLOCK-EXECUTE  \ Brewed at 09:34
```

The weather station's tests run each watch this way, so a test of readings an hour apart takes no time, and the times in its log are always the same.
