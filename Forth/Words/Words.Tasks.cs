namespace Forth;

public static partial class Words {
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

            Each task has its own stacks, its own BASE, and its own copy of each user variable made with +USER.
            CONSTRUCT sets BASE to 10 and the user variables to 0.

            It throws exception -24 if the task is already constructed.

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

            See also: AWAKEN, STOP, HIS, TASK
            """
        ] =
            Constant(State.UserArea),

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
            Once the word has finished, START-TASK can start the task again.
            If there's an error in the word, the task stops and Ian's Forth prints the error.

            It throws exception -24 if the task isn't constructed, or if it's still running.

            START-TASK isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: TASK, CONSTRUCT, PAUSE, STOP
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var address = state.Stack.Pop();

                return state.TryGetWord(state.Stack.Pop(), out var word) ? state.Scheduler.Start(address, word) : Errors.Token();
            }),

        ["PAUSE", """
            ( -- )

            Gives the other tasks a turn, then carries on.

                TASK TICKER  TICKER CONSTRUCT
                : TICKS ( -- )  3 0 DO ." tick " PAUSE LOOP ;
                ' TICKS TICKER START-TASK
                : TOCKS ( -- )  3 0 DO PAUSE ." tock " LOOP ;
                TOCKS PAUSE  \ tick tock tick tock tick tock

            Tasks only take turns when the running task lets them, so a task that runs for a long time should use PAUSE now and then.
            MS, KEY, EKEY, KEY?, EKEY?, STOP and GET give the other tasks a turn too.

            PAUSE isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: TASK, START-TASK, STOP, MS
            """
        ] =
            new(state => state.Scheduler.Pause()),

        ["STOP", """
            ( -- )

            Stops the running task until another task wakes it with AWAKEN.
            The other tasks take turns in the meantime.

                TASK SLEEPER  SLEEPER CONSTRUCT
                : NAP ( -- )  ." Going to sleep" STOP ." Awake again" ;
                ' NAP SLEEPER START-TASK
                PAUSE  \ Going to sleep
                PAUSE
                SLEEPER AWAKEN PAUSE  \ Awake again

            If AWAKEN woke the task before it got to STOP, STOP doesn't stop it.
            It throws exception -261 if every other task is waiting too, so none of them could wake it.

            STOP isn't part of the Forth 2012 standard, so other Forths may not have it.
            It follows a proposal for the next version of the standard.

            See also: AWAKEN, PAUSE, START-TASK, OPERATOR
            """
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

            See also: HIS, CONSTRUCT, VARIABLE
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
                        s.Stack.Push(s.User + offset);
                        return Result.Ok;
                    })
                    {
                        Source = $"{size} +USER {name}",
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
                var offset = variable == State.Base ? 0 : variable - state.User;

                if (offset < 0 || offset >= state.UserUsed || offset == 0 && variable != State.Base) {
                    return Errors.Address();
                }

                if (task == state.User) {
                    state.Stack.Push(variable);
                    return Result.Ok;
                }

                if (!state.Scheduler.TryGet(task, out _)) {
                    return Errors.Argument("Requires a task made by CONSTRUCT.");
                }

                state.Stack.Push(task + offset);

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
            Address((state, address) => state.Stack.Push(state.Memory[address])),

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
            ( x-expected x-desired a-addr -- x-prev )

            Stores x-desired at a-addr, but only if the number there is x-expected.
            It leaves x-prev, the number that was there before, so it stored x-desired if x-prev is x-expected.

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
            If another task holds it, GET waits, and the other tasks take turns in the meantime.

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
            """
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
    };
}
