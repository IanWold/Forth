Tasks let a program do several things at once: wait for two servers at the same time, read a sensor while it writes a log, or share jobs out among workers. This guide starts with tasks and how they pass work to each other, then shows groups, which keep track of the tasks that a word starts, how a task's exceptions reach the rest of the program, how to cancel a task, and how to keep time. It ends with a pool of workers, which we'll build from these words. It assumes you've read [Learning Forth](Tutorial.md).

## Taking turns

A task runs a word while the rest of the program carries on. Tasks take turns rather than running at the same moment: each one runs until it waits, as `MS` and `RECEIVE` do, or gives the others a turn with `PAUSE`. So nothing else runs between two waits, and tasks can share variables without locks.

The other side of that is that a task that computes for a long time without waiting holds up the rest, so put a `PAUSE` in its loop. Every word that can wait says so in its help, which is where other tasks get their turns. A word that reads a socket or a pipe gives them a turn even when what it reads is already there, once its task has run for 10 milliseconds, so a loop that reads a fast program or a busy connection needs no `PAUSE` of its own.

## Starting a task

`TASK` names a task, `CONSTRUCT` gets it ready, and `START-TASK` starts it running a word. `JOIN` waits for the word to finish:

```forth
TASK HELPER  HELPER CONSTRUCT
: GREET ( -- )  ." Hello from a task" ;
' GREET HELPER START-TASK
HELPER JOIN  \ Hello from a task
```

A task starts with empty stacks. `START-TASK-WITH` moves values from your stack to the new task's, so it takes the values, how many there are, the word and the task:

```forth
: AREA ( width height -- )  ." The area is " * . ;
3 4  2 ' AREA HELPER START-TASK-WITH
HELPER JOIN  \ The area is 12
```

Once a task's word has finished, `START-TASK` or `START-TASK-WITH` can start it again, as here, but not while it's still running, which is why `JOIN` comes first. `TASK-STATE` says what a task is doing: `TASK-MADE` for one that `CONSTRUCT` has made and nothing has started yet, `TASK-RUNNING` or `TASK-WAITING` while its word runs, and `TASK-ENDED`, `TASK-FAILED` or `TASK-CANCELLED` once the word is done.

`TASK` makes a fixed number of tasks when the program is compiled. When the number depends on what your program reads, `EXECUTE-TASK` makes a task in memory of its own, starts it, and leaves its address. The task is named after its word, and its memory is yours to give back with `FREE` once the task has finished:

```forth
: TICK ( -- )  ." Tick" ;
' TICK EXECUTE-TASK
DUP JOIN  FREE THROW  \ Tick
```

`FREE` gives -60 for a task that's still running, since its memory is still in use.

## Channels

Tasks pass numbers and strings to each other through channels, as Go's goroutines do. `CHANNEL` makes one that holds as many items as you say. `SEND` puts a number in, and waits while the channel is full. `RECEIVE` takes the next one out with a true flag, and waits while the channel is empty.

`CLOSE-CHANNEL` says that nothing more is coming. A task that receives from a closed channel gets what's left in it and then a false flag, which ends its loop:

```forth
4 CHANNEL VALUE READINGS
: AVERAGE ( -- )  0 0 BEGIN  READINGS RECEIVE  WHILE  UNDER+ 1+  REPEAT  DROP  ." Average " / . ;
' AVERAGE HELPER START-TASK
21 READINGS SEND  19 READINGS SEND  23 READINGS SEND  READINGS CLOSE-CHANNEL
HELPER JOIN  \ Average 21
READINGS FREE THROW
```

A channel that holds 0 items hands each number straight from one task to another, so `SEND` waits until a task takes it. Sending down a closed channel throws -293, and so does a `SEND` that's waiting when the channel closes. `SEND$` and `RECEIVE$` pass copies of strings, and `WAIT-CHANNELS` waits for whichever of several channels has something first. It always takes the first ready one in the order you gave them, so put the channel that matters most first.

A table or memory sent down a channel is the receiving task's to give back from then on. If the sender registered it with `FREE-LATER`, `GIVE` moves the registration to the receiving task, as [Memory and Resources](Memory.md#tasks) shows, so the sender's scope doesn't give it back while the other task still uses it.

## Sharing state across a wait

Tasks only take turns at a wait, so a word that reads a variable and writes it back with no wait in between has the variable to itself, and needs no lock. When it waits in the middle, though, such as to ask a database or another service, the other tasks run there, and one of them can change what it read. `SELL` reads the stock, waits 20 milliseconds where a real one would record the sale, and writes back the stock less what it sold, so two clerks who sell at once both start from 10, and one sale is lost:

```forth
VARIABLE STOCK  10 STOCK !
: SELL ( n -- )  STOCK @  20 MS  SWAP - STOCK ! ;
TASK CLERK-A  CLERK-A CONSTRUCT  TASK CLERK-B  CLERK-B CONSTRUCT
: UNSAFE-SALE ( -- )  1 SELL ;
' UNSAFE-SALE CLERK-A START-TASK  ' UNSAFE-SALE CLERK-B START-TASK
CLERK-A JOIN  CLERK-B JOIN  STOCK ?  \ 9
```

A mutex keeps the other tasks out across the wait. `GET` takes it, waiting while another task has it, and `RELEASE` gives it back, so only one task at a time runs what's between them. `/MUTEX` is the memory that one takes, and `MUTEX-INIT` gets it ready. `LOCKED` gives the mutex back in a scope, as [Scopes](Memory.md#scopes) explains, so it's given back even when the word it runs throws:

```forth
CREATE STOCK-LOCK  /MUTEX ALLOT  STOCK-LOCK MUTEX-INIT
: LOCKED ( xt -- )  [: STOCK-LOCK GET  STOCK-LOCK ['] RELEASE EXECUTE-LATER DROP  EXECUTE ;] SCOPE-EXECUTE ;
: SALE ( -- )  ['] UNSAFE-SALE LOCKED ;
10 STOCK !
' SALE CLERK-A START-TASK  ' SALE CLERK-B START-TASK
CLERK-A JOIN  CLERK-B JOIN  STOCK ?  \ 8
```

Without the scope, a sale that throws between `GET` and `RELEASE` keeps the mutex for good, and the next task that asks for it waits for ever. When no other task is left that could give it back, `GET` throws -261 rather than wait, and says what each task is waiting for:

```forth
: CARELESS-SALE ( -- )  STOCK-LOCK GET  1 0 / SELL  STOCK-LOCK RELEASE ;
' CARELESS-SALE CLERK-A START-TASK  CLERK-A ' JOIN CATCH .  \ -10
STOCK-LOCK GET  \ GET: No task can run: operator waits for a mutex.
```

Some state belongs to each task rather than to all of them, such as the customer that a clerk is serving. A user variable has a copy in each task, as `BASE` does, so each task has a number base of its own. `+USER` makes one of so many address units, and `$USER` makes one for a string, which is given back when its task ends, so it leaves nothing allocated. `HIS` leaves the address of another task's copy:

```forth
$USER CUSTOMER
1 CELLS +USER SERVED
: SERVE-CUSTOMER ( addr u -- )  CUSTOMER $!  20 MS  1 SERVED +!  ." Served " CUSTOMER $@ TYPE SPACE ;
S" Ada" 2 ' SERVE-CUSTOMER CLERK-A START-TASK-WITH  S" Grace" 2 ' SERVE-CUSTOMER CLERK-B START-TASK-WITH
CLERK-A JOIN  CLERK-B JOIN  \ Served Ada Served Grace
CLERK-A SERVED HIS ?  SERVED ?  \ 1 0
```

With a `VARIABLE` for the customer, Grace's clerk would have written over Ada's name during the wait, and both would have served Grace. `STOP` and `AWAKEN` are the plainest way for one task to wait for another, since `STOP` waits until another task gives `AWAKEN` its address, but a channel carries the news along with the wake-up, so it's usually the better way.

## Groups

`TASK-GROUP-EXECUTE` runs a word, and then waits for every task that the word started, and every task that those started in turn, so that none of them outlives it. Here three tasks each wait a tenth of a second, at the same time, and the group returns once they all have:

```forth
: SLOW-HELLO ( -- )  100 MS ." Hello " ;
: GREETINGS ( -- )  3 0 DO  ['] SLOW-HELLO EXECUTE-TASK FREE-LATER DROP  LOOP ;
: ALL-GREETINGS ( -- )  [: ['] GREETINGS TASK-GROUP-EXECUTE ;] SCOPE-EXECUTE ;
ALL-GREETINGS  \ Hello Hello Hello
```

`FREE-LATER` gives each task's memory back when the scope around it ends, which is after the group has waited for the tasks, so the memory is free by then. Tasks that other tasks start while the group runs don't belong to it.

If one of the group's tasks throws an exception that it doesn't catch, the group cancels the others, and the word too if it's still running, waits for them all to finish, and throws that exception. So the first thing that went wrong is what comes out, here the -10 of `DECODE`'s division by zero:

```forth
TASK DOWNLOADER  DOWNLOADER CONSTRUCT
TASK DECODER  DECODER CONSTRUCT
: DOWNLOAD ( -- )  BEGIN  50 MS  AGAIN ;
: DECODE ( -- )  10 MS  1 0 / DROP ;
: BOTH ( -- )  ['] DOWNLOAD DOWNLOADER START-TASK  ['] DECODE DECODER START-TASK ;
' BOTH ' TASK-GROUP-EXECUTE CATCH NIP .  \ -10
DOWNLOADER TASK-STATE TASK-CANCELLED = .  \ -1
```

If the word throws instead, the group cancels its tasks and waits for them in the same way, and then throws the word's exception. A task that fails after the first exception, with something other than being cancelled, is printed as a warning, as `SCOPE-EXECUTE` prints a release that fails after an earlier error.

## When a task fails

A task whose word throws an exception that it doesn't catch stops, and keeps the exception. `JOIN` throws it, so whatever waits for the task deals with it as it would with any other exception:

```forth
' DECODE HELPER START-TASK
HELPER ' JOIN CATCH NIP .  \ -10
```

A group joins its tasks for you, as above. When nothing joins a task that fails, Ian's Forth prints the exception straight away, with the task's name, and a program run from a file then leaves with exit status 1, unless it leaves with its own status through `(BYE)`.

## Cancelling a task

`KILL` cancels a task, and waits for it to finish. The task throws -299 at its next wait, such as `MS`, `RECEIVE` or `PAUSE`, so its `CATCH`es and its scope run as they would for any other exception:

```forth
TASK WATCHER  WATCHER CONSTRUCT
: STOPPED ( x -- )  DROP ." Stopped watching" ;
: WATCH-FOREVER ( -- )  0 ['] STOPPED EXECUTE-LATER DROP  BEGIN  100 MS  AGAIN ;
' WATCH-FOREVER WATCHER START-TASK
PAUSE  WATCHER KILL  \ Stopped watching
```

The exception lands once, so a task that catches -299 and carries on keeps running. `TIMEOUT-EXECUTE` stops a word with -292 when its time is up, and Ctrl+C throws -28, as the other signals that ask a program to stop do, so you can tell a cancel, a time limit and an interruption apart. A `CATCH` that catches everything should throw all three again, as this one does, so that the task stops when something outside it wants it to, as [Cancelling and deadlines](Concurrency.md#cancelling-and-deadlines) explains:

```forth
: STOPPING? ( n -- flag )  DUP -299 =  OVER -292 = OR  SWAP -28 = OR ;
: TRY ( xt -- )  CATCH  DUP STOPPING? IF  THROW  THEN  ?DUP IF  ." Failed with " .  THEN ;
' DECODE TRY  \ Failed with -10
```

Inside a group, each of the three cancels the group's tasks, which the group waits for before it throws.

## Keeping time

`MS` waits for some milliseconds, which is all a task needs to do something now and then. A loop that does some work and then waits drifts, though, since each time round takes as long as the work as well as the wait. `TICKER` makes a channel that the clock sends the time down every so many milliseconds, counted from when it was made, so a task that receives from it keeps to the beat however long its work takes. `TICKER-EXECUTE` hands a ticker to a word and gives it back when the word ends:

```forth
: BEEPS ( ticker -- )  3 0 DO  DUP RECEIVE 2DROP  ." Beep "  LOOP  DROP ;
100 ' BEEPS TICKER-EXECUTE  \ Beep Beep Beep
```

A ticker holds one tick. When the task is still busy as the next one comes, the ticker drops it, as Go's `time.Ticker` does, so a slow task gets the tick that's waiting straight away and then carries on with the beat, rather than working through a backlog. A ticker is a channel, so `WAIT-CHANNELS` can wait for the next tick and for work from other tasks at the same time.

`ALARM` makes a channel that the clock sends the time down once, after some milliseconds, and then closes. With `WAIT-CHANNELS`, it gives a task a deadline across many waits, where the limit that `WAIT-CHANNELS` takes starts again at each one. Here a task takes orders until the alarm rings, and lists the alarm first so that it closes on time even while orders keep coming:

```forth
4 CHANNEL VALUE ORDERS
: TAKE-ORDERS ( alarm -- )
    BEGIN  DUP ORDERS 2 -1 WAIT-CHANNELS  ORDERS =  WHILE  ORDERS RECEIVE DROP  ." Order " .  REPEAT
    DROP  ." Closed" ;
1 ORDERS SEND  2 ORDERS SEND
100 ' TAKE-ORDERS ALARM-EXECUTE  \ Order 1 Order 2 Closed
ORDERS FREE THROW
```

`TIMEOUT-EXECUTE` limits a word instead, and limits nest: when one runs inside another, whichever runs out first stops the word, so a word can't stretch the time that its caller gave it:

```forth
: NAP ( -- )  1000 MS ;
: LONG-NAP ( -- )  5000 ['] NAP TIMEOUT-EXECUTE ;
50 ' LONG-NAP ' TIMEOUT-EXECUTE CATCH NIP NIP .  \ -292
```

Around a group, a limit that runs out cancels the group's tasks, and the group waits for them before it throws -292, as it does for any other exception. A task only stops at a wait, though, so a group's task that computes without ever waiting, not even with `PAUSE`, keeps the group waiting, and the limit with it, until it does. A task started inside `TIMEOUT-EXECUTE` but outside any group isn't limited at all, since it belongs to the program rather than to the word.

A word that waits for an hour takes an hour to test, and one that prints the time prints something different each time. `FAKE-CLOCK-EXECUTE` runs a word on a clock of its own, which jumps ahead whenever the word and its tasks are all waiting, as the [Testing guide](Testing.md#testing-with-time) shows.

## When the program ends

When a program's file ends, Ian's Forth waits for its tasks to finish before it leaves, so a task that never finishes, such as a server, keeps the program running. If every task left is stuck for good, such as a worker waiting on a channel that nothing will close, Ian's Forth says what each one is waiting for and leaves with exit status 1. Save this as `stuck.fth`:

```forth stuck.fth
1 CHANNEL VALUE JOBS
TASK WORKER  WORKER CONSTRUCT
TASK WATCHER  WATCHER CONSTRUCT
: WORK ( -- )  BEGIN  JOBS RECEIVE  WHILE  .  REPEAT  DROP ;
' WORK WORKER START-TASK
' STOP WATCHER START-TASK
```

Nothing sends to `JOBS` or closes it, and nothing wakes `WATCHER` with `AWAKEN`:

```console
$ ians-forth stuck.fth; echo $?
No task can run: WORKER waits to receive, WATCHER waits for awaken.
1
```

If the file stops with an exception instead, the tasks are cancelled, and Ian's Forth waits for their `CATCH`es and scopes before it leaves. `BYE` leaves straight away, from any task: the main task's scopes run and open files are saved, but the other tasks stop where they are, without their `CATCH`es or scopes.

## Ctrl+C and other signals stop a program cleanly

Ctrl+C asks a program to stop, and so does SIGTERM, which `kill`, docker and systemd send, and SIGHUP, which a terminal sends when it closes. Each of them throws exception -28 in the main task, at its next loop or wait, so the program stops as it does for any exception that nothing catches: its tasks are cancelled, their `CATCH`es and scopes run, and then the main task's scopes run. Being asked to stop isn't an error, so nothing is printed. Once the cleanup is done, the program ends as killed by the signal, as other programs do, so the shell shows exit status 130, 143 or 129, which is 128 plus the signal's number, and a shell loop that runs it stops at Ctrl+C.

So if your program gives back what it holds with scopes, it needs nothing more. Save this as `serve.fth`:

```forth serve.fth
: CLOSED ( x -- )  DROP ." Port closed" CR ;
: SERVE ( -- )  0 ['] CLOSED EXECUTE-LATER DROP  BEGIN  100 MS  AGAIN ;
SERVE
```

`kill` sends it SIGTERM, and it closes the port before it ends:

```console
$ ians-forth serve.fth & sleep 1; kill $!; wait $! 2>/dev/null; echo $?
Port closed
143
```

The `2>/dev/null` keeps `sh` from printing Terminated, which it says of a program that a signal ended.

A second signal stops the program at once, whether it comes before the first has landed or while the program is stopping, and the scopes that haven't run yet don't run. So pressing Ctrl+C twice stops a program that's stuck, in a long C function or in a slow cleanup.

When your program should stop in a way of its own, such as a server that finishes the requests it has started, take the signals on a channel instead. While a channel from `SIGNALS` is open, each signal comes down it as its number, 2, 15 or 1, and nothing is thrown. `SIGNALS-EXECUTE` makes one for a word, and gives it back when the word ends. The word then stops in order: it stops taking new work, cancels its tasks or tells them to finish, and waits for them, with a time limit in case one is stuck. If they finish, it returns, so the scopes run and the output is flushed as the program ends, and if they don't, `(BYE)` leaves without them. Save this as `worker.fth`:

```forth worker.fth
TASK WORKER  WORKER CONSTRUCT
: TIDIED ( x -- )  DROP ." Worker tidied up" CR ;
: WORK ( -- )  0 ['] TIDIED EXECUTE-LATER DROP  BEGIN  100 MS  AGAIN ;
: STOP-WORKER ( -- )  WORKER KILL ;
: SHUT-DOWN ( signals -- )
    RECEIVE DROP  ." Stopping after signal " . CR
    5000 ['] STOP-WORKER ['] TIMEOUT-EXECUTE CATCH IF  2DROP  ." The worker is stuck" CR  1 (BYE)  THEN ;
' WORK WORKER START-TASK
' SHUT-DOWN SIGNALS-EXECUTE
```

The signal doesn't throw, so the program carries on after `SIGNALS-EXECUTE` and leaves with exit status 0:

```console
$ ians-forth worker.fth & sleep 1; kill $!; wait $!; echo $?
Stopping after signal 15
Worker tidied up
0
```

A task that waits for other work too, as a server waits for connections, waits for the signal beside it with `WAIT-CHANNELS`. The [weather station](https://github.com/IanWold/Forth/tree/main/Examples/weather) does this, and its `WATCH` takes the channel it stops on rather than calling `SIGNALS` itself, so its tests give it a `CHANNEL` and a task that sends 15 down it, and check how it stops without sending a real signal.

Some cleanups can't run, however a program is written, such as after SIGKILL or a power cut, and [Design](Design.md#stopping-in-order) lists them.

## A pool of workers

A pool runs a word for each of many jobs, in a few tasks at once, so that a program can fetch pages or resize pictures four at a time rather than one at a time or all at once. The one we'll build runs xt, which takes ( n -- ), for each n from 1 to u, in `limit` workers:

```forth
: WORKER ( jobs xt -- )
    {: jobs xt :}
    BEGIN  jobs RECEIVE  WHILE  xt EXECUTE  REPEAT DROP ;

: HIRE ( jobs xt tasks limit -- )
    {: jobs xt tasks limit :}
    limit 0 ?DO
        tasks I /TASK * +  DUP CONSTRUCT  >R
        jobs xt  2 ['] WORKER  R> START-TASK-WITH
    LOOP ;

: FEED ( u jobs -- )
    {: u jobs :}
    u 1+ 1 ?DO  I jobs SEND  LOOP
    jobs CLOSE-CHANNEL ;

: STAFF ( u limit xt tasks jobs -- )
    {: u limit xt tasks jobs :}
    jobs xt tasks limit HIRE
    u jobs FEED ;

: POOL ( u limit xt -- )
    OVER /TASK *  [: 0 [: ['] STAFF TASK-GROUP-EXECUTE ;] CHANNEL-EXECUTE ;] ALLOCATE-EXECUTE ;
```

`POOL` reserves memory for the workers with `ALLOCATE-EXECUTE` and makes the channel of jobs with `CHANNEL-EXECUTE`, so both are given back when it ends. Inside them, the group starts the workers, each with the channel and xt on its stack, and `FEED` sends the jobs down the channel and closes it. Each worker takes jobs until the channel is empty and closed, and the group waits for them all, so by the time the memory is given back the workers have finished:

```forth
: SQUARE ( n -- )  DUP * . ;
10 3 ' SQUARE POOL  \ 1 4 9 16 25 36 49 64 81 100
```

The workers take turns, so ten jobs that each wait a tenth of a second take about four tenths of a second in three workers, rather than a whole second one at a time.

When a job throws an exception, its worker fails, so the group cancels the other workers and `FEED`, and `POOL` throws the exception. Here the job for 4 fails while the jobs for 2 and 3 are still waiting, so they're cancelled before they print:

```forth
: PICKY ( n -- )  DUP 4 = IF  ." Four is broken "  4 THROW  THEN  20 MS . ;
: SQUARE-ALL ( -- )  10 3 ['] PICKY POOL ;
' SQUARE-ALL CATCH .  \ 1 Four is broken 4
```

To carry on past a failure instead, catch it in the job's word and count it. Tasks take turns, so the workers can add to one variable without getting in each other's way:

```forth
VARIABLE FAILURES
: COUNTED ( n -- )  ['] PICKY CATCH IF  DROP 1 FAILURES +!  THEN ;
0 FAILURES !  10 3 ' COUNTED POOL  FAILURES ?  \ 1 Four is broken 2 3 5 6 7 8 9 10 1
```

## How many tasks

Each task is a thread of the operating system that waits for its turn, so you can run thousands of tasks at once, but not tens of thousands. [Design Principles](Design.md#tasks-take-turns) has the numbers, and what happens past them.
