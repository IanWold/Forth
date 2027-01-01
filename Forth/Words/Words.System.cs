using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet SystemWords() => new("System") {
        // Command line
        ["argc", """
            ( -- addr )

            Leaves the address of a variable that holds how many command-line arguments there are, counting the name of Ian's Forth itself.

                ARGC @ .  \ 1

            When you run ians-forth greet.fth Ada, ARGC @ leaves 2 in greet.fth: one for ians-forth and one for Ada.
            The count goes down each time NEXT-ARG or SHIFT-ARGS uses up an argument.

            ARGC is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ARG, NEXT-ARG, SHIFT-ARGS
            """
        ] =
            Constant(State.ArgumentCount),

        ["arg", """
            ( u -- addr u )

            Leaves one of the command-line arguments as a string.
            0 ARG is the name of Ian's Forth itself, 1 ARG is the first argument after the program's file, and so on.

                0 ARG TYPE  \ ians-forth

            When you run ians-forth greet.fth Ada, 1 ARG leaves Ada in greet.fth.
            It leaves 0 0 if there's no argument with that number.

            When a program ends, Ian's Forth runs any arguments that are left as programs too, unless the program ran PARSE-OPTIONS or PARSE-SETTINGS.
            Use them up with NEXT-ARG or SHIFT-ARGS, or end your program with BYE.

            ARG is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NEXT-ARG, ARGC, SHIFT-ARGS
            """,
            Lifetime.Permanent()
        ] =
            Take((state, index) => {
                long length = 0;
                var address = state.Argument(index) is string argument ? state.Permanent(argument, out length) : 0;

                state.Stack.Push(address, length);
            }),

        ["next-arg", """
            ( -- addr u )

            Uses up the next command-line argument, and leaves it as a string.
            It leaves 0 0 if there aren't any left.

                : GREET ( -- )  NEXT-ARG DUP IF ." Hello, " TYPE ELSE 2DROP ." Hello!" THEN ;
                GREET  \ Hello!

            When you run ians-forth greet.fth Ada, and greet.fth uses GREET, it prints Hello, Ada.
            Each time, the argument after the one it used up becomes 1 ARG.

            When a program ends, Ian's Forth runs any arguments that are left as programs too, so use up all the arguments that are meant for your program.
            Once the program has run PARSE-OPTIONS or PARSE-SETTINGS, the arguments that are left are the program's, and Ian's Forth doesn't run them.

            NEXT-ARG is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ARG, ARGC, SHIFT-ARGS
            """,
            Lifetime.Permanent()
        ] =
            new(state => {
                long length = 0;
                var address = state.NextArgument() is string argument ? state.Permanent(argument, out length) : 0;

                state.Stack.Push(address, length);
                return Result.Ok;
            }),

        ["shift-args", """
            ( -- )

            Uses up the next command-line argument without leaving it, so that the one after it becomes 1 ARG.
            It does nothing if there aren't any left.

                SHIFT-ARGS ARGC @ .  \ 1

            SHIFT-ARGS is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NEXT-ARG, ARG, ARGC
            """
        ] =
            new(state => {
                state.NextArgument();
                return Result.Ok;
            }),

        // Operating system
        ["getenv", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the value of the environment variable whose name is in the string.
            It leaves an empty string if there isn't one with that name.

                S" PATH" GETENV NIP 0> .  \ -1
                S" NO-SUCH-VARIABLE" GETENV NIP .  \ 0

            Environment variables are settings that every program can read, such as PATH, which lists the folders where the operating system looks for commands.
            It reads Ian's Forth's own, which SETENV changes and PROGRAM-ENV-EXECUTE doesn't.

            To keep it for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            GETENV is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SETENV, PROGRAM-ENV-EXECUTE, SYSTEM, ARG
            """,
            Lifetime.ShortLived()
        ] =
            Text((state, name) => {
                if (state.Transient(name.Length > 0 ? Environment.GetEnvironmentVariable(name) : "", out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);
                return Result.Ok;
            }),

        ["setenv", """
            ( addr1 u1 addr2 u2 -- )

            Sets the environment variable named by the second string to the first string.

                S" Ada" S" GREETING_NAME" SETENV
                S" GREETING_NAME" GETENV TYPE  \ Ada
                S" printenv" S" GREETING_NAME" 2 RUN  2DUP TYPE  DROP FREE THROW  \ Ada

            It takes the value first and then the name, as ! takes the value and then the address.
            Programs that RUN, OPEN-PROGRAM and the other words that run programs start afterwards see the new value too, so a program can pass them a setting without putting it in their arguments.
            A shell reads it as well, so a command that SYSTEM runs can use it in place of text that the shell would have to be given quoted:

                S" echo Hello, $GREETING_NAME" SYSTEM  \ Hello, Ada

            On Windows, cmd writes the variable as %GREETING_NAME% instead.

            An empty value removes the variable:

                S" " S" GREETING_NAME" SETENV
                S" GREETING_NAME" GETENV NIP .  \ 0

            The environment belongs to the process, so the new value is there for every task and every program they start; PROGRAM-ENV-EXECUTE sets a variable for the programs that one word starts instead.
            It only changes the variables of Ian's Forth and the programs it runs, not those of the shell that started it.
            A C library that a program calls through C-LIBRARY doesn't see the change either, since .NET keeps its own copy of the variables, so getenv in C reads them as they were when Ian's Forth started.
            It throws exception -24 if the name is empty or has = in it.

            SETENV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GETENV, PROGRAM-ENV-EXECUTE, RUN, SYSTEM
            """
        ] =
            Regions((state, value, valueLength, address, nameLength) => {
                var name = ReadText(state, address, nameLength).ToString();

                if (name.Length == 0 || name.AsSpan().IndexOfAny('=', '\0') >= 0) {
                    return Errors.Argument($"Requires the name of an environment variable, without = in it, not {(name.Length == 0 ? "an empty string" : name)}.");
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                var text = ReadText(state, value, valueLength);

                Environment.SetEnvironmentVariable(name, text.IsEmpty ? null : text.ToString());

                return Result.Ok;
            }),

        ["program-env-execute", """
            ( i*x addr1 u1 addr2 u2 xt -- j*x )

            Runs the word with the execution token xt, with the environment variable named by the second string set to the first string for the programs that it starts.

                : GREETING ( -- )  S" printenv" S" GREETING_NAME" 2 RUN  2DUP TYPE  DROP FREE THROW ;
                S" Ada" S" GREETING_NAME" ' GREETING PROGRAM-ENV-EXECUTE  \ Ada

            It takes the value first and then the name, as SETENV does, and an empty value removes the variable for them.
            Unlike SETENV, it changes nothing for Ian's Forth itself or for other tasks, so GETENV still leaves the value from before, and tasks that run programs at the same time can each give theirs a different value.
            RUN, RUN-WITH, RUN-ERRORS, OPEN-PROGRAM, SYSTEM, SH-GET and OPEN-PIPE all start their programs with it, and RUN looks for its program in the folders that its PATH names.

            Inside another one, the programs get both variables, and the inner one's value of a variable that both set.
            Afterwards, programs get the variables they got before, even if the word throws an exception.
            Each task has its own, and a task that xt starts doesn't get them.
            The strings are copied, so the memory they're in can change while xt runs.
            It throws exception -24 if the name is empty or has = in it, or if either string has a null character in it.

            PROGRAM-ENV-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SETENV, GETENV, PROGRAM-DIR-EXECUTE, RUN, SYSTEM
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 5) {
                    return Errors.Underflow(5);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (!TryPopRegion(state, out var address, out var nameLength) || !TryPopRegion(state, out var value, out var valueLength)) {
                    return Errors.Range();
                }

                var name = ReadText(state, address, nameLength).ToString();

                if (name.Length == 0 || name.AsSpan().IndexOfAny('=', '\0') >= 0) {
                    return Errors.Argument($"Requires the name of an environment variable, without = in it, not {(name.Length == 0 ? "an empty string" : name)}.");
                }

                var text = ReadText(state, value, valueLength).ToString();

                if (text.Contains('\0')) {
                    return Errors.Argument($"Requires a value for {name} without a null character in it.");
                }

                return Programmed(state, word, new ProgramSetting(null, name, text, state.Job.Programs));
            }),

        ["program-dir-execute", """
            ( i*x addr u xt -- j*x )

            Runs the word with the execution token xt, with the programs that it starts starting in the folder named by the string, rather than in the current folder.

                S" logs" MAKE-DIR THROW  S" Started" S" logs/today.log" SPIT-FILE
                : LIST-FILES ( -- )  S" ls" 1 RUN  2DUP TYPE  DROP FREE THROW ;
                S" logs" ' LIST-FILES PROGRAM-DIR-EXECUTE  \ today.log

            It's for a program that works on the files where it starts, such as git or make, run on another folder without changing the current one.
            RUN, RUN-WITH, RUN-ERRORS, OPEN-PROGRAM, SYSTEM, SH-GET and OPEN-PIPE all start their programs there, and a program whose name has a folder in it, such as ./build.sh, is found from there too.
            The file words still use the current folder, and other tasks' programs still start in it, since SET-DIR changes the current folder for every task.

            Inside another one, a folder that doesn't start from the root is inside the outer one's.
            Afterwards, programs start where they did before, even if the word throws an exception.
            Each task has its own, and a task that xt starts doesn't get it.
            The string is copied, so the memory it's in can change while xt runs.

            The folder is only checked when a program starts, and then RUN throws exception -291 if it isn't there, and OPEN-PROGRAM and OPEN-PIPE leave -291 as their ior.
            The system reads its name as it is, as it reads a program's arguments, so a .. after a link leads where REAL-PATH says rather than where PATH-CLEAN does.

            PROGRAM-DIR-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROGRAM-ENV-EXECUTE, SET-DIR, RUN, SYSTEM, OPEN-PROGRAM
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                return Programmed(state, word, new ProgramSetting(ReadText(state, address, length).ToString(), null, null, state.Job.Programs));
            }),

        ["environment?", """
            ( addr u -- false | i*x true )

            Looks up a fact about Ian's Forth.
            If it knows about what the string asks for, it leaves the answer and true.
            If it doesn't, it only leaves false.

                S" MAX-N" ENVIRONMENT? . .  \ -1 9223372036854775807

            These are the ones that it knows about:

            - /COUNTED-STRING is the longest that a counted string can be.
            - /HOLD is how many characters fit between <# and #>.
            - /PAD is how many cells there are at PAD.
            - ADDRESS-UNIT-BITS is how many bits are stored at each address.
            - FLOORED is true if / rounds down, or false if it rounds toward zero.
            - MAX-CHAR is the largest character code.
            - MAX-N and MAX-U are the largest ordinary number and unsigned number.
            - MAX-D and MAX-UD are the largest double-cell number and unsigned double-cell number.
            - MAX-FLOAT is the largest floating-point number.
            - PLATFORM is the platform Ian's Forth is running on, as the folders in a package's lib/ folder name it, such as linux-x64, osx-arm64 or win-x64, in a string that lasts as long as the program.
            - STACK-CELLS, RETURN-STACK-CELLS and FLOATING-STACK are how many items programs can expect to fit on each stack.
            - #LOCALS is how many local variables a definition can have.
            - WORDLISTS is how many word lists can be in the search order.

            Programs written for older Forths might also ask whether a set of words is available, such as FLOATING or FILE-EXT.

            A package that calls C uses PLATFORM to choose its declarations, since each system has functions and constants of its own:

                S" PLATFORM" ENVIRONMENT? DROP  S" win-" STRING-PREFIX? CONSTANT WINDOWS?

            PLATFORM isn't in Gforth, whose os-type query names the system without the processor.

            See also: [DEFINED], UNUSED, ADD-LIB
            """
        ] =
            Text((state, query) => {
                if (query.Equals("PLATFORM", StringComparison.OrdinalIgnoreCase)) {
                    state.Stack.Push(state.Permanent(Platform.Rid, out var length), length, Flag(true));
                    return Result.Ok;
                }

                object[] values = query.ToUpperInvariant() switch {
                    "/COUNTED-STRING" => [255],
                    "/HOLD" => [State.BufferSize],
                    "/PAD" => [State.BufferSize],
                    "ADDRESS-UNIT-BITS" => [64],
                    "FLOORED" => [Flag(false)],
                    "MAX-CHAR" => [0x10FFFF],
                    "MAX-D" => [-1L, long.MaxValue],
                    "MAX-N" => [long.MaxValue],
                    "MAX-U" => [-1L],
                    "MAX-UD" => [-1L, -1L],
                    "RETURN-STACK-CELLS" => [1 << 20],
                    "STACK-CELLS" => [1 << 20],
                    "FLOATING-STACK" => [1 << 20],
                    "MAX-FLOAT" => [double.MaxValue],
                    "#LOCALS" => [1 << 16],
                    "WORDLISTS" => [1 << 16],
                    "BLOCK" or "BLOCK-EXT" or "CORE" or "CORE-EXT" or "DOUBLE" or "DOUBLE-EXT" or "EXCEPTION" or "EXCEPTION-EXT"
                        or "FACILITY" or "FACILITY-EXT" or "FILE" or "FILE-EXT" or "FLOATING" or "FLOATING-EXT" or "LOCALS"
                        or "LOCALS-EXT" or "MEMORY-ALLOC" or "MEMORY-ALLOC-EXT" or "SEARCH-ORDER" or "SEARCH-ORDER-EXT"
                        or "STRING" or "STRING-EXT" or "TOOLS" or "TOOLS-EXT" or "XCHAR" or "XCHAR-EXT" => [Flag(true)],
                    _ => [],
                };

                foreach (var value in values) {
                    if (value is double real) {
                        state.Floats.Push(real);
                    }
                    else {
                        state.Stack.Push(Convert.ToInt64(value));
                    }
                }

                state.Stack.Push(Flag(values.Length > 0));
                return Result.Ok;
            }),

        ["system", """
            ( addr u -- )

            Runs a command, as if it had been typed into the operating system's command line, and waits for it to finish.

                S" echo Hello" SYSTEM  \ Hello

            The command runs in sh on Linux and macOS, and in cmd on Windows.
            Afterwards, $? leaves the command's exit status, which is usually 0 if it worked:

                S" exit 3" SYSTEM $? .  \ 3

            What the command prints goes straight to standard output, as it would from the shell, or to the file or string that OUTFILE-EXECUTE or >STRING-EXECUTE sends this task's printing to.
            Stopping SYSTEM while it waits stops the command and every program it started, and $? then leaves 137.

            Use RUN instead to run a program without a shell, so that nothing needs quoting, and SH-GET to keep what a command prints as a string.

            SYSTEM is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SH-GET, RUN, OPEN-PIPE, $?, PROGRAM-DIR-EXECUTE, GETENV, BYE
            """,
            Waiting.Always
        ] =
            Text((state, command) => {
                var start = Shell(command);

                start.RedirectStandardOutput = !state.Output.IsStandard;

                if (Launch(state, start, command, out var process) is Error error) {
                    return error;
                }

                using var stream = new ProgramStream(process, state, reading: false, writing: false);

                try {
                    state.Job.CommandStatus = stream.Finish();
                }
                catch (Interruption interruption) {
                    state.Job.CommandStatus = ProgramStream.Stopped;
                    return interruption.Error;
                }

                return Result.Ok;
            }),

        ["sh-get", """
            ( addr1 u1 -- addr2 u2 )

            Runs a command, waits for it to finish, and leaves what it printed as a string.

                S" echo Hello" SH-GET TYPE  \ Hello

            The command runs in sh on Linux and macOS, and in cmd on Windows, as it does for SYSTEM.
            Afterwards, $? leaves the command's exit status.
            The string usually ends with a line break, because most commands print one at the end.
            What the command prints to standard error still goes to the screen.
            It throws exception -59 if what the command prints is longer than a string can be, and stops it there, as RUN does.

            Give it back with FREE once you've used it:

                S" echo Hello" SH-GET  2DUP TYPE  DROP FREE THROW  \ Hello

            SH-GET is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            In Gforth, the string lasts until the next SH-GET instead, so Gforth programs don't use FREE on it.

            See also: SYSTEM, RUN, $?, OPEN-PIPE, FREE
            """,
            Lifetime.Caller("The string", "free"),
            Waiting.Always
        ] =
            Text((state, command) => Collect(state, Shell(command), command, input: null, errors: false)),

        ["sh-quote", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the string quoted for the shell that SYSTEM, SH-GET and OPEN-PIPE run commands in, so the shell takes it as one piece of text, whatever is in it.

                S" Bob's notes.txt" SH-QUOTE TYPE  \ 'Bob'\''s notes.txt'

            Use it on anything a command gets from outside the program, such as a name someone typed, before FORMAT puts it in the command:

                : SHOUT ( addr u -- )  SH-QUOTE S" echo %s" FORMAT SYSTEM ;
                S" Hello; exit 3" SHOUT  \ Hello; exit 3

            Without SH-QUOTE, the shell would print Hello and then run exit 3 as a second command.
            Text with only letters, digits and _ @ % + = : , . / - in it needs no quotes, so it's left as it is.
            RUN needs no quoting at all, since it passes each argument to the program as it is, without a shell.

            On Linux and macOS, it uses single quotes, which sh doesn't look inside.
            On Windows, it uses double quotes for cmd, and throws exception -24 for text with %, !, " or a line break in it, because cmd can still read those inside quotes.


            SH-QUOTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, SH-GET, RUN, FORMAT
            """,
            Lifetime.ShortLived()
        ] =
            Text((state, text) => {
                var windows = OperatingSystem.IsWindows();

                if (text.Length > 0 && !text.AsSpan().ContainsAnyExcept(windows ? WindowsSafe : UnixSafe)) {
                    return PushText(state, text);
                }

                if (!windows) {
                    return PushText(state, $"'{text.Replace("'", "'\\''")}'");
                }

                if (text.AsSpan().IndexOfAny("%!\"\n\r\0") >= 0) {
                    return Errors.Argument("Requires text without %, !, \" or a line break, which cmd can't quote.");
                }

                return PushText(state, $"\"{text}{new string('\\', text.Length - text.TrimEnd('\\').Length)}\"");
            }),

        ["$?", """
            ( -- n )

            Leaves the exit status of the last command or program that SYSTEM, SH-GET, RUN, RUN-WITH or RUN-ERRORS ran.
            It's usually 0 if the command worked, and some other number if it didn't.

                S" exit 3" SYSTEM $? .  \ 3

            It leaves 0 if they haven't run anything yet.
            Each task has its own $?, so a command that one task runs doesn't change it for another.
            CLOSE-PIPE leaves the exit status of a pipe's command itself, so it doesn't change $?, but OPEN-PIPE-EXECUTE and OPEN-PROGRAM-EXECUTE set $? to it when they close the pipe.

            On Linux and macOS, a program that a signal ended leaves 128 plus the signal's number, as a shell's $? does.
            So it's 137, for SIGKILL, when Ian's Forth stopped the program because Ctrl+C, TIMEOUT-EXECUTE or KILL stopped the word waiting for it, or because RUN's string would have been too long.
            It's 143, for SIGTERM, after STOP-PROGRAM, and 141, for SIGPIPE, when that signal ended the program because it printed to a pipe that had been closed, as CLOSE-PIPE closes a pipe that hasn't been read to the end.
            Programs start with SIGPIPE ignored, so many print an error message and leave a status of their own instead, often 1.
            Ian's Forth gives 137 on Windows too, when it stops a program itself.

            $? is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, SH-GET, RUN, CLOSE-PIPE, OPEN-PIPE-EXECUTE, STOP-PROGRAM
            """
        ] =
            new(state => {
                state.Stack.Push(state.Job.CommandStatus);
                return Result.Ok;
            }),

        ["open-pipe", """
            ( addr u fam -- fileid ior )

            Starts a command, and leaves a file id, fileid, for a pipe to it, which the file words can use like a file.

            With R/O for fam, reading from the pipe reads what the command prints:

                S" echo Hello" R/O OPEN-PIPE THROW VALUE GREETING
                PAD 80 GREETING READ-LINE THROW DROP PAD SWAP TYPE  \ Hello
                GREETING CLOSE-PIPE THROW .  \ 0

            With W/O, what you write to the pipe is what the command reads from its standard input:

                S" sort" W/O OPEN-PIPE THROW VALUE SORTER
                S" pear" SORTER WRITE-LINE THROW
                S" apple" SORTER WRITE-LINE THROW
                SORTER CLOSE-PIPE THROW DROP  \ apple
                \ pear

            What the command prints goes straight to standard output, as it does for SYSTEM.
            While this task's printing goes to a file or a string, through OUTFILE-EXECUTE or >STRING-EXECUTE, it goes there instead, each time the task writes to the pipe and when the pipe closes, so a command that prints more than about 64 KB in between waits until then.

            CLOSE-PIPE waits for the command to finish and leaves its exit status.
            CLOSE-FILE closes it too, but doesn't leave the exit status.
            If the pipe is still open when Ian's Forth ends, the command keeps running without it.

            The command runs in sh on Linux and macOS, and in cmd on Windows, as it does for SYSTEM.
            The pipe carries bytes, one to a character, so put UTF8 OPEN-TEXT over it for a command that reads or prints text beyond ASCII, and BIN after R/O or W/O changes nothing.
            PIPE-ERRORS after R/O or W/O keeps what the command prints to standard error for PROGRAM-ERRORS to read.
            It doesn't work with R/W, but OPEN-PROGRAM does.
            The ior is 0 if it worked, -291 if PROGRAM-DIR-EXECUTE gave it a folder that isn't there, or -69 if it didn't work for another reason, so you can use THROW after it.
            A command that doesn't exist still opens, because the shell starts, and then CLOSE-PIPE leaves an exit status that isn't 0.
            Other tasks take turns while reading or writing waits for the command.

            OPEN-PIPE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-PIPE, OPEN-PROGRAM, OPEN-TEXT, PIPE-ERRORS, SH-GET, SYSTEM, READ-LINE, WRITE-LINE
            """,
            Lifetime.Caller("The pipe", "close-pipe")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var method = stateStack.Pop();
                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if ((method & ~(Binary | PipedErrors)) is not (ReadOnly or WriteOnly)) {
                    stateStack.Push(0, state.Ior(-69, $"Requires r/o or w/o, not {method}."));
                    return Result.Ok;
                }

                var command = ReadText(state, address, length).ToString();

                return Pipe(state, Shell(command), command, method, failure: -69);
            }),
        ["open-pipe-execute", """
            ( i*x addr u fam xt -- j*x )

            Runs the command in the string with a pipe, as OPEN-PIPE does, runs the word with the execution token xt with the pipe's file id on top of the stack, and closes the pipe with CLOSE-PIPE when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).

                : FIRST-LINE ( fileid -- )  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE SPACE ;
                S" echo Hello" R/O ' FIRST-LINE OPEN-PIPE-EXECUTE  $? .  \ Hello 0

            Closing the pipe waits for the command to finish, and then $? leaves its exit status.
            If xt throws, closing the pipe stops the command instead, without waiting for it, and $? leaves 137.
            It throws OPEN-PIPE's ior if it can't run the command, and CLOSE-PIPE's if it can't close the pipe, as SCOPE-EXECUTE throws any release's.

            OPEN-PIPE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-PIPE, CLOSE-PIPE, $?, OPEN-PROGRAM-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("pipe", "closed")
        ] =
            Scoped("open-pipe", Releasing("open-pipe-execute", "close-pipe", status: true)),

        ["close-pipe", """
            ( fileid -- n ior )

            Closes a pipe that OPEN-PIPE opened, waits for its command to finish, and leaves the command's exit status n.
            The exit status is usually 0 if the command worked, and some other number if it didn't.
            The ior is 0 if it worked or -62 if it didn't.

                S" exit 3" R/O OPEN-PIPE THROW CLOSE-PIPE THROW .  \ 3

            If you close a pipe that you're reading from before the command has finished printing, the command usually stops early, with exit status 141 or one of its own, such as 1, and it may print an error message.
            It closes a program that OPEN-PROGRAM started in the same way, and the file id that PROGRAM-ERRORS left for it once the program has ended.

            When a scope closes the pipe after an exception, as OPEN-PIPE-EXECUTE and CLOSE-LATER do when the word they run throws, it doesn't wait.
            It stops the command and every program it started, as SIGKILL does, and leaves 137.

            CLOSE-PIPE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-PIPE, OPEN-PROGRAM, CLOSE-FILE, STOP-PROGRAM, $?
            """,
            Waiting.Always
        ] =
            Take((state, id) => {
                try {
                    if (state.TryGetFile(id, out var file) && file is PipeFid pipe && state.CloseFile(id)) {
                        state.Stack.Push(pipe.Status, 0);
                    }
                    else {
                        state.Stack.Push(
                            0,
                            state.Ior(
                                file is null
                                ? state.Unopened(-62, id)
                                : new Error(-62, $"Requires a pipe from open-pipe or open-program, not {Errors.Fid(id)}.")
                            )
                        );
                    }
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                return Result.Ok;
            }),

        ["run", """
            ( addr1 u1 ... addrn un n -- addr u )

            Runs a program, waits for it to finish, and leaves what it printed as a string.
            The first of the n strings is the program's name, and the rest are its arguments.

                S" echo" S" Hello, world" 2 RUN TYPE  \ Hello, world

            Unlike SH-GET, RUN doesn't go through a shell, so each argument reaches the program as it is, with any spaces, quotes or $ in it, and nothing needs quoting:

                S" printf" S" [%s]\n" S" it's $HOME" 3 RUN TYPE  \ [it's $HOME]

            Ian's Forth looks for the program in the folders that the PATH environment variable names, as a shell does, unless its name includes a folder, such as ./build.sh.
            It throws exception -291 if it can't find the program or start it.
            Afterwards, $? leaves the program's exit status, which is usually 0 if it worked.
            What the program prints to standard error still goes to the screen, and RUN-ERRORS keeps it as a string instead.
            PROGRAM-DIR-EXECUTE and PROGRAM-ENV-EXECUTE give the program another folder to start in, and other environment variables.

            It throws exception -59 if what the program prints is longer than a string can be, and stops the program as soon as it is, rather than reading the rest.
            Stopping RUN while it waits stops the program and every program it started too, and $? then leaves 137.

            Give it back with FREE once you've used it:

                S" echo" S" Hello" 2 RUN  2DUP TYPE  DROP FREE THROW  \ Hello

            RUN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RUN-WITH, RUN-ERRORS, OPEN-PROGRAM, SH-GET, $?, PROGRAM-DIR-EXECUTE, PROGRAM-ENV-EXECUTE
            """,
            Lifetime.Caller("The string", "free"),
            Waiting.Always
        ] =
            new(state => PopProgram(state, 0, out var start, out var name) is Error error ? error : Collect(state, start, name, input: null, errors: false)),

        ["run-with", """
            ( addr u addr1 u1 ... addrn un n -- addr2 u2 )

            Runs a program with the string addr u as its standard input, waits for it to finish, and leaves what it printed as a string.
            The first of the n strings is the program's name, and the rest are its arguments, as for RUN.

                S\" pear\napple\n" S" sort" 1 RUN-WITH TYPE  \ apple
                \ pear

            It's how a program hands text to a tool such as sort or jq and reads the answer.
            The text goes to the program as UTF-8, as WRITE-FILE writes it to a file opened without BIN.
            Afterwards, $? leaves the program's exit status.
            It throws exception -291 if it can't find the program or start it.

            RUN-WITH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RUN, OPEN-PROGRAM, FREE, $?
            """,
            Lifetime.Caller("The string", "free"),
            Waiting.Always
        ] =
            new(state => {
                if (PopProgram(state, 2, out var start, out var name) is Error error) {
                    return error;
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var input = new MemoryStream();

                Fid.Of(input, binary: false).Write(state.Memory.Span(address, length));

                return Collect(state, start, name, input.ToArray(), errors: false);
            }),

        ["run-errors", """
            ( addr1 u1 ... addrn un n -- addr u addr2 u2 )

            Runs a program as RUN does, and leaves what it printed to standard error as a second string, addr2 u2, instead of showing it.

                S" sh" S" -c" S" echo Done; echo Oops >&2" 3 RUN-ERRORS
                ." Errors: " TYPE ." Output: " TYPE  \ Errors: Oops
                \ Output: Done

            Use it when the errors are part of the answer, such as a compiler's messages, or to keep a program's progress reports off the screen.
            Afterwards, $? leaves the program's exit status.
            It throws exception -291 if it can't find the program or start it.

            RUN-ERRORS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RUN, RUN-WITH, $?
            """,
            Lifetime.Caller("Each string", "free"),
            Waiting.Always
        ] =
            new(state => PopProgram(state, 0, out var start, out var name) is Error error ? error : Collect(state, start, name, input: null, errors: true)),

        ["open-program", """
            ( addr1 u1 ... addrn un n fam -- fileid ior )

            Starts a program, and leaves a file id for talking to it while it runs.
            The first of the n strings is the program's name, and the rest are its arguments, as for RUN.

            With R/W for fam, writing to the file id writes to the program's standard input, and reading from it reads what the program prints:

                S" sort" 1 R/W OPEN-PROGRAM THROW VALUE SORTER
                S" pear" SORTER WRITE-LINE THROW
                S" apple" SORTER WRITE-LINE THROW
                SORTER CLOSE-INPUT THROW
                PAD 80 SORTER READ-LINE THROW DROP PAD SWAP TYPE  \ apple
                SORTER CLOSE-PIPE THROW .  \ 0

            CLOSE-INPUT tells the program that its input has ended, which a program such as sort waits for before it prints anything.
            What the program prints is read as it comes, so you can write as much as you like before reading without the two waiting for each other.

            With R/O, the file id only reads, and the program reads Ian's Forth's own standard input, as OPEN-PIPE's commands do.
            With W/O, it only writes, and what the program prints goes to standard output, or to the file or string that this task's printing goes to, as it does for OPEN-PIPE.
            The file id carries bytes, one to a character, so put UTF8 OPEN-TEXT over it for a program that reads or prints text beyond ASCII, and BIN after fam changes nothing.
            What the program prints to standard error goes to the screen, unless PIPE-ERRORS goes after fam, and then PROGRAM-ERRORS reads it.
            What it prints waits in a buffer of about 64 KB until it's read, and a program that fills the buffer waits for room, as it would on a shell's pipe.

            CLOSE-PIPE waits for the program to finish and leaves its exit status, and STOP-PROGRAM asks it to stop first.
            CLOSE-FILE closes it too, but doesn't leave the exit status.
            If it's still open when Ian's Forth ends, the program keeps running without it, so close it, or register it with CLOSE-LATER, to wait for it.
            The ior is 0 if it worked, -291 if the program can't be found or started or the folder that PROGRAM-DIR-EXECUTE gave it isn't there, or -69 if fam isn't one of these.
            Other tasks take turns while reading or writing waits for the program.

            OPEN-PROGRAM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-INPUT, CLOSE-PIPE, STOP-PROGRAM, PIPE-ERRORS, RUN, OPEN-PIPE, OPEN-TEXT, READ-LINE, WRITE-LINE
            """,
            Lifetime.Caller("The file id", "close-pipe")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var method = stateStack.Pop();

                if (PopProgram(state, 0, out var start, out var name) is Error error) {
                    if (error.Code != Errors.StartFailed) {
                        return error;
                    }

                    stateStack.Push(0, state.Ior(error));
                    return Result.Ok;
                }

                if ((method & ~(Binary | PipedErrors)) is not (ReadOnly or WriteOnly or ReadWrite)) {
                    stateStack.Push(0, state.Ior(-69, $"Requires r/o, w/o or r/w, not {method}."));
                    return Result.Ok;
                }

                return Pipe(state, start, name, method, failure: Errors.StartFailed);
            }),
        ["open-program-execute", """
            ( i*x addr1 u1 ... addrn un n fam xt -- j*x )

            Starts a program, as OPEN-PROGRAM does, runs the word with the execution token xt with the program's file id on top of the stack, and closes it with CLOSE-PIPE when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).

                : FIRST ( fileid -- )  S" pear" 2 PICK WRITE-LINE THROW  S" apple" 2 PICK WRITE-LINE THROW  DUP CLOSE-INPUT THROW  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE SPACE ;
                S" sort" 1 R/W ' FIRST OPEN-PROGRAM-EXECUTE  $? .  \ apple 0

            Closing it waits for the program to finish, and then $? leaves its exit status.
            If xt throws, closing it stops the program instead, without waiting for it, and $? leaves 137.
            It throws OPEN-PROGRAM's ior if it can't start the program, and CLOSE-PIPE's if it can't close it, as SCOPE-EXECUTE throws any release's.

            OPEN-PROGRAM-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-PROGRAM, CLOSE-PIPE, $?, OPEN-PIPE-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("pipe", "closed")
        ] =
            Scoped("open-program", Releasing("open-program-execute", "close-pipe", status: true)),

        ["close-input", """
            ( fileid -- ior )

            Closes the standard input of a program that OPEN-PROGRAM started, so the program sees that its input has ended.
            The ior is 0 if it worked or -62 if it didn't, as for CLOSE-FILE.

                S" tr" S" a-z" S" A-Z" 3 R/W OPEN-PROGRAM THROW VALUE SHOUTER
                S" hello" SHOUTER WRITE-LINE THROW
                SHOUTER CLOSE-INPUT THROW
                PAD 80 SHOUTER READ-LINE THROW DROP PAD SWAP TYPE  \ HELLO
                SHOUTER CLOSE-PIPE THROW DROP

            A program that reads to the end of its input before it prints anything, such as sort, waits until then.
            The file id still reads what the program prints, until CLOSE-PIPE closes it.
            Closing the input again does nothing and leaves 0, and the ior is -62 if fileid isn't a program's.

            CLOSE-INPUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-PROGRAM, CLOSE-PIPE, OPEN-PIPE
            """
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file) || file is not PipeFid pipe) {
                    state.Stack.Push(
                        state.Ior(
                            file is null
                            ? state.Unopened(-62, id)
                            : new Error(-62, $"Requires a program's file id from open-program, not {Errors.Fid(id)}.")
                        )
                    );
                    return Result.Ok;
                }

                try {
                    pipe.CloseInput();
                    state.Stack.Push(0);
                }
                catch (IOException exception) {
                    state.Stack.Push(
                        state.Ior(
                            exception is Refusal refusal
                            ? refusal.Error
                            : Errors.Unable(-62, $"close the input of {Errors.Fid(id)}", exception)
                        )
                    );
                }

                return Result.Ok;
            }),

        ["pipe-errors", """
            ( fam1 -- fam2 )

            Goes after R/O, W/O or R/W, as BIN does, so that OPEN-PROGRAM and OPEN-PIPE keep what the program prints to standard error for PROGRAM-ERRORS to read, instead of showing it.

                S" sh" S" -c" S" echo Oops >&2" 3 R/O PIPE-ERRORS OPEN-PROGRAM THROW VALUE NOISY
                NOISY PROGRAM-ERRORS SLURP-FID  2DUP TYPE  DROP FREE THROW  \ Oops
                NOISY CLOSE-PIPE THROW .  \ 0

            Without it, standard error goes to the screen, as it does for SYSTEM and RUN.
            RUN-ERRORS is simpler when a string of all of it is enough.
            OPEN-FILE and the other words that open files ignore it.

            PIPE-ERRORS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROGRAM-ERRORS, OPEN-PROGRAM, OPEN-PIPE, RUN-ERRORS, BIN
            """
        ] =
            Operator(a => a | PipedErrors),

        ["program-errors", """
            ( fileid1 -- fileid2 )

            Leaves a file id that reads what the program of fileid1 prints to standard error, when PIPE-ERRORS went after the fam that OPEN-PROGRAM or OPEN-PIPE opened it with.

            The program waits once it has printed about 64 KB that hasn't been read, on either, so read the two in two tasks when it prints much to both, or one read can wait for ever for the other.
            This keeps the errors in another task while the first reads the output:

                VARIABLE PROBLEMS
                : KEEP-ERRORS ( fileid -- )  SLURP-FID  2DUP PROBLEMS $!  DROP FREE THROW ;
                TASK ERRAND  ERRAND CONSTRUCT
                S" sh" S" -c" S" echo Done; echo Oops >&2" 3 R/O PIPE-ERRORS OPEN-PROGRAM THROW VALUE BUILD
                BUILD PROGRAM-ERRORS  1 ' KEEP-ERRORS ERRAND START-TASK-WITH
                BUILD SLURP-FID  ERRAND JOIN
                ." Output: " 2DUP TYPE  DROP FREE THROW  \ Output: Done
                ." Errors: " PROBLEMS $@ TYPE  \ Errors: Oops
                BUILD CLOSE-PIPE THROW .  \ 0

            Close fileid1, not fileid2, when you've finished with both, since CLOSE-FILE on fileid2 does nothing and leaves 0.
            CLOSE-PIPE closes fileid2 once the program has ended, so read what you need from it first.
            It carries bytes, as the pipe does, and it's the same fileid2 each time for the same fileid1.
            It throws exception -37 if fileid1 isn't open, or isn't a program's that was opened with PIPE-ERRORS.

            PROGRAM-ERRORS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PIPE-ERRORS, OPEN-PROGRAM, OPEN-PIPE, CLOSE-PIPE, RUN-ERRORS, START-TASK-WITH
            """,
            Lifetime.Owner("The file id", "fileid1's", "fileid1 is closed")
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file) || file is not PipeFid { Errors: { } errors }) {
                    return new Error(Errors.FileError, "Requires the file id of a program that was opened with pipe-errors.");
                }

                state.Stack.Push(state.View(id, errors));

                return Result.Ok;
            }),

        ["stop-program", """
            ( fileid -- ior )

            Asks the program of a file id from OPEN-PROGRAM or OPEN-PIPE to stop, as kill does, without waiting for it.

                S" sleep" S" 60" 2 R/O OPEN-PROGRAM THROW VALUE NAPPING
                NAPPING STOP-PROGRAM THROW
                NAPPING CLOSE-PIPE THROW .  \ 143

            It sends the program SIGTERM, which lets a program tidy up before it ends, and CLOSE-PIPE then waits for it and leaves its exit status.
            That's 143, 128 plus SIGTERM's number, for a program that doesn't catch SIGTERM.
            Only the program itself gets the signal, so a program that it started, such as the command that a shell runs, can keep going.
            Stopping a word while it waits for the program, with Ctrl+C, TIMEOUT-EXECUTE or KILL, stops all of them at once, as SIGKILL does.

            A program that has already ended is left as it is.
            The ior is 0 if it worked or -62 if fileid isn't a program's, as for CLOSE-INPUT.
            On Windows, which has no signals, it ends the program at once, and CLOSE-PIPE leaves 143 for it there too.

            STOP-PROGRAM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-PIPE, OPEN-PROGRAM, OPEN-PIPE, TIMEOUT-EXECUTE, $?
            """
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file) || file is not PipeFid pipe) {
                    state.Stack.Push(
                        state.Ior(
                            file is null
                            ? state.Unopened(-62, id)
                            : new Error(-62, $"Requires a program's file id from open-program or open-pipe, not {Errors.Fid(id)}.")
                        )
                    );
                    return Result.Ok;
                }

                pipe.Stop();
                state.Stack.Push(0);

                return Result.Ok;
            }),

        ["bye", """
            ( -- )

            Leaves Ian's Forth.

            You can also type exit at the prompt.
            It leaves at once from any task: the main task's scopes run and open files are saved, but the other tasks stop where they are, without their CATCHes or scopes.
            Use (BYE) instead to leave with an exit status that tells whatever started Ian's Forth that something went wrong.

            See also: (BYE), QUIT, ABORT
            """
        ] =
            new(_ => Result.Bye),

        ["(bye)", """
            ( n -- )

            Leaves Ian's Forth with n as its exit status, which tells whatever started it whether it worked.
            An exit status of 0 means that it worked, and any other number means that something went wrong.

                : NAME-ARG ( -- addr u )
                    NEXT-ARG DUP 0= IF  S" Usage: ians-forth greet.fth NAME" STDERR WRITE-LINE THROW  1 (BYE)  THEN ;

            When you run ians-forth greet.fth without a name, and greet.fth uses NAME-ARG, it explains how to use it on standard error and leaves with exit status 1.
            A shell script can check the exit status with $? or if.

            BYE leaves with exit status 0, and an error that isn't caught leaves with 1.
            A signal that stops the program ends it as killed by the signal, which a shell shows as 128 plus its number, such as 143 for SIGTERM, as SIGNALS explains, and a closed standard output ends it as killed by SIGPIPE, 141, as STDOUT explains.
            On Linux and macOS, the exit status is from 0 to 255, so only the lowest 8 bits of n are kept.
            Like BYE, it leaves at once from any task.

            (BYE) isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BYE, NEXT-ARG, STDERR
            """
        ] =
            Take((_, status) => new Bye((int)status)),

        ["signals", """
            ( -- channel )

            Makes a channel that receives the signals that ask the program to stop, so that it can stop in its own way.
            Without one, SIGINT, which Ctrl+C sends, SIGTERM and SIGHUP each throw exception -28 in the main task of a program, at its next loop or wait, or when the C function it's in returns.
            A program that doesn't catch it cancels its tasks and waits for their cleanup, and runs its scopes, without printing an error.
            Then it ends as killed by the signal, as other programs do, so a shell shows exit status 130, 143 or 129, which is 128 plus the signal's number, and a shell loop that runs it stops at Ctrl+C.
            Another signal while it's stopping ends it at once, and the releases that haven't run yet don't run.
            At the prompt, Ctrl+C throws -28 and the prompt carries on, and SIGTERM and SIGHUP end the session as BYE does, and then end Ian's Forth as killed by the signal.
            While a channel from SIGNALS is open, each of them comes down it instead, as its number, 2, 15 or 1, and nothing is thrown:

                : SHUT-DOWN ( signals -- )  RECEIVE DROP  ." Stopping after signal " . ;

            A task that RECEIVEs from the channel waits for a signal, and WAIT-CHANNELS waits for one beside work from other tasks.
            Nothing comes down it until a signal does:

                SIGNALS  DUP 1 0 WAIT-CHANNELS .  FREE THROW  \ 0

            The channel holds one signal.
            If another comes before RECEIVE has taken the first, the program stops at once, as if nothing handled signals, so a second Ctrl+C stops a program that's stuck.
            Every open channel from SIGNALS gets each signal, and once CLOSE-CHANNEL or FREE has closed them all, a signal throws -28 again.
            Only signals come down the channel, so SEND throws exception -24.
            A signal that was ignored when Ian's Forth started, as nohup ignores SIGHUP, stays ignored.

            On Windows, Ctrl+C and Ctrl+Break come as 2, and closing the console window as 15, and Windows then ends the program within about 5 seconds.
            Windows has no signal to end with, so there the program leaves with exit status 130 or 143.

            SIGNALS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SIGNALS-EXECUTE, RECEIVE, WAIT-CHANNELS, CLOSE-CHANNEL, BYE
            """,
            Lifetime.Caller("The channel", "free")
        ] =
            new(state => {
                var channel = Channel.ForSignals();

                state.Scheduler.Listen(channel);
                state.Stack.Push(state.Memory.Hand(channel));

                return Result.Ok;
            }),

        ["signals-execute", """
            ( i*x xt -- j*x )

            Makes a channel that receives signals, as SIGNALS does, runs the word with the execution token xt with the channel on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x channel -- j*x ).

                : QUIET? ( signals -- )  1 0 WAIT-CHANNELS 0= IF ." No signal yet" THEN ;
                ' QUIET? SIGNALS-EXECUTE  \ No signal yet

            Once xt ends, a signal throws exception -28 again, unless another channel from SIGNALS is open.

            SIGNALS-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SIGNALS, TICKER-EXECUTE, CHANNEL-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("channel", "freed")
        ] =
            Scoped("signals", Releasing("signals-execute", "free"), ior: false),

        ["exception", """
            ( addr u -- n )

            Leaves a new exception number for THROW, with the string as its message.

                S" Requires an age of 0 or more." EXCEPTION CONSTANT BAD-AGE
                : CHECK-AGE ( n -- n )  DUP 0< IF BAD-AGE THROW THEN ;
                -5 ' CHECK-AGE CATCH BAD-AGE = .  \ -1

            When nothing catches it, the message is what's printed, as for Forth's own exceptions, so the error above prints Requires an age of 0 or more.
            CATCH can tell it apart from every other exception, because each one gets a number of its own.

            The numbers start at -2048 and go down, as in Gforth, so they never clash with Forth's own exceptions or the positive ones a program picks itself.

            EXCEPTION is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: THROW, CATCH, ABORT"
            """
        ] =
            Text((state, message) => {
                state.Exceptions.Add(message);
                state.Stack.Push(Errors.FirstException - state.Exceptions.Count + 1);

                return Result.Ok;
            }),

        // Standard streams
        ["stdin", """
            ( -- fileid )

            Leaves the number that stands for standard input, so the file words can read from it as if it were a file.
            Standard input is whatever is piped into Ian's Forth, or the keyboard if nothing is.

                : SHOUT ( -- )  BEGIN PAD 80 STDIN READ-LINE THROW WHILE  PAD SWAP TYPE ." !" CR  REPEAT DROP ;
                SHOUT

            When you run echo Hello | ians-forth shout.fth, and shout.fth uses SHOUT, it prints Hello! and then stops at the end of the input.
            KEY and ACCEPT read from standard input too, so they can be mixed with READ-LINE and READ-FILE.
            It reads UTF-8 text, and STDIN >BYTES reads the same input as bytes, so STDIN >BYTES SLURP-FID SHA256 hashes what's piped in.
            CLOSE-FILE leaves it open.

            STDIN is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STDOUT, STDERR, EACH-LINE, SLURP-FID, READ-LINE, ACCEPT, >BYTES
            """
        ] =
            Constant(State.StandardInput),

        ["stdout", """
            ( -- fileid )

            Leaves the number that stands for standard output, so the file words can write to it as if it were a file.
            Standard output is the screen, unless the output of Ian's Forth is piped somewhere else.

                S" Hello" STDOUT WRITE-LINE THROW  \ Hello

            TYPE and . print to standard output too, so a word that writes to a file can print to the screen instead:

                : GREET-TO ( n -- )  S" Hello" ROT WRITE-LINE THROW ;
                STDOUT GREET-TO  \ Hello

            OUTFILE-EXECUTE and >STRING-EXECUTE send what TYPE and . print somewhere else, but what's written to STDOUT still goes to standard output.
            It writes UTF-8 text, and STDOUT >BYTES writes bytes as they are, for a program whose output is an image or an archive.
            CLOSE-FILE leaves it open.

            When standard output is a pipe that the program at the other end has closed, as head closes it once it has the lines it wants, WRITE-FILE and WRITE-LINE on STDOUT leave ior -308, and TYPE and the other words that print throw -308 at the next loop or wait.
            A program that doesn't catch it, in any task, ends without an error message, as killed by SIGPIPE, as other programs do, so a shell shows exit status 141, and a program that prints for ever can go in front of head.
            On Windows, which has no SIGPIPE, it leaves with exit status 141.

            STDOUT is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STDERR, STDIN, WRITE-LINE, TYPE, OUTFILE-EXECUTE, >BYTES
            """
        ] =
            Constant(State.StandardOutput),

        ["stderr", """
            ( -- fileid )

            Leaves the number that stands for standard error, which is where a program reports problems.
            It's shown on the screen like standard output, but stays separate when standard output is piped into a file or another program.

                S" Something went wrong" STDERR WRITE-LINE THROW  \ Something went wrong

            CLOSE-FILE leaves it open.

            STDERR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STDOUT, STDIN, WRITE-LINE
            """
        ] =
            Constant(State.StandardError),

        ["outfile-execute", """
            ( i*x xt fileid -- j*x )

            Runs the word with the execution token xt, and sends everything that it prints to the file instead of the screen.

                : GREET ( -- )  ." Hello, " ." world" CR ;
                S" greeting.txt" W/O CREATE-FILE THROW  ' GREET OVER OUTFILE-EXECUTE  CLOSE-FILE THROW
                S" greeting.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello, world

            Every word that prints goes to the file, such as TYPE, EMIT, CR, ., F. and .S, and so does what commands run by SYSTEM print.
            The file can also be a pipe from OPEN-PIPE, a socket, a string from $>FILE, or a file id made in Forth, a value of WRITER.
            CR ends a line with a single line feed, as WRITE-LINE does.

            Afterwards, printing goes back to where it went before, even if the word throws an exception, so a word run by OUTFILE-EXECUTE can use OUTFILE-EXECUTE or >STRING-EXECUTE itself.
            Only the task that runs it is redirected, so other tasks keep printing to the screen.
            Colors, styles and cursor words such as AT-XY and PAGE do nothing while printing goes to a file.
            Error messages and warnings still go to the screen, and so does what's written to STDOUT or STDERR with WRITE-FILE.

            It throws exception -37 if the file isn't open for writing, or if writing to it fails.

            OUTFILE-EXECUTE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >STRING-EXECUTE, $>FILE, WRITE-FILE, STDOUT
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var id = stateStack.Pop();

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                if (!file.CanWrite) {
                    return file is ForthFid
                        ? new Error(Errors.InvalidHandle, "Requires a value of writer.")
                        : new Error(Errors.FileError, "Requires a file that's open for writing.");
                }

                return Redirected(state, word, new Redirection(state, file));
            }),

        [">string-execute", """
            ( i*x xt -- j*x addr u )

            Runs the word with the execution token xt, and leaves everything that it printed as a string instead of printing it.

                : GREET ( -- )  ." Hello, " ." world" ;
                ' GREET >STRING-EXECUTE  2DUP UPPER TYPE  DROP FREE THROW  \ HELLO, WORLD

            It catches everything that OUTFILE-EXECUTE would send to a file, and works the same way afterwards and with tasks, colors and errors.
            It throws exception -59 if the string would be too long.

            >STRING-EXECUTE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OUTFILE-EXECUTE, TABULATE, FREE
            """,
            Lifetime.Caller("The string", "free")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                var printed = new Redirection(state);

                if (Redirected(state, word, printed) is not Ok and var result) {
                    return result;
                }

                return Allocated(state, printed.Text);
            }),

        ["timeout-execute", """
            ( i*x u xt -- j*x )

            Runs the word with the execution token xt, and stops it with exception -292 if it hasn't finished within u milliseconds.

                : SPIN ( -- )  BEGIN AGAIN ;
                : TRY-SPIN ( -- )  50 ['] SPIN TIMEOUT-EXECUTE ;
                ' TRY-SPIN CATCH .  \ -292

            The limit stops xt wherever Ctrl+C would: each time a loop in a definition goes round, as a C function returns, at STOP-POINT, and while it waits for MS, KEY, a command, a program, a socket, an HTTP request or a serial port.
            It stops a program that RUN or SYSTEM started too, with every program that one started, and $? then leaves 137.
            The regex words, such as MATCH?, stop when the time is up, so a pattern that would backtrack for ever stops as well, and they stop by themselves after REGEX-TIMEOUT.
            B**MOD on numbers of more than 8,192 bits, PBKDF2-SHA256 with many rounds, and the tar words on a big tar file stop partway too.
            Built-in words that run long without waiting, such as SORT on millions of numbers, finish first.
            A C function can't be stopped partway either, so it finishes first too, and -292 is thrown as it returns.

            Ctrl+C throws -28 instead, so CATCH can tell the two apart.
            Once the time is up, everything in xt that loops, waits or calls C throws -292, even after xt catches it, until TIMEOUT-EXECUTE finishes, and a C function declared BLOCKING isn't called at all.
            The releases of the scopes in xt, such as what CLOSE-LATER registered, run with the limit lifted, so they finish closing what they close, and then the -292 goes on.
            So a C call that has to happen after the time is up, such as one that frees what a library made, belongs in a release that EXECUTE-LATER registers, rather than after a CATCH in xt, where it would throw -292 again.
            A release that never finishes holds TIMEOUT-EXECUTE up with it.

            Limits nest, and the nearest one wins, so an inner limit can't give xt more time than an outer one allows.
            Each task has its own limits.
            The time counts while other tasks take their turns, since a limit is a deadline rather than a share of the task's own time.
            Around TASK-GROUP-EXECUTE, it cancels the group's tasks too, which stop at their next wait, so a task of the group that never waits holds the limit up until it does.
            On the fake clock of FAKE-CLOCK-EXECUTE, the limit counts fake time, so it only stops xt while xt waits.

            TIMEOUT-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CATCH, EXECUTE, MS, ALARM, HTTP-TIMEOUT, RUN, FAKE-CLOCK-EXECUTE, STOP-POINT, EXECUTE-LATER
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                var limit = (long)Math.Min((ulong)stateStack.Pop(), long.MaxValue);
                var job = state.Job;
                var previous = job.Deadline;
                var deadline = Clock.Later(job.Clock, limit);

                job.Deadline = Math.Min(previous, deadline);

                using var alarm = job.Clock is null ? new Alarm(state, deadline) : null;

                try {
                    return word.Call(state);
                }
                finally {
                    job.Deadline = previous;
                    state.Settle(Scheduler.Expired(job));
                }
            }),
    };

    private const long PipedErrors = 8;

    private static readonly SearchValues<char> UnixSafe = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_@%+=:,./-");

    private static readonly SearchValues<char> WindowsSafe = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_@+=:,./-\\");

    private static Result Redirected(State state, Word word, Redirection to) {
        var job = state.Job;
        var previous = job.Redirect;
        var escaper = job.Escaper;
        Result result;

        job.Redirect = to;
        job.Escaper = null;

        try {
            result = word.Call(state);
        }
        finally {
            job.Redirect = previous;
            job.Escaper = escaper;
        }

        if (to.Failure is { Code: Errors.UserInterrupt }) {
            state.Scheduler.Dismiss();
        }

        return result is Ok && to.Failure is { } failure ? failure : result;
    }

    private static ProcessStartInfo Shell(string command) =>
        OperatingSystem.IsWindows()
            ? new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe") { Arguments = $"/c {command}" }
            : new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", command } };

    private static Result Programmed(State state, Word word, ProgramSetting setting) {
        var job = state.Job;
        var previous = job.Programs;

        job.Programs = setting;

        try {
            return word.Call(state);
        }
        finally {
            job.Programs = previous;
        }
    }

    private static Result Launch(State state, ProcessStartInfo start, string name, out Process process) {
        process = null!;

        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        state.Job.Programs?.Apply(start);

        var folder = start.WorkingDirectory is { Length: > 0 } named ? $" in {named}" : "";

        if (start.WorkingDirectory.Contains('\0')) {
            return new Error(Errors.StartFailed, $"Unable to start {name}{folder.Replace('\0', ' ')}, since a folder's name can't have a null character in it.");
        }

        if (start.RedirectStandardInput) {
            start.StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }

        state.Output.Flush();

        try {
            process = Process.Start(start)!;
            return Result.Ok;
        }
        catch (Win32Exception exception) {
            return new Error(Errors.StartFailed, $"Unable to start {name}{folder}: {new Win32Exception(exception.NativeErrorCode).Message}.");
        }
    }

    private static Result Collect(State state, ProcessStartInfo start, string name, byte[]? input, bool errors) {
        static async Task Feed(Stream stream, byte[] bytes) {
            try {
                await stream.WriteAsync(bytes);
            }
            catch (IOException) {
            }
            finally {
                stream.Dispose();
            }
        }

        static async Task Gather(Stream source, MemoryStream target, TaskCompletionSource tooLong) {
            var chunk = new byte[16384];
            var characters = 0L;

            try {
                for (var count = await source.ReadAsync(chunk); count > 0; count = await source.ReadAsync(chunk)) {
                    characters += Characters(chunk, count);

                    if (characters > Memory.Limit) {
                        tooLong.TrySetResult();
                        return;
                    }

                    target.Write(chunk, 0, count);
                }
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException) {
            }
        }

        static int Characters(byte[] chunk, int count) {
            var characters = 0;

            foreach (var piece in chunk.AsSpan(0, count)) {
                characters += (piece & 0xC0) != 0x80 ? 1 : 0;
            }

            return characters;
        }

        start.RedirectStandardOutput = true;
        start.RedirectStandardInput = input is not null;
        start.RedirectStandardError = errors;

        if (Launch(state, start, name, out var process) is Error failure) {
            return failure;
        }

        using (process) {
            var printed = new MemoryStream();
            var problems = new MemoryStream();
            var tooLong = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var finished = Task.WhenAll(
                Gather(process.StandardOutput.BaseStream, printed, tooLong),
                errors ? Gather(process.StandardError.BaseStream, problems, tooLong) : Task.CompletedTask,
                process.WaitForExitAsync()
            );

            if (input is not null) {
                _ = Feed(process.StandardInput.BaseStream, input);
            }

            var waited = state.Scheduler.Await(Task.WhenAny(finished, tooLong.Task), waits: "waits for a program");

            if (waited is Error || tooLong.Task.IsCompleted) {
                ProgramStream.Kill(process);
                state.Job.CommandStatus = ProgramStream.Stopped;

                return waited is Error error ? error : Errors.TooLong();
            }

            state.Job.CommandStatus = process.ExitCode;
            printed.Position = 0;
            problems.Position = 0;

            if (Slurp(state, Fid.Of(printed, binary: false)) is Error unread) {
                return unread;
            }

            if (errors && Slurp(state, Fid.Of(problems, binary: false)) is Error failed) {
                state.Stack.Pop();
                state.Memory.TryFree(state.Stack.Pop());

                return failed;
            }

            return Result.Ok;
        }
    }

    private static Result Pipe(State state, ProcessStartInfo start, string name, long method, long failure) {
        var access = method & ~(Binary | PipedErrors);
        var reading = access != WriteOnly;
        var writing = access != ReadOnly;

        start.RedirectStandardOutput = reading || !state.Output.IsStandard;
        start.RedirectStandardInput = writing;
        start.RedirectStandardError = (method & PipedErrors) != 0;

        if (Launch(state, start, name, out var process) is Error launched) {
            state.Stack.Push(0, state.Ior(new Error(start.WorkingDirectory.Length > 0 ? Errors.StartFailed : failure, launched.Text)));
            return Result.Ok;
        }

        state.Stack.Push(state.OpenFile(new PipeFid(new ProgramStream(process, state, reading, writing), state)), 0);

        return Result.Ok;
    }

    private static Result PopProgram(State state, int below, out ProcessStartInfo start, out string name) {
        start = null!;
        name = "";

        var stateStack = state.Stack;
        if (stateStack.Count < 1) {
            return Errors.Underflow(1);
        }

        var count = stateStack.Peek();
        if (count < 1) {
            return Errors.Argument($"Requires at least 1 string, the program's name, not {count}.");
        }

        if (count > (stateStack.Count - 1 - below) / 2) {
            return Errors.Underflow((int)Math.Min(count * 2 + 1 + below, int.MaxValue));
        }

        stateStack.Pop();

        var arguments = new string[count];

        for (var i = count - 1; i >= 0; i--) {
            if (!TryPopRegion(state, out var address, out var length)) {
                return Errors.Range();
            }

            arguments[i] = ReadText(state, address, length).ToString();
        }

        name = arguments[0];

        if (name.Length == 0) {
            return Errors.Argument("Requires the name of a program.");
        }

        var programs = state.Job.Programs;
        var folders = programs is not null && programs.TryGetVariable("PATH", out var value) ? value : Environment.GetEnvironmentVariable("PATH");

        if (FindProgram(name, programs?.JoinedFolder, folders) is not { } path) {
            return new Error(Errors.StartFailed, name.Contains('/') && !name.Contains('\0') ? $"Unable to start {name}: {WorkingFolder.Deleted}" : $"Unable to find {name} in the folders that PATH names.");
        }

        start = new ProcessStartInfo(path);

        foreach (var argument in arguments.AsSpan(1)) {
            start.ArgumentList.Add(argument);
        }

        return Result.Ok;
    }

    internal static string? FindProgram(string name) =>
        FindProgram(name, null, Environment.GetEnvironmentVariable("PATH"));

    private static string? FindProgram(string name, string? folder, string? folders) {
        const UnixFileMode Executable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

        if (name.Contains('\0')) {
            return null;
        }

        if (name.Contains('/') || OperatingSystem.IsWindows() && name.AsSpan().IndexOfAny('\\', ':') >= 0) {
            if (folder is null || folder.Contains('\0') || Path.IsPathFullyQualified(name)) {
                return WorkingFolder.TryFull(name, out var full) ? full : null;
            }

            return WorkingFolder.TryFull(folder, out var start) ? Path.GetFullPath(name, start) : null;
        }

        string[] extensions = OperatingSystem.IsWindows() && !Path.HasExtension(name)
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [""];

        foreach (var place in (folders ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)) {
            foreach (var extension in extensions) {
                var path = Path.Combine(place, name + extension);

                if (File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & Executable) != 0)) {
                    return Path.GetFullPath(path);
                }
            }
        }

        return null;
    }
}
