using System.Diagnostics;

namespace Forth;

internal static partial class Words {
    private static WordSet TaskWords() => new("Tasks") {
        ["TASK", """
            ( "name" -- )

            Makes a task, which runs a word taking turns with the rest of your program.
            The task's name leaves its address, which the other task words use.

                TASK GREETER
                GREETER CONSTRUCT
                : GREET ( -- )  ." Hello from a task" ;
                ' GREET GREETER START-TASK
                PAUSE  \ Hello from a task

            Each task runs until it uses PAUSE, or a word that waits such as MS or KEY, and then the next one gets a turn.
            At the prompt, tasks get their turns while Ian's Forth waits for you to type.

            TASK isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: CONSTRUCT, START-TASK, PAUSE, /TASK
            """
        ] =
            Defining((state, name) => {
                var address = state.Memory.Here;

                if (!state.Memory.TryAllot(State.UserSize)) {
                    return new Error(Errors.DictionaryOverflow, "Not enough memory.");
                }

                state.Scheduler.Name(address, name);
                state.Define(name, new Created(address) { Source = $"TASK {name}" });

                return Result.Ok;
            }),

        ["/TASK", """
            ( -- n )

            Leaves the number of address units that a task takes up in memory.
            TASK sets aside this much for each task, and you can use it to make several tasks at once:

                CREATE WORKERS  3 /TASK * ALLOT
                : WORKER ( n -- addr )  /TASK * WORKERS + ;
                1 WORKER CONSTRUCT
                : HELLO ( -- )  ." Hello from worker 1" ;
                ' HELLO 1 WORKER START-TASK
                PAUSE  \ Hello from worker 1

            A task made this way has no name of its own, as one from TASK has, so each time it starts, it takes the name of the word it runs, as one from EXECUTE-TASK does, and errors and log lines name it HELLO.

            /TASK isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: TASK, CONSTRUCT
            """
        ] =
            Constant(State.UserSize),

        ["CONSTRUCT", """
            ( a-addr -- )

            Gets a task ready, so that START-TASK can start it.
            Use it once for each task, after making the task with TASK:

                TASK HELPER
                HELPER CONSTRUCT
                HELPER BASE HIS @ .  \ 10

            Each task has its own stacks, its own BASE, PAD and pictured numeric output, and its own copy of each user variable made with +USER.
            CONSTRUCT sets BASE to 10 and the user variables to 0.
            Each time the task's word finishes, its stacks, PAD, pictured numeric output and short-lived strings are given back, and its BASE and user variables stay as they are.

            It throws exception -24 if the task is already constructed.
            A task in memory from ALLOCATE is forgotten when FREE gives the memory back, so the same memory can be constructed again once ALLOCATE hands it out.

            CONSTRUCT isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: TASK, START-TASK, +USER, HIS
            """
        ] =
            Cells(State.UserSize, (state, address) =>
                state.Scheduler.Construct(address) ? Result.Ok : Errors.Argument("The task is already constructed.")),

        ["OPERATOR", """
            ( -- a-addr )

            Leaves the address of the main task, which runs the prompt, or the program that Ian's Forth was started with.
            Another task can use it to wake the main task with AWAKEN, or to reach the main task's user variables with HIS:

                TASK WORKER  WORKER CONSTRUCT
                : WORK ( -- )  ." Working " OPERATOR AWAKEN ;
                ' WORK WORKER START-TASK
                STOP ." Done"  \ Working Done

            OPERATOR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: AWAKEN, STOP, HIS, TASK, UP@
            """
        ] =
            Constant(State.UserArea),

        ["UP@", """
            ( -- a-addr )

            Leaves the address of the running task, which is what the task's name leaves, or OPERATOR in the main task.

                UP@ OPERATOR = .  \ -1
                TASK HELPER  HELPER CONSTRUCT
                : WHO ( -- )  UP@ HELPER = . ;
                ' WHO HELPER START-TASK
                HELPER JOIN  \ -1

            A word that several tasks run can use it to tell them apart, or to reach the running task's own user variables with HIS.

            UP@ is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            Its name is short for user pointer fetch, since a task's address is where its user variables start.

            See also: OPERATOR, HIS, TASK-STATE, KILL
            """
        ] =
            new(state => {
                state.Stack.Push(state.Job.Address);
                return Result.Ok;
            }),

        ["START-TASK", """
            ( xt a-addr -- )

            Starts a task running a word.
            The task gets its first turn when the running task next uses PAUSE or waits, and it stops when the word finishes:

                TASK COUNTING  COUNTING CONSTRUCT
                : TO-THREE ( -- )  4 1 DO I . PAUSE LOOP ;
                ' TO-THREE COUNTING START-TASK
                PAUSE  \ 1
                PAUSE PAUSE PAUSE  \ 2 3

            The task starts with empty stacks.
            JOIN waits for the word to finish, and once it has, START-TASK can start the task again.

            If there's an exception in the word that it doesn't catch, the task stops and keeps the exception, which JOIN throws.
            Ian's Forth prints it straight away too, unless JOIN or KILL is already waiting for the task.
            A program run from a file whose tasks failed without anything joining them leaves with exit status 1, unless it leaves with (BYE).

            When the program's file ends, Ian's Forth waits for every task to finish before it leaves, so a task that never finishes, such as a server, keeps the program running.
            If the file stops with an exception instead, the tasks are cancelled as KILL cancels them, and Ian's Forth waits for their CATCHes and scopes before it leaves.
            BYE leaves straight away, in any task.

            It throws exception -24 if the task isn't constructed, or if it's still running, so JOIN it before starting it again, and -59 if the operating system won't make another thread.

            START-TASK isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.
            Gforth and VFX call it INITIATE, and SwiftForth's ACTIVATE starts a task running the rest of the definition it's in, rather than a word's xt.

            See also: TASK, CONSTRUCT, JOIN, KILL, TASK-STATE, PAUSE, START-TASK-WITH, EXECUTE-TASK, TASK-GROUP-EXECUTE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var address = state.Stack.Pop();

                return state.TryGetWord(state.Stack.Pop(), out var word) ? state.Scheduler.Start(address, word) : Errors.Token();
            }),

        ["START-TASK-WITH", """
            ( x1 ... xn n xt a-addr -- )

            Starts a task running a word, as START-TASK does, with the n values x1 to xn on the task's stack, xn on top.

                TASK ADDER  ADDER CONSTRUCT
                : ADD-UP ( n1 n2 -- )  ." The sum is " + . ;
                2 3  2 ' ADD-UP ADDER START-TASK-WITH
                ADDER JOIN  \ The sum is 5

            The values move from the running task's stack to the new task's, so the word can take what it needs as any word does, rather than through VALUEs or variables that every task shares.

            It throws exception -24 if n is negative, and the exceptions that START-TASK throws.

            START-TASK-WITH isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's PASS hands values to a task in the same way, for a task that runs the rest of the definition that PASS is in.

            See also: START-TASK, EXECUTE-TASK, JOIN
            """
        ] =
            new(state => {
                var stack = state.Stack;

                if (stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var address = stack.Pop();
                var xt = stack.Pop();
                var count = stack.Pop();

                if (count < 0) {
                    return Errors.Argument("The number of values can't be negative.");
                }

                if (stack.Count < count) {
                    return Errors.Underflow((int)Math.Min(count + 3, int.MaxValue));
                }

                if (!state.TryGetWord(xt, out var word)) {
                    return Errors.Token();
                }

                var values = new long[count];

                for (var i = values.Length - 1; i >= 0; i--) {
                    values[i] = stack.Pop();
                }

                return state.Scheduler.Start(address, word, values);
            }),

        ["EXECUTE-TASK", """
            ( xt -- a-addr )

            Makes a new task in memory that it reserves as ALLOCATE does, and starts it running the word with the execution token xt.
            It leaves the task's address, for JOIN, KILL and TASK-STATE:

                : HELLO ( -- )  ." Hello from a task" ;
                ' HELLO EXECUTE-TASK
                DUP JOIN  \ Hello from a task
                FREE THROW

            Use it when a program decides as it runs how many tasks it needs, where TASK names a fixed number of them when it's compiled.
            The task is named after the word it runs, so an error or a stuck task says HELLO.
            Its word starts with empty stacks, so it takes its work from a channel, or START-TASK-WITH can start a task that CONSTRUCT made with values on its stack.
            FREE gives -60 while the task is still running, so JOIN it first, or start it inside TASK-GROUP-EXECUTE, which waits for it.

            It throws exception -59 if it can't reserve the memory, or if the operating system won't make another thread.

            EXECUTE-TASK is in Gforth's unix/pthread.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's Cilk library also has SPAWN, which runs a word in a worker task.

            See also: START-TASK, TASK-GROUP-EXECUTE, JOIN, FREE, START-TASK-WITH
            """,
            Lifetime.Caller("The task's memory", "FREE")
        ] =
            Resolving((state, word) => {
                if (!state.Memory.TryHand(State.UserSize, out var address)) {
                    return Errors.Thrown(-59);
                }

                if (word.Name.Length > 0) {
                    state.Scheduler.Name(address, word.Name);
                }

                state.Scheduler.Construct(address);

                if (state.Scheduler.Start(address, word) is Error error) {
                    state.Scheduler.ForgetBlock(address);
                    state.Memory.TryFree(address);

                    return error;
                }

                state.Stack.Push(address);

                return Result.Ok;
            }),

        ["JOIN", """
            ( a-addr -- )

            Waits until a task's word has finished, and throws the task's exception if the word threw one that it didn't catch.

                TASK WORKER  WORKER CONSTRUCT
                : WORK ( -- )  ." working " PAUSE ." done" ;
                ' WORK WORKER START-TASK
                WORKER JOIN  \ working done

            The task keeps its exception until it's started again, so CATCH can deal with it:

                : BROKEN ( -- )  1 0 / DROP ;
                ' BROKEN WORKER START-TASK
                WORKER ' JOIN CATCH .  \ -10

            JOIN returns straight away for a task that has finished, that KILL cancelled, or that was never started.
            For a task that was started again, it waits for the word that's running, and throws only that word's exception.

            It throws -24 if a-addr isn't a task made by CONSTRUCT, or if it's the running task or OPERATOR, which would never finish.

            JOIN is in Gforth's unix/pthread.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: KILL, START-TASK, TASK-STATE, CATCH
            """,
            Waiting.Always
        ] =
            Take((state, address) => state.Scheduler.Join(address, kill: false)),

        ["KILL", """
            ( a-addr -- )

            Cancels a task, and waits for it to finish.
            The task throws exception -299 at its next wait, such as PAUSE, MS or RECEIVE, or at STOP-POINT, so its CATCHes and its scope run:

                TASK TIDY  TIDY CONSTRUCT
                : DROPPED ( x -- )  DROP ." tidied up" ;
                : FOREVER ( -- )  0 ['] DROPPED EXECUTE-LATER DROP  BEGIN PAUSE AGAIN ;
                ' FOREVER TIDY START-TASK
                PAUSE TIDY KILL  \ tidied up

            Then KILL waits for the task as JOIN does, and throws the task's exception if it finished with one other than -299.
            A task that catches -299 carries on, and KILL goes on waiting for it, so a CATCH that catches everything should throw -299 again.

            The exception lands once, at the first wait after KILL, or before the word starts if the task hasn't had a turn yet.
            While a C function declared BLOCKING runs, it can't be stopped, so the exception lands when the function returns, or at a STOP-POINT in a callback that the function calls.
            KILL in the running task throws -299 straight away.

            It throws -24 if a-addr isn't a task made by CONSTRUCT, or if it's OPERATOR.

            KILL is in Gforth's unix/pthread.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JOIN, START-TASK, TASK-STATE, SCOPE-EXECUTE, CATCH
            """,
            Waiting.Always
        ] =
            Take((state, address) => state.Scheduler.Join(address, kill: true)),

        ["TASK-GROUP-EXECUTE", """
            ( i*x xt -- j*x )

            Runs the word with the execution token xt, and then waits for every task that started while it ran, so that none of them outlives it.

                TASK FIRST  FIRST CONSTRUCT
                TASK SECOND  SECOND CONSTRUCT
                : SAY ( n -- )  PAUSE . ;
                : BOTH ( -- )  1 1 ['] SAY FIRST START-TASK-WITH  2 1 ['] SAY SECOND START-TASK-WITH ;
                ' BOTH TASK-GROUP-EXECUTE  \ 1 2

            The group's tasks are the ones that xt starts, with START-TASK, START-TASK-WITH or EXECUTE-TASK, and the ones that they start in turn, all the way down.
            Tasks that other tasks start while xt runs don't belong to it.

            If one of the group's tasks throws an exception that it doesn't catch, TASK-GROUP-EXECUTE cancels the other tasks as KILL does, and xt too if it's still running, waits for them all to finish, and throws that exception:

                : FOREVER ( -- )  BEGIN PAUSE AGAIN ;
                : BROKEN ( -- )  1 0 / DROP ;
                : RISKY ( -- )  ['] FOREVER FIRST START-TASK  ['] BROKEN SECOND START-TASK ;
                ' RISKY ' TASK-GROUP-EXECUTE CATCH NIP .  \ -10

            If xt throws instead, the tasks are cancelled and waited for in the same way, and TASK-GROUP-EXECUTE throws xt's exception.
            Either way the first exception is the one that comes out, and a task that fails after it with an exception other than -299 is printed as a warning.

            The group's exceptions belong to it, so a task's exception isn't printed when it happens, and only the one that TASK-GROUP-EXECUTE throws can change the exit status, if nothing catches it.
            A group waits for its cancelled tasks even when a TIMEOUT-EXECUTE around it has run out, so that their CATCHes and scopes run, although Ctrl+C or KILL stops that wait.

            TASK-GROUP-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EXECUTE-TASK, START-TASK, JOIN, KILL, SCOPE-EXECUTE
            """,
            Waiting.When("It waits once xt has finished, until the tasks have.")
        ] =
            Resolving((state, word) => state.Scheduler.Group(word)),

        ["TASK-STATE", """
            ( a-addr -- n )

            Leaves a number for what a task is doing: TASK-MADE, TASK-RUNNING, TASK-WAITING, TASK-ENDED, TASK-FAILED or TASK-CANCELLED.

                TASK HELPER  HELPER CONSTRUCT
                HELPER TASK-STATE TASK-MADE = .  \ -1
                ' STOP HELPER START-TASK  PAUSE
                HELPER TASK-STATE TASK-WAITING = .  \ -1
                HELPER AWAKEN  HELPER JOIN
                HELPER TASK-STATE TASK-ENDED = .  \ -1

            CONSTRUCT makes a task TASK-MADE, and START-TASK makes it TASK-RUNNING.
            It's TASK-WAITING while it waits for something other than its turn, such as MS, RECEIVE, STOP, GET, JOIN or a program, and TASK-RUNNING again when the wait is over.
            When its word finishes, it's TASK-ENDED, or TASK-FAILED if the word threw an exception it didn't catch, or TASK-CANCELLED if KILL or MARKER cancelled it, and START-TASK can start it again from any of these.
            The running task is always TASK-RUNNING, and so is a task that used PAUSE, since it only waits for its turn.

            TASK-STATE doesn't deal with a failed task's exception, so use JOIN to throw it.
            It throws exception -24 if a-addr isn't a task made by CONSTRUCT.

            TASK-STATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: JOIN, KILL, START-TASK, TASK-MADE, TASK-RUNNING, TASK-WAITING, TASK-ENDED, TASK-FAILED, TASK-CANCELLED
            """
        ] =
            Take((state, address) => {
                if (!state.Scheduler.TryGet(address, out var job)) {
                    return Errors.Argument("Requires a task made by CONSTRUCT.");
                }

                state.Stack.Push((long)state.Scheduler.StateOf(job));

                return Result.Ok;
            }),

        ["TASK-MADE", """
            ( -- n )

            Leaves the number that TASK-STATE gives for a task that CONSTRUCT has made and START-TASK hasn't started, which is 1.

                TASK SPARE  SPARE CONSTRUCT
                SPARE TASK-STATE TASK-MADE = .  \ -1

            TASK-MADE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TASK-STATE, CONSTRUCT
            """
        ] =
            Constant((long)TaskState.Made),

        ["TASK-RUNNING", """
            ( -- n )

            Leaves the number that TASK-STATE gives for a task that's running, or that's ready to run when it gets its turn, which is 2.

                UP@ TASK-STATE TASK-RUNNING = .  \ -1

            TASK-RUNNING isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TASK-STATE, START-TASK, PAUSE
            """
        ] =
            Constant((long)TaskState.Running),

        ["TASK-WAITING", """
            ( -- n )

            Leaves the number that TASK-STATE gives for a task that's waiting for something other than its turn, such as MS, RECEIVE or STOP, which is 3.

                TASK SLEEPER  SLEEPER CONSTRUCT
                ' STOP SLEEPER START-TASK  PAUSE
                SLEEPER TASK-STATE TASK-WAITING = .  \ -1
                SLEEPER KILL

            TASK-WAITING isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TASK-STATE, STOP, MS, RECEIVE
            """
        ] =
            Constant((long)TaskState.Waiting),

        ["TASK-ENDED", """
            ( -- n )

            Leaves the number that TASK-STATE gives for a task whose word has finished without an exception, which is 4.

                TASK QUICK  QUICK CONSTRUCT
                : NOTHING ( -- ) ;
                ' NOTHING QUICK START-TASK  QUICK JOIN
                QUICK TASK-STATE TASK-ENDED = .  \ -1

            TASK-ENDED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TASK-STATE, JOIN
            """
        ] =
            Constant((long)TaskState.Ended),

        ["TASK-FAILED", """
            ( -- n )

            Leaves the number that TASK-STATE gives for a task whose word threw an exception that it didn't catch, which is 5.

                TASK BROKEN  BROKEN CONSTRUCT
                : DIVIDE ( -- )  1 0 / DROP ;
                ' DIVIDE BROKEN START-TASK  BROKEN ' JOIN CATCH .  \ -10
                BROKEN TASK-STATE TASK-FAILED = .  \ -1

            JOIN throws the exception, so use it rather than TASK-STATE to deal with a failure.

            TASK-FAILED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TASK-STATE, JOIN
            """
        ] =
            Constant((long)TaskState.Failed),

        ["TASK-CANCELLED", """
            ( -- n )

            Leaves the number that TASK-STATE gives for a task that KILL or MARKER cancelled, which is 6.

                TASK SLEEPER  SLEEPER CONSTRUCT
                ' STOP SLEEPER START-TASK  PAUSE  SLEEPER KILL
                SLEEPER TASK-STATE TASK-CANCELLED = .  \ -1

            A task that caught the exception -299 and finished normally is TASK-ENDED instead.

            TASK-CANCELLED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TASK-STATE, KILL
            """
        ] =
            Constant((long)TaskState.Cancelled),

        [".TASKS", """
            ( -- )

            Lists the tasks, with what each one is doing, and what it waits for if it's waiting.

                1 CHANNEL VALUE ORDERS
                TASK COOK  COOK CONSTRUCT
                : COOKING ( -- )  BEGIN ORDERS RECEIVE WHILE DROP REPEAT DROP ;
                ' COOKING COOK START-TASK  PAUSE
                TASK OVEN  OVEN CONSTRUCT
                : BAKING ( -- )  60000 MS ;
                ' BAKING OVEN START-TASK  PAUSE
                .TASKS
                \ OPERATOR  running
                \ COOK      waiting  waits to receive
                \ OVEN      waiting  waits in MS, 60 s left
                COOK KILL  OVEN KILL

            The main task, OPERATOR, comes first, and then the others in the order that CONSTRUCT made them.
            Each one's state is what TASK-STATE leaves for it: made, running, waiting, ended, failed or cancelled.
            A task that's waiting says what for, as Ian's Forth does when no task can run.
            A task that used PAUSE is running, since it only waits for its turn.

            Use it at the prompt, or where BREAK: or ians-forth --debug stopped a program, to see what each task is doing.

            .TASKS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TASK-STATE, BREAK:, JOIN, KILL
            """
        ] =
            new(state => {
                var scheduler = state.Scheduler;
                var jobs = scheduler.Jobs.ToList();
                var width = jobs.Max(job => job.Name.Length);

                state.Output.EndLine();

                foreach (var job in jobs) {
                    var now = scheduler.StateOf(job);
                    var waits = now == TaskState.Waiting ? job.Waits ?? (job.Wait == Wait.Sleep ? $"waits in MS, {Left(job)} left" : "") : "";
                    var named = now switch {
                        TaskState.Made => "made",
                        TaskState.Running => "running",
                        TaskState.Waiting => "waiting",
                        TaskState.Ended => "ended",
                        TaskState.Failed => "failed",
                        _ => "cancelled",
                    };

                    state.Output.WriteLine($"{job.Name.PadRight(width)}  {named}  {waits}".TrimEnd());
                }

                return Result.Ok;

                static string Left(Job job) {
                    var left = Stopwatch.GetElapsedTime(Clock.Now(job.Outside ? null : job.Clock), job.Until).TotalMilliseconds;

                    return left < 1000 ? $"{Math.Max(0, Math.Ceiling(left))} ms" : $"{Math.Ceiling(left / 1000)} s";
                }
            }),

        ["PAUSE", """
            ( -- )

            Gives the other tasks a turn, then carries on.

                TASK CLOCK  CLOCK CONSTRUCT
                : TICKS ( -- )  3 0 DO ." tick " PAUSE LOOP ;
                ' TICKS CLOCK START-TASK
                : TOCKS ( -- )  3 0 DO PAUSE ." tock " LOOP ;
                TOCKS PAUSE  \ tick tock tick tock tick tock

            Tasks only take turns when the running task lets them, so a task that runs for a long time should use PAUSE now and then.
            Every word that waits, such as MS, KEY, STOP, GET and RECEIVE, gives the other tasks a turn too, and its help says so.
            A word that reads a socket or a pipe also gives them a turn once its task has had the turn for 10 milliseconds, even when what it reads is already there.
            PAUSE checks for Ctrl+C, TIMEOUT-EXECUTE and KILL even when there's no other task, and STOP-POINT checks for them without giving a turn.

            PAUSE is in Gforth's unix/pthread.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: TASK, START-TASK, STOP, MS, STOP-POINT
            """,
            Waiting.Always
        ] =
            new(state => state.Scheduler.Pause()),

        ["STOP-POINT", """
            ( -- )

            Throws the exception that's waiting to stop the running task, and otherwise does nothing.
            That's -28 after Ctrl+C, SIGTERM or SIGHUP, -292 once the time of a TIMEOUT-EXECUTE around it is up, and -299 after KILL:

                : STEP ( -- )  STOP-POINT ." step " ;
                STEP  \ step
                : NO-TIME ( -- )  0 ['] STEP TIMEOUT-EXECUTE ;
                ' NO-TIME CATCH .  \ -292

            A loop checks for Ctrl+C and the time each time it goes round, and a word that waits checks for all three, but a callback that C calls over and over might do neither, and C only comes back to Forth when it's done.
            STOP-POINT in the callback throws there, so the callback gives back the value that ON-THROW declared, which can tell the library to stop, and the exception goes on when the C function returns.

            Unlike PAUSE, it doesn't give other tasks a turn, so it suits a callback of a C function that isn't BLOCKING, whose library might not allow a call from another task before the function returns.
            In a task other than OPERATOR, Ctrl+C gives OPERATOR the turn instead, as it does in a loop, since that's the task it stops.

            STOP-POINT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PAUSE, TIMEOUT-EXECUTE, KILL, ON-THROW, C-CALLBACK
            """
        ] =
            new(state => state.Scheduler.Stopped()),

        ["STOP", """
            ( -- )

            Stops the running task until another task wakes it with AWAKEN.

                TASK SLEEPER  SLEEPER CONSTRUCT
                : NAP ( -- )  ." Going to sleep" STOP ." Awake again" ;
                ' NAP SLEEPER START-TASK
                PAUSE  \ Going to sleep
                PAUSE
                SLEEPER AWAKEN PAUSE  \ Awake again

            If AWAKEN woke the task before it got to STOP, STOP doesn't stop it.
            It throws exception -261 if every other task is waiting too, so none of them could wake it.

            STOP is in Gforth's unix/pthread.fs, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: AWAKEN, PAUSE, START-TASK, OPERATOR
            """,
            Waiting.Always
        ] =
            new(state => state.Scheduler.Stop()),

        ["AWAKEN", """
            ( a-addr -- )

            Wakes a task that STOP stopped, so that it carries on at its next turn.

                TASK SLEEPER  SLEEPER CONSTRUCT
                : NAP ( -- )  STOP ." Awake again" ;
                ' NAP SLEEPER START-TASK
                PAUSE
                SLEEPER AWAKEN PAUSE  \ Awake again

            If the task isn't stopped, its next STOP won't stop it.
            To wake the main task, use OPERATOR AWAKEN.
            It throws exception -24 if the task isn't constructed.

            AWAKEN isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: STOP, PAUSE, START-TASK, OPERATOR
            """
        ] =
            Take((state, address) => state.Scheduler.Awaken(address)),

        ["+USER", """
            ( n "name" -- )

            Makes a user variable, which is a variable that each task has its own copy of.
            It sets aside n address units in every task, and the name leaves the address of the running task's copy.

                1 CELLS +USER TALLY
                5 TALLY !
                TASK HELPER  HELPER CONSTRUCT
                : BUMP ( -- )  1 TALLY +! TALLY @ . ;
                ' BUMP HELPER START-TASK
                PAUSE  \ 1
                TALLY @ .  \ 5

            BASE works the same way, so each task has its own number base.
            There's room for 255 cells of user variables, and +USER throws exception -8 if there isn't enough left.

            +USER isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: $USER, HIS, CATCH-RESTORES, CONSTRUCT, VARIABLE
            """
        ] =
            Defining((state, name) => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var size = state.Stack.Pop();
                var offset = state.UserUsed;

                if (size < 0 || size > State.UserSize - offset) {
                    return new Error(Errors.DictionaryOverflow, "Not enough room for another user variable.");
                }

                state.UserUsed += (int)size;
                state.Define(
                    name,
                    new Word(s => {
                        s.Stack.Push(s.Job.Address + offset);
                        return Result.Ok;
                    })
                    {
                        Source = $"{size} +USER {name}",
                        Effect = Effect.Push
                    }
                );

                return Result.Ok;
            }),

        ["$USER", """
            ( "name" -- )

            Makes a user variable for a string, which each task has its own copy of, and gives back the string's memory when the task ends.
            The name leaves the address of the running task's copy, which holds 0, an empty string, until $! or $+! keeps a string in it.

                $USER GREETING
                S" main" GREETING $!
                TASK HELPER  HELPER CONSTRUCT
                : HELLO ( -- )  S" helper" GREETING $!  GREETING $@ TYPE ;
                ' HELLO HELPER START-TASK
                PAUSE  \ helper
                GREETING $@ TYPE  \ main

            When the task's word ends, whether it returns, throws or is stopped by KILL, the string is given back as $FREE does and the variable holds 0 again, so a task that keeps a string there leaves nothing allocated.
            Another task can't read the string through HIS once its task has ended, since it's been given back.
            The main task's string is given back when the program ends.
            It takes one cell of the room for user variables that +USER explains, and throws exception -8 if there isn't enough left.

            $USER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: +USER, $!, $@, $FREE, HIS
            """
        ] =
            Defining((state, name) => {
                var offset = state.UserUsed;

                if (offset >= State.UserSize) {
                    return new Error(Errors.DictionaryOverflow, "Not enough room for another user variable.");
                }

                state.UserUsed++;
                state.UserStrings.Add(offset);
                state.Define(
                    name,
                    new Word(s => {
                        s.Stack.Push(s.Job.Address + offset);
                        return Result.Ok;
                    })
                    {
                        Source = $"$USER {name}",
                        Effect = Effect.Push
                    }
                );

                return Result.Ok;
            }),

        ["HIS", """
            ( a-addr1 a-addr2 -- a-addr3 )

            Leaves the address of another task's copy of a user variable.
            a-addr1 is the task, and a-addr2 is the address of the running task's copy, which the user variable's name leaves.

                TASK HELPER  HELPER CONSTRUCT
                16 HELPER BASE HIS !
                HELPER BASE HIS @ .  \ 16
                BASE @ .  \ 10

            It throws exception -24 if the task isn't constructed, or -9 if a-addr2 isn't BASE or a user variable.

            HIS isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: +USER, CONSTRUCT, BASE, OPERATOR
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var variable = state.Stack.Pop();
                var task = state.Stack.Pop();
                var offset = variable == State.Base ? 0 : variable - state.Job.Address;

                if (offset < 0 || offset >= state.UserUsed || offset == 0 && variable != State.Base) {
                    return Errors.Address();
                }

                if (task == state.Job.Address) {
                    state.Stack.Push(variable);
                    return Result.Ok;
                }

                if (!state.Scheduler.TryGet(task, out _)) {
                    return Errors.Argument("Requires a task made by CONSTRUCT.");
                }

                state.Stack.Push(task + offset);

                return Result.Ok;
            }),

        ["CATCH-RESTORES", """
            ( a-addr -- )

            Makes CATCH put back the user variable at a-addr when the word that CATCH runs throws, as it puts back the stack.

                1 CELLS +USER UNIT
                UNIT CATCH-RESTORES
                : FAHRENHEIT-THEN-FAIL ( -- )  1 UNIT !  7 THROW ;
                ' FAHRENHEIT-THEN-FAIL CATCH .  UNIT @ .  \ 7 0

            It's for a package that keeps something for each task, such as a setting or a count of what it has queued, so that a word that fails partway leaves it as it was.
            a-addr is the address that the variable's name leaves, and CATCH puts back the running task's copy, as it was when CATCH started.
            A word that returns keeps what it changed.
            A CATCH that was already running when the variable was registered doesn't put it back, since it didn't keep its value.
            A line at the prompt that fails puts it back as CATCH would, to what it was before the line.
            It throws exception -9 if a-addr isn't a user variable made by +USER.

            CATCH-RESTORES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CATCH, +USER, HIS
            """
        ] =
            Take((state, variable) => {
                var offset = variable - state.Job.Address;

                if (offset < 1 || offset >= state.UserUsed) {
                    return new Error(Errors.InvalidAddress, "Requires a user variable made by +USER.");
                }

                if (!state.CatchRestores.Contains((int)offset)) {
                    state.CatchRestores.Add((int)offset);
                }

                return Result.Ok;
            }),

        ["ATOMIC@", """
            ( a-addr -- x )

            Leaves the number stored at a-addr, the same as @.

                VARIABLE READY  -1 READY !
                READY ATOMIC@ .  \ -1

            Tasks in Ian's Forth only take turns when they let each other, so @ can't be interrupted halfway through anyway.
            ATOMIC@ is here for programs written for Forths whose tasks can run at the same time.

            ATOMIC@ isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: ATOMIC!, ATOMIC-XCHG, ATOMIC-CAS, @
            """
        ] =
            Fetching((state, address) => state.Memory[address]),

        ["ATOMIC!", """
            ( x a-addr -- )

            Stores x at a-addr, the same as !.

                VARIABLE READY
                -1 READY ATOMIC!
                READY @ .  \ -1

            Tasks in Ian's Forth only take turns when they let each other, so ! can't be interrupted halfway through anyway.
            ATOMIC! is here for programs written for Forths whose tasks can run at the same time.

            ATOMIC! isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: ATOMIC@, ATOMIC-XCHG, ATOMIC-CAS, !
            """
        ] =
            Address((state, address, value) => state.Memory[address] = value),

        ["ATOMIC-XCHG", """
            ( x1 a-addr -- x2 )

            Stores x1 at a-addr, and leaves x2, the number that was there before.

                VARIABLE SLOT  5 SLOT !
                7 SLOT ATOMIC-XCHG .  \ 5
                SLOT @ .  \ 7

            ATOMIC-XCHG isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: ATOMIC-CAS, ATOMIC@, ATOMIC!
            """
        ] =
            Address((state, address, value) => {
                state.Stack.Push(state.Memory[address]);
                state.Memory[address] = value;
            }),

        ["ATOMIC-CAS", """
            ( x1 x2 a-addr -- x3 )

            Stores x2 at a-addr, but only if the number there is x1.
            It leaves x3, the number that was there before, so it stored x2 if x3 is x1.

                VARIABLE SLOT  5 SLOT !
                5 9 SLOT ATOMIC-CAS .  \ 5
                5 1 SLOT ATOMIC-CAS .  \ 9
                SLOT @ .  \ 9

            ATOMIC-CAS isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: ATOMIC-XCHG, ATOMIC@, ATOMIC!
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var address = state.Stack.Pop();
                var desired = state.Stack.Pop();
                var expected = state.Stack.Pop();

                if (!state.Memory.Contains(address)) {
                    return Errors.Address();
                }

                var previous = state.Memory[address];

                if (previous == expected) {
                    state.Memory[address] = desired;
                }

                state.Stack.Push(previous);
                
                return Result.Ok;
            }),

        ["/MUTEX", """
            ( -- n )

            Leaves the number of address units that a mutex takes up in memory.

                CREATE PRINTING /MUTEX ALLOT
                PRINTING MUTEX-INIT

            /MUTEX isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: MUTEX-INIT, GET, RELEASE
            """
        ] =
            Constant(1),

        ["MUTEX-INIT", """
            ( a-addr -- )

            Gets the mutex at a-addr ready to use, with no task holding it.

                CREATE PRINTING /MUTEX ALLOT
                PRINTING MUTEX-INIT

            MUTEX-INIT isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: /MUTEX, GET, RELEASE
            """
        ] =
            Address((state, address) => state.Memory[address] = 0),

        ["GET", """
            ( a-addr -- )

            Takes the mutex at a-addr, so that no other task can take it until this one gives it back with RELEASE.
            If another task holds it, GET waits until that task gives it back.

            A mutex stops other tasks from getting in the way while one task uses something they share.
            Here, it keeps the two words that each task prints together:

                CREATE PRINTING /MUTEX ALLOT  PRINTING MUTEX-INIT
                : SAY ( -- )  PRINTING GET ." one " PAUSE ." two " PRINTING RELEASE ;
                TASK OTHER  OTHER CONSTRUCT
                ' SAY OTHER START-TASK
                SAY PAUSE PAUSE  \ one two one two

            Without the mutex, the tasks would take turns in the middle and print one one two two.
            GET gives the other tasks a turn before it takes the mutex, even when it's free.
            It throws exception -261 if every other task is waiting too, so none of them could give the mutex back.

            GET isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: RELEASE, MUTEX-INIT, /MUTEX
            """,
            Waiting.Always
        ] =
            Address((state, address) => state.Scheduler.Get(address)),

        ["RELEASE", """
            ( a-addr -- )

            Gives back the mutex at a-addr, which GET took, so that another task can take it.

                CREATE PRINTING /MUTEX ALLOT  PRINTING MUTEX-INIT
                PRINTING GET
                PRINTING RELEASE

            RELEASE isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: GET, MUTEX-INIT, /MUTEX
            """
        ] =
            Address((state, address) => state.Memory[address] = 0),
        ["CHANNEL", """
            ( u -- channel )

            Makes a channel that holds up to u items, and leaves its address.
            A channel passes numbers or strings from one task to another, in the order they were sent:

                4 CHANNEL VALUE NUMBERS
                TASK TALLY  TALLY CONSTRUCT
                : COUNTING ( -- )  4 1 DO I NUMBERS SEND LOOP  NUMBERS CLOSE-CHANNEL ;
                ' COUNTING TALLY START-TASK
                : SHOW ( -- )  BEGIN NUMBERS RECEIVE WHILE . REPEAT DROP ;
                SHOW  \ 1 2 3

            SEND waits while the channel is full and RECEIVE waits while it's empty, and the other tasks take turns in the meantime.
            CLOSE-CHANNEL wakes every task that waits on the channel: receivers get what's left and then false, and senders throw exception -293.
            With a u of 0 the channel holds nothing, so SEND waits until a task receives what it sent, and the sender knows that another task has it.

            A channel carries numbers, which SEND and RECEIVE pass, or strings, which SEND$ and RECEIVE$ pass, and the first one sent decides which.
            The address is a handle, and only the channel words can use it.
            CLOSE-CHANNEL only tells its receivers that nothing more is coming, so give it back with FREE as well, once no task uses it.

            CHANNEL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SEND, RECEIVE, SEND$, RECEIVE$, CLOSE-CHANNEL, WAIT-CHANNELS, FREE
            """,
            Lifetime.Caller("The channel", "FREE")
        ] =
            Take((state, capacity) => state.Stack.Push(state.Memory.Hand(new Channel((long)Math.Min((ulong)capacity, long.MaxValue))))),
        ["CHANNEL-EXECUTE", """
            ( i*x u xt -- j*x )

            Makes a channel that holds u items, as CHANNEL does, runs the word with the execution token xt with the channel on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x channel -- j*x ).

                : ECHO ( channel -- )  42 OVER SEND  RECEIVE DROP . ;
                1 ' ECHO CHANNEL-EXECUTE  \ 42

            Every task that uses the channel has to be finished with it before xt ends.

            CHANNEL-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CHANNEL, SEND, RECEIVE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("channel", "freed")
        ] =
            Scoped("CHANNEL", Releasing("CHANNEL-EXECUTE", "FREE"), ior: false),

        ["SEND", """
            ( x channel -- )

            Sends x down the channel, for a task to take with RECEIVE.

                2 CHANNEL VALUE JOBS
                5 JOBS SEND  7 JOBS SEND
                JOBS RECEIVE . .  \ -1 5

            If the channel is full, SEND waits until a task receives.
            If no other task could ever receive, it throws exception -261.
            If it's stopped while it waits, x isn't sent.

            It throws -293 if the channel is closed, or closes while SEND waits, and then x isn't sent either.
            It throws -12 if the channel carries strings, or -269 if it isn't given a channel.

            SEND isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RECEIVE, CHANNEL, SEND$, CLOSE-CHANNEL
            """,
            Waiting.Always
        ] =
            Channeled(2, (state, channel) => Send(state, channel, new Message(state.Stack.Pop(), null))),

        ["RECEIVE", """
            ( channel -- x flag )

            Takes the next number from the channel, and leaves it with true.

                1 CHANNEL VALUE ANSWERS
                42 ANSWERS SEND
                ANSWERS RECEIVE . .  \ -1 42

            If the channel is empty, RECEIVE waits until a task sends a number.
            Once the channel is closed and empty, it leaves 0 and false straight away, so a loop knows when to stop:

                4 CHANNEL VALUE SCORES
                3 SCORES SEND  4 SCORES SEND  SCORES CLOSE-CHANNEL
                : TOTAL ( ch -- n )  0 BEGIN OVER RECEIVE WHILE + REPEAT DROP NIP ;
                SCORES TOTAL .  \ 7

            If no other task could ever send, it throws exception -261.
            If it's stopped while it waits, nothing is taken from the channel.
            It throws -12 if the channel carries strings, or -269 if it isn't given a channel.

            RECEIVE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SEND, CHANNEL, RECEIVE$, CLOSE-CHANNEL, WAIT-CHANNELS
            """,
            Waiting.Always
        ] =
            Channeled(1, (state, channel) => Receive(state, channel, strings: false)),

        ["SEND$", """
            ( addr u channel -- )

            Sends a copy of the string down the channel, for a task to take with RECEIVE$.

                2 CHANNEL VALUE LINES
                S" Hello" LINES SEND$
                LINES RECEIVE$ DROP  2DUP TYPE  DROP FREE THROW  \ Hello

            Since the channel has its own copy, the string can change once SEND$ is done.
            So a task can send each line that EACH-LINE reads, even though EACH-LINE reads every line into the same buffer.

            Like SEND, it waits while the channel is full, and throws exception -293 if the channel is closed, and the string isn't sent if it's stopped while it waits.
            It throws -12 if the channel carries numbers, or -269 if it isn't given a channel.

            SEND$ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RECEIVE$, SEND, CHANNEL, EACH-LINE
            """,
            Waiting.Always
        ] =
            Channeled(3, (state, channel) =>
                TryPopRegion(state, out var address, out var length)
                ? Send(state, channel, new Message(0, state.Memory.Span(address, length).ToArray()))
                : Errors.Range()
            ),

        ["RECEIVE$", """
            ( channel -- addr u flag )

            Takes the next string from the channel, and leaves it with true.

                2 CHANNEL VALUE LINES
                S" Hello" LINES SEND$
                LINES RECEIVE$ .  2DUP TYPE  DROP FREE THROW  \ -1 Hello

            If the channel is empty, RECEIVE$ waits until a task sends a string.
            Once the channel is closed and empty, it leaves 0 0 and false straight away, and there's nothing to FREE.

            Like RECEIVE, it throws exception -261 if no other task could ever send, and nothing is taken from the channel if it's stopped while it waits.
            It throws -12 if the channel carries numbers, or -269 if it isn't given a channel.

            RECEIVE$ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SEND$, RECEIVE, CHANNEL, FREE
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.Always
        ] =
            Channeled(1, (state, channel) => Receive(state, channel, strings: true)),

        ["CLOSE-CHANNEL", """
            ( channel -- )

            Closes the channel, so that nothing more can be sent down it.
            Tasks can still receive what's in it, and then RECEIVE and RECEIVE$ leave false, so a task that sends can tell the tasks that receive that it's done:

                3 CHANNEL VALUE TODO
                1 TODO SEND  TODO CLOSE-CHANNEL
                TODO RECEIVE . .  \ -1 1
                TODO RECEIVE . .  \ 0 0

            Closing it wakes every task that waits on it.
            A task that's waiting in SEND or SEND$ throws exception -293, and what it was sending isn't sent, and one waiting in RECEIVE, RECEIVE$ or WAIT-CHANNELS takes what's left and then the end.
            Closing a channel twice throws -293 too, and it throws -269 if it isn't given a channel.
            CLOSE-CHANNEL doesn't give back the channel, so use FREE once no task uses it.

            CLOSE-CHANNEL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CHANNEL, SEND, RECEIVE, FREE
            """
        ] =
            Channeled(1, (state, channel) => {
                if (channel.Closed) {
                    return channel.Timed ? Result.Ok : new Error(Errors.ChannelClosed, "The channel is already closed.");
                }

                if (channel.Listening) {
                    state.Scheduler.Ignore(channel);
                }

                channel.Close();

                return Result.Ok;
            }),

        ["WAIT-CHANNELS", """
            ( channel1 ... channeln n u -- channel )

            Waits up to u milliseconds until one of the n channels has something to receive, or is closed, and leaves that channel.
            It leaves 0 if the time runs out first.

                1 CHANNEL VALUE RESULTS  1 CHANNEL VALUE PROBLEMS
                S" Disk full" PROBLEMS SEND$
                : CHECK ( -- )
                    RESULTS PROBLEMS 2 100 WAIT-CHANNELS CASE
                        RESULTS OF  RESULTS RECEIVE DROP .  ENDOF
                        PROBLEMS OF  PROBLEMS RECEIVE$ DROP  2DUP TYPE  DROP FREE THROW  ENDOF
                        ." Nothing yet"
                    ENDCASE ;
                CHECK  \ Disk full
                CHECK  \ Nothing yet

            WAIT-CHANNELS doesn't take anything from the channel, so RECEIVE or RECEIVE$ takes it next.
            They don't wait, since no other task gets a turn in between.
            A channel counts as having something to receive while a task waits in SEND or SEND$ to send down it.
            If more than one channel has something, it leaves the first of them in the order they're given, so put the one that matters most first.
            A channel that always has something can starve the ones after it, since WAIT-CHANNELS never gets past it.

            With a u of 0 it only checks, and with -1 it waits for as long as it takes.
            If it would wait for ever and no other task could send, it throws exception -261.
            It throws -24 if n is negative, or -269 if one of the channels isn't one.

            WAIT-CHANNELS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RECEIVE, RECEIVE$, CHANNEL, TICKER, ALARM, TIMEOUT-EXECUTE
            """,
            Waiting.Always
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var milliseconds = (ulong)stateStack.Pop();
                var count = stateStack.Pop();

                if (count < 0) {
                    return Errors.Argument($"Requires a count of at least 0, not {count}.");
                }

                if (count > stateStack.Count) {
                    return Errors.Underflow((int)Math.Min(count + 2, int.MaxValue));
                }

                var addresses = new long[count];
                var channels = new Channel[count];

                for (var i = count - 1; i >= 0; i--) {
                    addresses[i] = stateStack.Pop();

                    if (!state.Memory.TryGetHandle(addresses[i], out channels[i]!)) {
                        return NotAChannel();
                    }
                }

                var clock = state.Job.Clock;
                var until = milliseconds > (ulong)(long.MaxValue / 4 / Clock.PerMillisecond) ? long.MaxValue : Clock.Later(clock, (long)milliseconds);
                int index;

                while ((index = Array.FindIndex(channels, channel => channel.Ready)) < 0) {
                    if (Clock.Now(clock) >= until) {
                        stateStack.Push(0);

                        return Result.Ok;
                    }

                    var real = clock is not null && Array.Exists(channels, channel => channel.Timed && channel.Clock is null);
                    var wake = real ? long.MaxValue : until;

                    foreach (var channel in channels) {
                        wake = channel.Clock == (real ? null : clock) ? Math.Min(wake, channel.Due) : wake;
                    }

                    if (state.Scheduler.Await(() => Array.Exists(channels, channel => channel.Ready), wake, "waits for a channel", real, Array.Exists(channels, channel => channel.Listening)) is Error error) {
                        return error;
                    }
                }

                stateStack.Push(addresses[index]);

                return Result.Ok;
            }),
    };

    [Inline]
    private static Word Channeled(int depth, Func<State, Channel, Result> action) => new(state => {
        if (state.Stack.Count < depth) {
            return Errors.Underflow(depth);
        }

        return state.Memory.TryGetHandle<Channel>(state.Stack.Pop(), out var channel) ? action(state, channel) : NotAChannel();
    });

    private static Error NotAChannel() =>
        new(Errors.InvalidHandle, "Requires a channel from CHANNEL.");

    private static Result Send(State state, Channel channel, Message message) {
        var strings = message.Text is not null;

        if (channel.Timed) {
            return Errors.Argument("Only the clock sends down the channel of a TICKER or an ALARM.");
        }

        if (channel.Listening) {
            return Errors.Argument("Only signals come down the channel of SIGNALS.");
        }

        if (channel.Closed) {
            return new Error(Errors.ChannelClosed, "Unable to send down a closed channel.");
        }

        if (channel.Strings is bool carried && carried != strings) {
            return new Error(Errors.TypeMismatch, carried ? "The channel carries strings, so use SEND$." : "The channel carries numbers, so use SEND.");
        }

        channel.Strings = strings;

        if (channel.Offer(message)) {
            return Result.Ok;
        }

        while (!message.Accepted && !channel.Closed) {
            if (state.Scheduler.Await(() => message.Accepted || channel.Closed, long.MaxValue, "waits to send") is not Error error) {
                continue;
            }

            if (!message.Accepted) {
                channel.Withdraw(message);

                return error;
            }

            if (error.Code == Errors.Cancelled) {
                state.Job.Cancelled = true;
            }
        }

        if (message.Accepted) {
            return Result.Ok;
        }

        channel.Withdraw(message);

        return new Error(Errors.ChannelClosed, "The channel closed before a task received what was sent.");
    }

    private static Result Receive(State state, Channel channel, bool strings) {
        var stateStack = state.Stack;

        while (true) {
            if (channel.Strings is bool carried && carried != strings) {
                return new Error(Errors.TypeMismatch, carried ? "The channel carries strings, so use RECEIVE$." : "The channel carries numbers, so use RECEIVE.");
            }

            if (channel.TryTake(out var message)) {
                if (message.Text is long[] text) {
                    if (!state.Memory.TryHand(text.Length, out var address)) {
                        return new Error(-59, "Not enough memory for the string, so it was lost.");
                    }

                    text.CopyTo(state.Memory.Span(address, text.Length));
                    stateStack.Push(address, text.Length);
                }
                else {
                    stateStack.Push(message.Cell);
                }

                stateStack.Push(-1);

                return Result.Ok;
            }

            if (channel.Closed) {
                if (strings) {
                    stateStack.Push(0);
                }

                stateStack.Push(0, 0);

                return Result.Ok;
            }

            var real = channel.Timed && channel.Clock is null && state.Job.Clock is not null;

            if (state.Scheduler.Await(() => channel.Ready, channel.Clock == state.Job.Clock || real ? channel.Due : long.MaxValue, "waits to receive", real, channel.Listening) is Error error) {
                return error;
            }
        }
    }
}

