using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Forth;

public static partial class Words {
    private static WordSet SystemWords() => new("System") {
        // Command line
        ["ARGC", """
            ( -- addr )

            Leaves the address of a variable that holds how many command-line arguments there are, counting the name of Ian's Forth itself.

                ARGC @ .  \ 1

            When you run ians-forth greet.fth Ada, ARGC @ leaves 2 in greet.fth: one for ians-forth and one for Ada.
            The count goes down each time NEXT-ARG or SHIFT-ARGS uses up an argument.

            ARGC isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ARG, NEXT-ARG, SHIFT-ARGS
            """
        ] =
            Constant(State.ArgumentCount),

        ["ARG", """
            ( u -- addr u )

            Leaves one of the command-line arguments as a string.
            0 ARG is the name of Ian's Forth itself, 1 ARG is the first argument after the program's file, and so on.

                0 ARG TYPE  \ ians-forth

            When you run ians-forth greet.fth Ada, 1 ARG leaves Ada in greet.fth.
            It leaves 0 0 if there's no argument with that number.

            When a program ends, Ian's Forth runs any arguments that are left as programs too.
            Use them up with NEXT-ARG or SHIFT-ARGS, or end your program with BYE.

            ARG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NEXT-ARG, ARGC, SHIFT-ARGS
            """
        ] =
            Take((state, index) => {
                long length = 0;
                var address = state.Argument(index) is string argument ? state.Permanent(argument, out length) : 0;

                state.Stack.Push(address, length);
            }),

        ["NEXT-ARG", """
            ( -- addr u )

            Uses up the next command-line argument, and leaves it as a string.
            It leaves 0 0 if there aren't any left.

                : GREET ( -- )  NEXT-ARG DUP IF ." Hello, " TYPE ELSE 2DROP ." Hello!" THEN ;
                GREET  \ Hello!

            When you run ians-forth greet.fth Ada, and greet.fth uses GREET, it prints Hello, Ada.
            Each time, the argument after the one it used up becomes 1 ARG.

            When a program ends, Ian's Forth runs any arguments that are left as programs too, so use up all the arguments that are meant for your program.

            NEXT-ARG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ARG, ARGC, SHIFT-ARGS
            """
        ] =
            new(state => {
                long length = 0;
                var address = state.NextArgument() is string argument ? state.Permanent(argument, out length) : 0;

                state.Stack.Push(address, length);
                return Result.Ok;
            }),

        ["SHIFT-ARGS", """
            ( -- )

            Uses up the next command-line argument without leaving it, so that the one after it becomes 1 ARG.
            It does nothing if there aren't any left.

                SHIFT-ARGS ARGC @ .  \ 1

            SHIFT-ARGS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NEXT-ARG, ARG, ARGC
            """
        ] =
            new(state => {
                state.NextArgument();
                return Result.Ok;
            }),

        // Operating system
        ["GETENV", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the value of the environment variable whose name is in the string.
            It leaves an empty string if there isn't one with that name.

                S" PATH" GETENV NIP 0> .  \ -1
                S" NO-SUCH-VARIABLE" GETENV NIP .  \ 0

            Environment variables are settings that every program can read, such as PATH, which lists the folders where the operating system looks for commands.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            GETENV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, ARG
            """
        ] =
            Text((state, name) => {
                if (state.Transient(name.Length > 0 ? Environment.GetEnvironmentVariable(name) : "", out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);
                return Result.Ok;
            }),

        ["SETENV", """
            ( addr1 u1 addr2 u2 -- )

            Sets the environment variable named by the second string to the first string.

                S" Ada" S" GREETING_NAME" SETENV
                S" GREETING_NAME" GETENV TYPE  \ Ada
                S" echo Hello, $GREETING_NAME" SYSTEM  \ Hello, Ada

            It takes the value first and then the name, as ! takes the value and then the address.
            Commands that SYSTEM, SH-GET and OPEN-PIPE run see the new value too, so a program can pass them a setting without putting it in the command, where the shell would read it.
            On Windows, cmd writes the variable as %GREETING_NAME% instead.

            An empty value removes the variable:

                S" " S" GREETING_NAME" SETENV
                S" GREETING_NAME" GETENV NIP .  \ 0

            It only changes the variables of Ian's Forth and the commands it runs, not those of the shell that started it.
            It throws exception -24 if the name is empty or has = in it.

            SETENV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GETENV, SYSTEM, SH-GET
            """
        ] =
            Regions((state, value, valueLength, address, nameLength) => {
                var name = ReadText(state, address, nameLength).ToString();

                if (name.Length == 0 || name.AsSpan().IndexOfAny('=', '\0') >= 0) {
                    return Errors.Argument($"Requires the name of an environment variable, without = in it, not {(name.Length == 0 ? "an empty string" : name)}.");
                }

                var text = ReadText(state, value, valueLength);

                Environment.SetEnvironmentVariable(name, text.IsEmpty ? null : text.ToString());

                return Result.Ok;
            }),

        ["SYSTEM", """
            ( addr u -- )

            Runs a command, as if it had been typed into the operating system's command line, and waits for it to finish.

                S" echo Hello" SYSTEM  \ Hello

            The command runs in sh on Linux and macOS, and in cmd on Windows.
            Afterwards, $? leaves the command's exit status, which is usually 0 if it worked:

                S" exit 3" SYSTEM $? .  \ 3

            Use SH-GET instead to keep what the command prints as a string, and RUN to run a program without a shell, so that nothing needs quoting.
            Other tasks take turns while the command runs.

            SYSTEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SH-GET, RUN, OPEN-PIPE, $?, GETENV, BYE
            """
        ] =
            Text((state, command) => {
                var start = Shell(command);

                start.RedirectStandardOutput = !state.Output.IsConsole;

                if (Launch(state, start, command, out var process) is Error error) {
                    return error;
                }

                using var stream = new ProgramStream(process, state.Scheduler, reading: true, writing: false);

                try {
                    if (start.RedirectStandardOutput) {
                        using var reader = new StreamReader(stream, leaveOpen: true);
                        Span<char> buffer = stackalloc char[4096];

                        for (var count = reader.Read(buffer); count > 0; count = reader.Read(buffer)) {
                            state.Output.Write(buffer[..count]);
                        }
                    }

                    state.CommandStatus = stream.Finish();
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                return Result.Ok;
            }),

        ["SH-GET", """
            ( addr1 u1 -- addr2 u2 )

            Runs a command, waits for it to finish, and leaves what it printed as a string.

                S" echo Hello" SH-GET TYPE  \ Hello

            The command runs in sh on Linux and macOS, and in cmd on Windows, as it does for SYSTEM.
            Afterwards, $? leaves the command's exit status.
            The string usually ends with a line break, because most commands print one at the end.
            What the command prints to standard error still goes to the screen.
            Other tasks take turns while the command runs.

            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it:

                S" echo Hello" SH-GET  2DUP TYPE  DROP FREE THROW  \ Hello

            In Gforth, the string lasts until the next SH-GET instead, so Gforth programs don't use FREE on it.

            SH-GET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, RUN, $?, OPEN-PIPE, FREE
            """
        ] =
            Text((state, command) => Collect(state, Shell(command), command, input: null, errors: false)),

        ["SH-QUOTE", """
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

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            SH-QUOTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, SH-GET, RUN, FORMAT
            """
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
            CLOSE-PIPE leaves the exit status of a pipe's command itself, so it doesn't change $?.

            $? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, SH-GET, RUN, CLOSE-PIPE
            """
        ] =
            new(state => {
                state.Stack.Push(state.CommandStatus);
                return Result.Ok;
            }),

        ["OPEN-PIPE", """
            ( addr u n1 -- n2 ior )

            Starts a command, and leaves a number n2 that stands for a pipe to it, which the file words can use like a file.

            With R/O for n1, reading from the pipe reads what the command prints:

                S" echo Hello" R/O OPEN-PIPE THROW VALUE GREETING
                PAD 80 GREETING READ-LINE THROW DROP PAD SWAP TYPE  \ Hello
                GREETING CLOSE-PIPE THROW .  \ 0

            With W/O, what you write to the pipe is what the command reads from its standard input:

                S" sort" W/O OPEN-PIPE THROW VALUE SORTER
                S" pear" SORTER WRITE-LINE THROW
                S" apple" SORTER WRITE-LINE THROW
                SORTER CLOSE-PIPE THROW DROP  \ apple
                \ pear

            When you've finished, close the pipe with CLOSE-PIPE, which waits for the command to finish and leaves its exit status.
            CLOSE-FILE closes it too, but doesn't leave the exit status.

            The command runs in sh on Linux and macOS, and in cmd on Windows, as it does for SYSTEM.
            Add BIN after R/O or W/O to read or write bytes instead of text.
            It doesn't work with R/W, but OPEN-PROGRAM does.
            The ior is 0 if it worked or -69 if it didn't, so you can use THROW after it.
            A command that doesn't exist still opens, because the shell starts, and then CLOSE-PIPE leaves an exit status that isn't 0.
            Other tasks take turns while reading or writing waits for the command.

            OPEN-PIPE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-PIPE, OPEN-PROGRAM, SH-GET, SYSTEM, READ-LINE, WRITE-LINE
            """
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

                if ((method & ~Binary) is not (ReadOnly or WriteOnly)) {
                    stateStack.Push(0, -69);
                    return Result.Ok;
                }

                var command = ReadText(state, address, length).ToString();

                return Pipe(state, Shell(command), command, method, failure: -69);
            }),

        ["CLOSE-PIPE", """
            ( n1 -- n2 ior )

            Closes a pipe that OPEN-PIPE opened, waits for its command to finish, and leaves the command's exit status n2.
            The exit status is usually 0 if the command worked, and some other number if it didn't.
            The ior is 0 if it worked or -62 if it didn't.

                S" exit 3" R/O OPEN-PIPE THROW CLOSE-PIPE THROW .  \ 3

            If you close a pipe that you're reading from before the command has finished printing, the command usually stops early.
            It closes a program that OPEN-PROGRAM started in the same way.

            CLOSE-PIPE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-PIPE, OPEN-PROGRAM, CLOSE-FILE, $?
            """
        ] =
            Take((state, id) => {
                try {
                    if (state.TryGetFile(id, out var channel) && channel is PipeChannel pipe && state.CloseFile(id)) {
                        state.Stack.Push(pipe.Status, 0);
                    }
                    else {
                        state.Stack.Push(0, -62);
                    }
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                return Result.Ok;
            }),

        ["RUN", """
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
            Other tasks take turns while the program runs.

            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it:

                S" echo" S" Hello" 2 RUN  2DUP TYPE  DROP FREE THROW  \ Hello

            RUN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RUN-WITH, RUN-ERRORS, OPEN-PROGRAM, SH-GET, $?
            """
        ] =
            new(state => PopProgram(state, 0, out var start, out var name) is Error error ? error : Collect(state, start, name, input: null, errors: false)),

        ["RUN-WITH", """
            ( addr u addr1 u1 ... addrn un n -- addr2 u2 )

            Runs a program with the string addr u as its standard input, waits for it to finish, and leaves what it printed as a string.
            The first of the n strings is the program's name, and the rest are its arguments, as for RUN.

                S\" pear\napple\n" S" sort" 1 RUN-WITH TYPE  \ apple
                \ pear

            It's how a program hands text to a tool such as sort or jq and reads the answer.
            The text goes to the program as UTF-8, as WRITE-FILE writes it.
            Afterwards, $? leaves the program's exit status.
            It throws exception -291 if it can't find the program or start it.

            The string it leaves is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.

            RUN-WITH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RUN, OPEN-PROGRAM, FREE, $?
            """
        ] =
            new(state => {
                if (PopProgram(state, 2, out var start, out var name) is Error error) {
                    return error;
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var input = new MemoryStream();

                new StreamChannel(input, binary: false).Write(state.Memory.Span(address, length));

                return Collect(state, start, name, input.ToArray(), errors: false);
            }),

        ["RUN-ERRORS", """
            ( addr1 u1 ... addrn un n -- addr u addr2 u2 )

            Runs a program as RUN does, and leaves what it printed to standard error as a second string, addr2 u2, instead of showing it.

                S" sh" S" -c" S" echo Done; echo Oops >&2" 3 RUN-ERRORS
                ." Errors: " TYPE ." Output: " TYPE  \ Errors: Oops
                \ Output: Done

            Use it when the errors are part of the answer, such as a compiler's messages, or to keep a program's progress reports off the screen.
            Afterwards, $? leaves the program's exit status.
            It throws exception -291 if it can't find the program or start it.

            Both strings are in memory reserved by ALLOCATE, so give them back with FREE when you've finished with them.

            RUN-ERRORS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RUN, RUN-WITH, $?
            """
        ] =
            new(state => PopProgram(state, 0, out var start, out var name) is Error error ? error : Collect(state, start, name, input: null, errors: true)),

        ["OPEN-PROGRAM", """
            ( addr1 u1 ... addrn un n fam -- fileid ior )

            Starts a program, and leaves a file id for talking to it while it runs.
            The first of the n strings is the program's name, and the rest are its arguments, as for RUN.

            With R/W for fam, writing to the file id writes to the program's standard input, and reading from it reads what the program prints:

                S" sort" 1 R/W OPEN-PROGRAM THROW VALUE SORTER
                S" pear" SORTER WRITE-LINE THROW
                S" apple" SORTER WRITE-LINE THROW
                SORTER CLOSE-INPUT
                PAD 80 SORTER READ-LINE THROW DROP PAD SWAP TYPE  \ apple
                SORTER CLOSE-PIPE THROW .  \ 0

            CLOSE-INPUT tells the program that its input has ended, which a program such as sort waits for before it prints anything.
            What the program prints is read as it comes, so you can write as much as you like before reading without the two waiting for each other.

            With R/O, the file id only reads, and the program reads Ian's Forth's own standard input, as OPEN-PIPE's commands do.
            With W/O, it only writes, and what the program prints goes to the screen.
            Add BIN to read or write bytes instead of text.

            When you've finished, close it with CLOSE-PIPE, which waits for the program to finish and leaves its exit status.
            CLOSE-FILE closes it too, but doesn't leave the exit status.
            The ior is 0 if it worked, -291 if the program can't be found or started, or -69 if fam isn't one of these.
            Other tasks take turns while reading or writing waits for the program.

            OPEN-PROGRAM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-INPUT, CLOSE-PIPE, RUN, OPEN-PIPE, READ-LINE, WRITE-LINE
            """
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

                    stateStack.Push(0, Errors.StartFailed);
                    return Result.Ok;
                }

                if ((method & ~Binary) is not (ReadOnly or WriteOnly or ReadWrite)) {
                    stateStack.Push(0, -69);
                    return Result.Ok;
                }

                return Pipe(state, start, name, method, failure: Errors.StartFailed);
            }),

        ["CLOSE-INPUT", """
            ( fileid -- )

            Closes the standard input of a program that OPEN-PROGRAM started, so the program sees that its input has ended.

                S" tr" S" a-z" S" A-Z" 3 R/W OPEN-PROGRAM THROW VALUE SHOUTER
                S" hello" SHOUTER WRITE-LINE THROW
                SHOUTER CLOSE-INPUT
                PAD 80 SHOUTER READ-LINE THROW DROP PAD SWAP TYPE  \ HELLO
                SHOUTER CLOSE-PIPE THROW DROP

            A program that reads to the end of its input before it prints anything, such as sort, waits until then.
            The file id still reads what the program prints, until CLOSE-PIPE closes it.
            Closing the input again does nothing, and it throws exception -62 if fileid isn't a program's.

            CLOSE-INPUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-PROGRAM, CLOSE-PIPE, OPEN-PIPE
            """
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var channel) || channel is not PipeChannel pipe) {
                    return new Error(-62, "Requires a file id from OPEN-PROGRAM.");
                }

                pipe.CloseInput();

                return Result.Ok;
            }),

        ["(BYE)", """
            ( n -- )

            Leaves Ian's Forth with n as its exit status, which tells whatever started it whether it worked.
            An exit status of 0 means that it worked, and any other number means that something went wrong.

                : NAME-ARG ( -- addr u )
                  NEXT-ARG DUP 0= IF  S" Usage: ians-forth greet.fth NAME" STDERR WRITE-LINE THROW  1 (BYE)  THEN ;

            When you run ians-forth greet.fth without a name, and greet.fth uses NAME-ARG, it explains how to use it on standard error and leaves with exit status 1.
            A shell script can check the exit status with $? or if.

            BYE leaves with exit status 0, and an error that isn't caught leaves with 1.
            On Linux and macOS, the exit status is from 0 to 255, so only the lowest 8 bits of n are kept.

            (BYE) isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BYE, NEXT-ARG, STDERR
            """
        ] =
            Take((_, status) => new Bye((int)status)),

        ["EXCEPTION", """
            ( addr u -- n )

            Leaves a new exception number for THROW, with the string as its message.

                S" Requires an age of 0 or more." EXCEPTION CONSTANT BAD-AGE
                : CHECK-AGE ( n -- n )  DUP 0< IF BAD-AGE THROW THEN ;
                -5 ' CHECK-AGE CATCH BAD-AGE = .  \ -1

            When nothing catches it, the message is what's printed, as for Forth's own exceptions, so the error above prints Requires an age of 0 or more.
            CATCH can tell it apart from every other exception, because each one gets a number of its own.

            The numbers start at -2048 and go down, as in Gforth, so they never clash with Forth's own exceptions or the positive ones a program picks itself.

            EXCEPTION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: THROW, CATCH, ABORT"
            """
        ] =
            Text((state, message) => {
                state.Exceptions.Add(message);
                state.Stack.Push(Errors.FirstException - state.Exceptions.Count + 1);

                return Result.Ok;
            }),

        // Standard streams
        ["STDIN", """
            ( -- n )

            Leaves the number that stands for standard input, so the file words can read from it as if it were a file.
            Standard input is whatever is piped into Ian's Forth, or the keyboard if nothing is.

                : SHOUT ( -- )  BEGIN PAD 80 STDIN READ-LINE THROW WHILE  PAD SWAP TYPE ." !" CR  REPEAT DROP ;
                SHOUT

            When you run echo Hello | ians-forth shout.fth, and shout.fth uses SHOUT, it prints Hello! and then stops at the end of the input.
            KEY and ACCEPT read from standard input too, so they can be mixed with READ-LINE and READ-FILE.
            CLOSE-FILE leaves it open.

            STDIN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STDOUT, STDERR, EACH-LINE, SLURP-FID, READ-LINE, ACCEPT
            """
        ] =
            Constant(State.StandardInput),

        ["STDOUT", """
            ( -- n )

            Leaves the number that stands for standard output, so the file words can write to it as if it were a file.
            Standard output is the screen, unless the output of Ian's Forth is piped somewhere else.

                S" Hello" STDOUT WRITE-LINE THROW  \ Hello

            TYPE and . print to standard output too, so a word that writes to a file can print to the screen instead:

                : GREET-TO ( n -- )  S" Hello" ROT WRITE-LINE THROW ;
                STDOUT GREET-TO  \ Hello

            OUTFILE-EXECUTE and >STRING-EXECUTE send what TYPE and . print somewhere else, but what's written to STDOUT still goes to standard output.
            CLOSE-FILE leaves it open.

            STDOUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STDERR, STDIN, WRITE-LINE, TYPE, OUTFILE-EXECUTE
            """
        ] =
            Constant(State.StandardOutput),

        ["STDERR", """
            ( -- n )

            Leaves the number that stands for standard error, which is where a program reports problems.
            It's shown on the screen like standard output, but stays separate when standard output is piped into a file or another program.

                S" Something went wrong" STDERR WRITE-LINE THROW  \ Something went wrong

            CLOSE-FILE leaves it open.

            STDERR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STDOUT, STDIN, WRITE-LINE
            """
        ] =
            Constant(State.StandardError),

        ["OUTFILE-EXECUTE", """
            ( i*x xt fileid -- j*x )

            Runs the word with the execution token xt, and sends everything that it prints to the file instead of the screen.

                : GREET ( -- )  ." Hello, " ." world" CR ;
                S" greeting.txt" W/O CREATE-FILE THROW  ' GREET OVER OUTFILE-EXECUTE  CLOSE-FILE THROW
                S" greeting.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello, world

            Every word that prints goes to the file, such as TYPE, EMIT, CR, ., F. and .S, and so does what commands run by SYSTEM print.
            The file can also be a pipe from OPEN-PIPE, a socket, or a string from $>FILE.
            CR ends a line with a single line feed, as WRITE-LINE does.

            Afterwards, printing goes back to where it went before, even if the word throws an exception, so a word run by OUTFILE-EXECUTE can use OUTFILE-EXECUTE or >STRING-EXECUTE itself.
            Only the task that runs it is redirected, so other tasks keep printing to the screen.
            Colors, styles and cursor words such as AT-XY and PAGE do nothing while printing goes to a file.
            Error messages and warnings still go to the screen, and so does what's written to STDOUT or STDERR with WRITE-FILE.

            It throws exception -37 if the file isn't open for writing, or if writing to it fails.

            OUTFILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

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

                if (!state.TryGetFile(id, out var channel)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                if (!channel.CanWrite) {
                    return new Error(Errors.FileError, "Requires a file that's open for writing.");
                }

                return Redirected(state, word, new Redirection(state, channel));
            }),

        [">STRING-EXECUTE", """
            ( i*x xt -- j*x addr u )

            Runs the word with the execution token xt, and leaves everything that it printed as a string instead of printing it.

                : GREET ( -- )  ." Hello, " ." world" ;
                ' GREET >STRING-EXECUTE  2DUP UPPER TYPE  DROP FREE THROW  \ HELLO, WORLD

            It catches everything that OUTFILE-EXECUTE would send to a file, and works the same way afterwards and with tasks, colors and errors.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it, as in Gforth.
            It throws exception -59 if the string would be too long.

            >STRING-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OUTFILE-EXECUTE, TABULATE, FREE
            """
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

        ["TIMEOUT-EXECUTE", """
            ( i*x u xt -- j*x )

            Runs the word with the execution token xt, and stops it with exception -292 if it hasn't finished within u milliseconds.

                : SPIN ( -- )  BEGIN AGAIN ;
                : TRY-SPIN ( -- )  50 ['] SPIN TIMEOUT-EXECUTE ;
                ' TRY-SPIN CATCH .  \ -292

            The limit stops xt wherever Ctrl+C would: each time a loop in a definition goes round, and while it waits for MS, KEY, a command, a program, a socket, an HTTP request or a serial port.
            It stops a program that RUN or SYSTEM started too.
            The regex words, such as MATCH?, stop when the time is up, so a pattern that would backtrack for ever stops as well.
            Built-in words that run long without waiting, such as SORT on millions of numbers, finish first.

            Ctrl+C throws -28 instead, so CATCH can tell the two apart.
            Once the time is up, everything in xt that loops or waits throws -292, even after xt catches it, until TIMEOUT-EXECUTE finishes.

            Limits nest, and the nearest one wins, so an inner limit can't give xt more time than an outer one allows.
            Each task has its own limits.
            The time counts while other tasks take their turns, since a limit is a deadline rather than a share of the task's own time.

            TIMEOUT-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CATCH, EXECUTE, MS, HTTP-TIMEOUT, RUN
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

                var perMillisecond = Stopwatch.Frequency / 1000;
                var limit = (long)Math.Min((ulong)stateStack.Pop(), (ulong)(long.MaxValue / 4 / perMillisecond));
                var job = state.Scheduler.Current;
                var previous = job.Deadline;

                job.Deadline = Math.Min(previous, Stopwatch.GetTimestamp() + limit * perMillisecond);

                using var timer = new Timer(static target => ((State)target!).Wake(), state, TimeSpan.FromMilliseconds(Math.Min(limit, uint.MaxValue - 1)), Timeout.InfiniteTimeSpan);

                try {
                    return word.Call(state);
                }
                finally {
                    job.Deadline = previous;
                    state.Settle(Scheduler.Expired(job));
                }
            }),

        // Whole files
        ["SLURP-FILE", """
            ( addr1 u1 -- addr2 u2 )

            Reads the whole file with the name in the string, and leaves what's in it as a string.

                S\" One\nTwo\n" S" example.txt" SPIT-FILE
                S" example.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ One
                \ Two

            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            It reads the file as UTF-8 text, as READ-FILE does when the file was opened without BIN.
            It throws exception -38 if there's no file with that name, or -37 if it can't read it.

            SLURP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SPIT-FILE, SLURP-FID, EACH-LINE, FREE
            """
        ] =
            Text((state, name) => {
                try {
                    using var stream = new FileStream(name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    return Slurp(state, new StreamChannel(stream, binary: false));
                }
                catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
                    return new Error(Errors.MissingFile, $"File not found: {name}");
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return new Error(Errors.FileError, $"Unable to read {name}: {exception.Message}");
                }
            }),

        ["SPIT-FILE", """
            ( addr1 u1 addr2 u2 -- )

            Writes the first string to the file named by the second, replacing everything that was in it.
            If there's no file with that name, it makes one.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello

            It writes the string as UTF-8 text.
            It doesn't add a line break at the end, so put one in the string with S\" if you want one.
            It throws exception -37 if it can't write the file.

            SPIT-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SLURP-FILE, WRITE-FILE, CREATE-FILE
            """
        ] =
            Regions((state, text, length, address, nameLength) => {
                var name = ReadText(state, address, nameLength).ToString();

                try {
                    using var stream = new FileStream(name, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                    new StreamChannel(stream, binary: false).Write(state.Memory.Span(text, length));

                    return Result.Ok;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return new Error(Errors.FileError, $"Unable to write {name}: {exception.Message}");
                }
            }),

        ["SLURP-FID", """
            ( n -- addr u )

            Reads the rest of an open file, and leaves it as a string.
            The number n stands for the file, and comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE SLURP-FID  2DUP TYPE  DROP FREE THROW  \ Hello
                EXAMPLE CLOSE-FILE THROW

            STDIN SLURP-FID reads everything that's piped into Ian's Forth.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            It reads text, or bytes if the file was opened with BIN.
            It throws exception -37 if it can't read the file.

            SLURP-FID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SLURP-FILE, EACH-LINE, STDIN, FREE
            """
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var channel)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                try {
                    return Slurp(state, channel);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (IOException exception) {
                    return new Error(Errors.FileError, $"Unable to read the file: {exception.Message}");
                }
                catch (NotSupportedException) {
                    return new Error(Errors.FileError, "Unable to read the file.");
                }
            }),

        ["EACH-LINE", """
            ( n xt -- )

            Reads the rest of an open file a line at a time, and runs the word with the execution token xt on each line.
            The number n stands for the file, and comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.
            The word gets the line as a string, without the end of the line, so it takes ( addr u -- ).

                S\" One\nTwo\n" S" example.txt" SPIT-FILE
                : .LINE ( addr u -- )  TYPE ." !" SPACE ;
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE ' .LINE EACH-LINE  \ One! Two!
                EXAMPLE CLOSE-FILE THROW

            In a definition, a quotation can be the word, right where it's used:

                : .LINES ( n -- )  [: TYPE ." ?" SPACE ;] EACH-LINE ;
                S" example.txt" R/O OPEN-FILE THROW TO EXAMPLE
                EXAMPLE .LINES  \ One? Two?
                EXAMPLE CLOSE-FILE THROW

            The word can also use what's under the string on the stack, so this counts the lines that are piped into Ian's Forth:

                : COUNT-LINE ( n1 addr u -- n2 )  2DROP 1+ ;
                : COUNT-LINES ( -- n )  0 STDIN ['] COUNT-LINE EACH-LINE ;

            When you run ians-forth count.fth < notes.txt, and count.fth uses COUNT-LINES ., it prints how many lines notes.txt has.

            The string only lasts until the word finishes, because EACH-LINE uses the same memory for the next line.
            Copy it with MOVE if you need it for longer.
            It throws exception -37 if it can't read the file.

            EACH-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-LINE, SLURP-FID, STDIN, MOVE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var token = stateStack.Pop();
                var id = stateStack.Pop();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                if (!state.TryGetFile(id, out var channel)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                var memory = state.Memory;
                var capacity = 256L;

                memory.TryAllocate(capacity, out var line);

                try {
                    var code = channel.Read();

                    while (code >= 0) {
                        var length = 0L;

                        for (; code is >= 0 and not ('\n' or '\r'); code = channel.Read()) {
                            if (length == capacity && !memory.TryResize(line, capacity *= 2)) {
                                return Errors.Thrown(-59);
                            }

                            memory[line + length++] = code;
                        }

                        if (code == '\r' && channel.Peek() == '\n') {
                            channel.Read();
                        }

                        stateStack.Push(line, length);

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }

                        if (code >= 0) {
                            code = channel.Read();
                        }
                    }

                    return Result.Ok;
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (IOException exception) {
                    return new Error(Errors.FileError, $"Unable to read the file: {exception.Message}");
                }
                catch (NotSupportedException) {
                    return new Error(Errors.FileError, "Unable to read the file.");
                }
                finally {
                    memory.TryFree(line);
                }
            }),
        ["S>FILE", """
            ( addr u -- n )

            Leaves a number n that stands for a file that reads a copy of the string, so the words that read files read the string too.

                S\" name,born\nAda,1815\nGrace,1906\n" S>FILE VALUE PEOPLE
                : .ROW ( addr1 u1 addr2 u2 2 -- )  DROP 2SWAP TYPE ." : " TYPE CR ;
                PEOPLE ' .ROW EACH-ROW
                \ name: born
                \ Ada: 1815
                \ Grace: 1906
                PEOPLE CLOSE-FILE THROW

            It works with READ-LINE, READ-FILE, EACH-LINE, EACH-ROW, SLURP-FID, COPY-FID and OPEN-GUNZIP, so they read text from HTTP-GET or SH-GET as they read a file.
            FILE-POSITION, REPOSITION-FILE and FILE-SIZE count characters, from 0 at the start of the string.
            It gives the characters as they are, so it reads text, and the bytes from HEX> or BASE64>, alike.
            Writing to it fails with the usual ior, and INCLUDE-FILE throws exception -37, so use EVALUATE to run a string instead.
            Since it reads a copy, the string can change or be given back with FREE straight away.
            CLOSE-FILE gives back the copy.

            S>FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $>FILE, EACH-LINE, EACH-ROW, READ-LINE, CLOSE-FILE
            """
        ] =
            Region((state, address, length) => {
                state.Stack.Push(state.OpenFile(new StringChannel(state.Memory.Span(address, length).ToArray())));

                return Result.Ok;
            }),

        ["$>FILE", """
            ( $addr -- n )

            Leaves a number n that stands for a file that adds what's written to it to the end of the string in the variable at $addr, as $+! does.

                VARIABLE REPORT
                REPORT $>FILE VALUE OUT
                S" one" OUT WRITE-LINE THROW
                S" two" OUT WRITE-LINE THROW
                OUT CLOSE-FILE THROW
                REPORT $@ TYPE
                \ one
                \ two

            Words that print go into the string when OUTFILE-EXECUTE sends them there:

                VARIABLE CSV-TEXT
                : .PERSON ( addr1 u1 addr2 u2 -- )  2SWAP .QUOTED-CSV  CSV-SEPARATOR EMIT  .QUOTED-CSV CR ;
                : .PEOPLE ( -- )  S" Hopper, Grace" S" 1906" .PERSON  S" Lovelace, Ada" S" 1815" .PERSON ;
                CSV-TEXT $>FILE VALUE CSV
                ' .PEOPLE CSV OUTFILE-EXECUTE  CSV CLOSE-FILE THROW
                CSV-TEXT $@ TYPE
                \ "Hopper, Grace","1906"
                \ "Lovelace, Ada","1815"

            It keeps the characters as they're written, so it works for text and bytes alike.
            CLOSE-FILE leaves the string in the variable, so give it back with $FREE when you've finished with it.
            Reading from it, or asking for its position or size, fails with the usual ior.

            $>FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>FILE, $+!, $@, $FREE, OUTFILE-EXECUTE, WRITE-FILE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var variable = state.Stack.Pop();

                if (!state.Memory.Contains(variable)) {
                    return Errors.Address();
                }

                if (GetStringBuffer(state, variable, out _, out _) is Error error) {
                    return error;
                }

                state.Stack.Push(state.OpenFile(new AppendChannel(text => StoreString(state, variable, text.ToArray(), append: true))));

                return Result.Ok;
            }),

        ["COPY-FID", """
            ( n1 n2 -- ior )

            Copies the rest of the open file n1 into the open file n2.
            The ior is 0 if it worked or -290 if it didn't.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE STDOUT COPY-FID THROW  \ Hello
                EXAMPLE CLOSE-FILE THROW

            Either file can be a socket, a pipe from OPEN-PIPE, or a string from S>FILE or $>FILE, so it saves a download to a file, or sends a file down a socket, without a loop.
            It copies characters as it reads them, so text stays text, and bytes stay as they are when both files were opened with BIN.
            It doesn't close either file.

            COPY-FID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COPY-FILE, SLURP-FID, S>FILE, $>FILE, STDOUT
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var target = stateStack.Pop();
                var source = stateStack.Pop();

                if (!state.TryGetFile(source, out var from) || !state.TryGetFile(target, out var to)) {
                    stateStack.Push(Errors.CopyFidFailed);
                    return Result.Ok;
                }

                try {
                    if (from is StreamChannel input && to is StreamChannel output && input.Binary == output.Binary) {
                        var bytes = new byte[1 << 16];

                        for (var read = input.ReadBytes(bytes); read > 0; read = input.ReadBytes(bytes)) {
                            output.WriteBytes(bytes.AsSpan(0, read));
                        }
                    }
                    else {
                        var codes = new long[4096];
                        var ended = false;

                        while (!ended) {
                            var count = 0;

                            while (count < codes.Length) {
                                var code = from.Read();

                                if (code < 0) {
                                    ended = true;
                                    break;
                                }

                                codes[count++] = code;

                                if (from is StreamChannel { Buffered: false }) {
                                    break;
                                }
                            }

                            if (count > 0) {
                                to.Write(codes.AsSpan(0, count));
                            }
                        }
                    }

                    stateStack.Push(0);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException) {
                    stateStack.Push(Errors.CopyFidFailed);
                }

                return Result.Ok;
            }),

        // Files and folders
        ["GET-DIR", """
            ( addr1 u1 -- addr2 u2 )

            Puts the name of the current folder in the buffer at addr1, which has room for u1 characters, and leaves it as a string.
            It leaves 0 0 if the name doesn't fit.

                S" notes" MAKE-DIR THROW  S" notes" SET-DIR THROW
                PAD 256 GET-DIR  + 5 -  5 TYPE  \ notes
                S" .." SET-DIR THROW

            PAD 256 GET-DIR TYPE prints the whole name, such as /home/ada/notes.
            File names that aren't full paths, such as notes.txt or data/notes.txt, are in the current folder.
            It starts as the folder where you ran ians-forth, and SET-DIR changes it.

            GET-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-DIR, OPEN-DIR, PAD
            """
        ] =
            Region((state, address, capacity) => {
                try {
                    var fits = TryPlace(state, address, capacity, Environment.CurrentDirectory, out var length);
                    state.Stack.Push(fits ? address : 0, fits ? length : 0);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    state.Stack.Push(0, 0);
                }
            }),

        ["SET-DIR", """
            ( addr u -- ior )

            Changes the current folder to the one with the name in the string.
            The ior is 0 if it worked or -262 if it didn't.

                S" notes" MAKE-DIR THROW
                S" Hello" S" notes/hello.txt" SPIT-FILE
                S" notes" SET-DIR THROW
                S" hello.txt" FILE-EXISTS? .  \ -1
                S" .." SET-DIR THROW

            After it, every word that takes a file name, such as OPEN-FILE, looks for names that aren't full paths in the new folder.
            INCLUDED and INCLUDE still look in the folder of the file that uses them first, so the files of a program can find each other.
            Commands that SYSTEM, SH-GET and OPEN-PIPE run start in the new folder too.
            Blocks stay in blocks.blk in the folder where Ian's Forth was started.

            SET-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GET-DIR, MAKE-DIR, INCLUDED
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(() => Directory.SetCurrentDirectory(name), Errors.SetDirFailed));
                return Result.Ok;
            }),

        ["OPEN-DIR", """
            ( addr u -- n ior )

            Opens the folder with the name in the string, so READ-DIR can read the names of the files and folders in it.
            The number n stands for the folder until CLOSE-DIR closes it.
            The ior is 0 if it worked or -263 if it didn't.

                S" letters" MAKE-DIR THROW
                S" Bee" S" letters/b.txt" SPIT-FILE
                S" Ant" S" letters/a.txt" SPIT-FILE
                S" letters" OPEN-DIR THROW VALUE LETTERS
                PAD 256 LETTERS READ-DIR THROW DROP  PAD SWAP TYPE  \ a.txt
                LETTERS CLOSE-DIR THROW

            It reads all the names when it opens the folder, so READ-DIR doesn't see files made after that.
            The names are sorted by the numbers of their characters, so B.txt comes before a.txt.

            OPEN-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-DIR, CLOSE-DIR, GLOB
            """
        ] =
            Text((state, name) => {
                try {
                    var entries = new DirectoryInfo(name).GetFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false })
                        .Select(entry => entry.Name)
                        .Order(StringComparer.Ordinal);

                    state.Stack.Push(state.OpenFolder(new Queue<string>(entries)), 0);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(0, Errors.OpenDirFailed);
                }

                return Result.Ok;
            }),

        ["READ-DIR", """
            ( addr u1 n -- u2 flag ior )

            Reads the name of the next file or folder in the folder that n stands for, which came from OPEN-DIR.
            It puts the name in the buffer at addr, which has room for u1 characters, and leaves its length u2 and true.
            When there are no more names, it leaves 0 and false.
            The ior is 0 if it worked or -264 if it didn't.

                S" fruit" MAKE-DIR THROW
                S" fruit/apples" MAKE-DIR THROW
                S" Ripe" S" fruit/pear.txt" SPIT-FILE
                : .NAMES ( n -- )  BEGIN  PAD 256 2 PICK READ-DIR THROW  WHILE  PAD SWAP TYPE SPACE  REPEAT  2DROP ;
                S" fruit" OPEN-DIR THROW  DUP .NAMES  \ apples pear.txt
                CLOSE-DIR THROW

            If the name doesn't fit, it puts as much as fits in the buffer, and leaves u1, true and -264.
            The next READ-DIR reads the same name again, so you can try again with a bigger buffer.
            The names don't include . and .., which some other Forths give for the folder itself and the folder it's in.

            READ-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DIR, CLOSE-DIR, DIR-EXISTS?
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var id = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var capacity)) {
                    return Errors.Range();
                }

                if (!state.TryGetFolder(id, out var entries)) {
                    stateStack.Push(0, 0, Errors.ReadDirFailed);
                }
                else if (!entries.TryPeek(out var name)) {
                    stateStack.Push(0, 0, 0);
                }
                else if (TryPlace(state, address, capacity, name, out var length)) {
                    entries.Dequeue();
                    stateStack.Push(length, -1, 0);
                }
                else {
                    stateStack.Push(length, -1, Errors.ReadDirFailed);
                }

                return Result.Ok;
            }),

        ["CLOSE-DIR", """
            ( n -- ior )

            Closes the folder that n stands for, which came from OPEN-DIR.
            The ior is 0 if it worked or -265 if it didn't.

                S" boxes" MAKE-DIR THROW
                S" boxes" OPEN-DIR THROW  DUP CLOSE-DIR .  \ 0
                CLOSE-DIR .  \ -265

            CLOSE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DIR, READ-DIR
            """
        ] =
            Take((state, id) => state.Stack.Push(state.CloseFolder(id) ? 0 : Errors.CloseDirFailed)),

        ["MAKE-DIR", """
            ( addr u -- ior )

            Makes a folder with the name in the string, along with any folders it goes in that aren't there yet.
            The ior is 0 if it worked or -266 if it didn't.

                S" reports/2026/december" MAKE-DIR .  \ 0
                S" reports/2026" DIR-EXISTS? .  \ -1

            The ior is also 0 if the folder is already there, but it's -266 if there's a file with that name.

            MAKE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's MKDIR-PARENTS does the same, but also takes the folder's permissions.

            See also: DELETE-DIR, DIR-EXISTS?, SET-DIR
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(() => Directory.CreateDirectory(name), Errors.MakeDirFailed));
                return Result.Ok;
            }),

        ["DELETE-DIR", """
            ( addr u -- ior )

            Deletes the folder with the name in the string.
            The ior is 0 if it worked or -267 if it didn't.

                S" empty" MAKE-DIR THROW
                S" empty" DELETE-DIR .  \ 0
                S" empty" DELETE-DIR .  \ -267

            It only deletes a folder that's empty, so a wrong name can't delete a whole tree of files.
            Delete what's in it first with DELETE-FILE and DELETE-DIR.

            DELETE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAKE-DIR, DELETE-FILE, GLOB
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(
                    () => {
                        if (!Directory.Exists(name)) {
                            throw new DirectoryNotFoundException();
                        }

                        Directory.Delete(name);
                    },
                    Errors.DeleteDirFailed
                ));

                return Result.Ok;
            }),

        ["DELETE-TREE", """
            ( addr u -- ior )

            Deletes the folder with the name in the string, and everything in it.
            The ior is 0 if it worked or -284 if it didn't.

                S" build/pages" MAKE-DIR THROW
                S" Done" S" build/pages/log.txt" SPIT-FILE
                S" build" DELETE-TREE .  \ 0
                S" build" DIR-EXISTS? .  \ 0

            There's no getting the files back, so check the name first.
            It only deletes folders, so use DELETE-FILE for a file.
            A link to another folder is deleted, but not the files in the folder it points to.
            If something in the folder can't be deleted, it leaves -284, and the files it had already deleted are gone.

            DELETE-TREE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DELETE-DIR, TEMP-DIR, DELETE-FILE
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(
                    () => {
                        if (!Directory.Exists(name)) {
                            throw new DirectoryNotFoundException();
                        }

                        Directory.Delete(name, recursive: true);
                    },
                    Errors.DeleteTreeFailed
                ));

                return Result.Ok;
            }),

        ["FILE-EXISTS?", """
            ( addr u -- flag )

            Leaves true if there's a file with the name in the string, or false if there isn't.

                S" todo.txt" FILE-EXISTS? .  \ 0
                S" Buy milk" S" todo.txt" SPIT-FILE
                S" todo.txt" FILE-EXISTS? .  \ -1

            It leaves false for a folder, so use DIR-EXISTS? to test for a folder, or FILE-STATUS to test for either.

            FILE-EXISTS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIR-EXISTS?, FILE-STATUS
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Flag(File.Exists(name)));
                return Result.Ok;
            }),

        ["DIR-EXISTS?", """
            ( addr u -- flag )

            Leaves true if there's a folder with the name in the string, or false if there isn't.

                S" photos" DIR-EXISTS? .  \ 0
                S" photos" MAKE-DIR THROW
                S" photos" DIR-EXISTS? .  \ -1

            It leaves false for a file, so use FILE-EXISTS? to test for a file, or FILE-STATUS to test for either.

            DIR-EXISTS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-EXISTS?, FILE-STATUS, MAKE-DIR
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Flag(Directory.Exists(name)));
                return Result.Ok;
            }),

        ["COPY-FILE", """
            ( addr1 u1 addr2 u2 -- ior )

            Copies the file named by the first string to a file named by the second.
            The ior is 0 if it worked or -283 if it didn't.

                S" Hello" S" original.txt" SPIT-FILE
                S" original.txt" S" copy.txt" COPY-FILE .  \ 0
                S" copy.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello

            It takes the names in the same order as RENAME-FILE.
            If there's already a file with the second name, the copy replaces it.
            The copy gets the same permissions as the file, as FILE-MODE gives them.

            COPY-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COPY-FID, RENAME-FILE, DELETE-FILE, FILE-MODE
            """
        ] =
            Regions((state, from, fromLength, to, toLength) => {
                var source = ReadText(state, from, fromLength).ToString();
                var target = ReadText(state, to, toLength).ToString();

                state.Stack.Push(Attempt(() => File.Copy(source, target, overwrite: true), Errors.CopyFileFailed));

                return Result.Ok;
            }),

        ["FILE-MODIFIED", """
            ( addr u -- n ior )

            Leaves the time when the file with the name in the string last changed, as Unix time, which NOW leaves too.
            The ior is 0 if it worked or -285 if it didn't.

                S" Hello" S" fresh.txt" SPIT-FILE
                NOW S" fresh.txt" FILE-MODIFIED THROW - 60 < .  \ -1

            With it, a program can do its work again only when a file has changed since it last looked, as make does.
            It works on folders too, which change when a file in them is made, deleted or renamed.

            FILE-MODIFIED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NOW, TIME>S, FILE-STATUS
            """
        ] =
            Text((state, name) => {
                try {
                    if (Path.Exists(name)) {
                        state.Stack.Push(new DateTimeOffset(File.GetLastWriteTimeUtc(name)).ToUnixTimeSeconds(), 0);
                        return Result.Ok;
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }

                state.Stack.Push(0, Errors.FileModifiedFailed);

                return Result.Ok;
            }),

        ["FILE-MODE", """
            ( addr u -- u2 ior )

            Leaves the permissions of the file with the name in the string, as the number that chmod takes.
            The ior is 0 if it worked or -286 if it didn't.

                S" echo Hello" S" hello.sh" SPIT-FILE
                8 BASE !  644 S" hello.sh" SET-FILE-MODE THROW
                S" hello.sh" FILE-MODE THROW .  DECIMAL  \ 644

            The number is usually written in octal, which is base 8, as there.
            Its three digits are for the file's owner, then the owner's group, then everyone else, and each adds up 4 to read the file, 2 to write it and 1 to run it.
            So 644 lets the owner read and write the file, and everyone else only read it.

            On Windows, files only have a read-only setting, so it leaves 444 in octal for a read-only file and 666 for any other.

            FILE-MODE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-FILE-MODE, FILE-STATUS, BASE
            """
        ] =
            Text((state, name) => {
                try {
                    if (Path.Exists(name)) {
                        var mode = OperatingSystem.IsWindows()
                            ? (File.GetAttributes(name) & FileAttributes.ReadOnly) != 0 ? 0x124 : 0x1B6
                            : (long)File.GetUnixFileMode(name);

                        state.Stack.Push(mode, 0);
                        return Result.Ok;
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }

                state.Stack.Push(0, Errors.FileModeFailed);

                return Result.Ok;
            }),

        ["SET-FILE-MODE", """
            ( u addr u2 -- ior )

            Sets the permissions of the file named by the string to u, as chmod does.
            The ior is 0 if it worked or -287 if it didn't.

                S" echo Hello" S" hello.sh" SPIT-FILE
                8 BASE !  755 S" hello.sh" SET-FILE-MODE .  DECIMAL  \ 0
                S" ./hello.sh" SYSTEM  \ Hello

            That turns a script a program wrote into one that can run, as 755 lets everyone read and run it, and only the owner change it.
            FILE-MODE explains the number.
            Only the owner of the file can change its permissions.
            The ior is -287 if u isn't from 0 to 7777 in octal.

            On Windows, files only have a read-only setting, so it makes the file read-only when u doesn't let the owner write to it, and lets anyone write to it otherwise.

            SET-FILE-MODE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-MODE, SYSTEM, BASE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var valid = TryPopRegion(state, out var address, out var length);
                var mode = stateStack.Pop();

                if (!valid) {
                    return Errors.Range();
                }

                var name = ReadText(state, address, length).ToString();

                stateStack.Push(Attempt(
                    () => {
                        if (mode is < 0 or > 0xFFF || !Path.Exists(name)) {
                            throw new IOException();
                        }

                        if (OperatingSystem.IsWindows()) {
                            var attributes = File.GetAttributes(name);

                            File.SetAttributes(name, (mode & 0x80) == 0 ? attributes | FileAttributes.ReadOnly : attributes & ~FileAttributes.ReadOnly);
                        }
                        else {
                            File.SetUnixFileMode(name, (UnixFileMode)mode);
                        }
                    },
                    Errors.SetFileModeFailed
                ));

                return Result.Ok;
            }),

        ["FILENAME-MATCH", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves true if the name in the first string matches the pattern in the second, or false if it doesn't.
            In the pattern, * matches any number of characters, ? matches any one character, and every other character only matches itself.

                S" notes.txt" S" *.txt" FILENAME-MATCH .  \ -1
                S" notes.md" S" *.txt" FILENAME-MATCH .  \ 0
                S" day7.log" S" day?.log" FILENAME-MATCH .  \ -1

            Capital and small letters are different, so *.txt doesn't match NOTES.TXT.
            It only compares strings, so there doesn't need to be a file with the name.

            FILENAME-MATCH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GLOB, READ-DIR
            """
        ] =
            Regions((state, name, nameLength, pattern, patternLength) => {
                var text = ReadText(state, name, nameLength).ToString();

                state.Stack.Push(Flag(Matches(text, ReadText(state, pattern, patternLength))));
                return Result.Ok;
            }),

        ["GLOB", """
            ( addr u xt -- )

            Runs the word with the execution token xt on the name of every file and folder that matches the pattern in the string.
            The word gets each name as a string, so it takes ( addr u -- ).

                S" site/posts" MAKE-DIR THROW
                S" Home" S" site/index.md" SPIT-FILE
                S" Hello" S" site/posts/first.md" SPIT-FILE
                S" Plain" S" site/style.css" SPIT-FILE
                : .NAME ( addr u -- )  TYPE SPACE ;
                S" site/*.md" ' .NAME GLOB  \ site/index.md
                S" site/**/*.md" ' .NAME GLOB  \ site/index.md site/posts/first.md

            In the pattern, * matches any number of characters in a name and ? matches any one, as in FILENAME-MATCH.
            A ** between slashes matches any number of folders, even none, so site/**/*.md finds the .md files in site and in every folder inside it.
            A ** at the end matches everything inside the folder before it.
            Use / between folders, on Windows too.

            It gives the names in sorted order, by the numbers of their characters.
            It finds all of them before it runs the word, so the word can make or delete files.
            A * or ? doesn't match a name that starts with a dot, such as .git, unless the pattern starts with a dot too.
            A ** doesn't go into folders that start with a dot, or follow links to other folders.

            The word can also use what's under the string on the stack, as with EACH-LINE.
            The string only lasts until the word finishes, because GLOB uses the same memory for the next name.

            GLOB isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILENAME-MATCH, OPEN-DIR, EACH-LINE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var token = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var pattern = ReadText(state, address, length).ToString();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                var root = Path.GetPathRoot(pattern) ?? "";
                var segments = pattern[root.Length..].Split(OperatingSystem.IsWindows() ? ['/', '\\'] : ['/'], StringSplitOptions.RemoveEmptyEntries);
                var options = new EnumerationOptions { AttributesToSkip = 0 };
                var found = new SortedSet<string>(StringComparer.Ordinal);
                Result stopped = Result.Ok;

                if (segments.Length > 0) {
                    Walk(root.Length > 0 ? root : ".", root, 0);
                }

                if (stopped is not Ok) {
                    return stopped;
                }

                var memory = state.Memory;
                memory.TryAllocate(256, out var buffer);

                try {
                    foreach (var path in found) {
                        stateStack.Push(buffer, memory.Store(buffer, path));

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }
                    }

                    return Result.Ok;
                }
                finally {
                    memory.TryFree(buffer);
                }

                void Walk(string folder, string prefix, int index) {
                    if (stopped is not Ok || state.Interrupted && (stopped = Interrupt(state)) is not Ok) {
                        return;
                    }

                    var segment = segments[index];
                    var last = index == segments.Length - 1;

                    if (segment == "**") {
                        if (!last) {
                            Walk(folder, prefix, index + 1);
                        }

                        foreach (var entry in Entries(folder)) {
                            if (entry.Name.StartsWith('.')) {
                                continue;
                            }

                            if (last) {
                                found.Add(prefix + entry.Name);
                            }

                            if (entry is DirectoryInfo && entry.LinkTarget is null) {
                                Walk(entry.FullName, $"{prefix}{entry.Name}/", index);
                            }
                        }
                    }
                    else if (segment.AsSpan().IndexOfAny('*', '?') < 0) {
                        var path = Path.Combine(folder, segment);

                        if (last && Path.Exists(path)) {
                            found.Add(prefix + segment);
                        }
                        else if (!last && Directory.Exists(path)) {
                            Walk(path, $"{prefix}{segment}/", index + 1);
                        }
                    }
                    else {
                        foreach (var entry in Entries(folder)) {
                            if ((entry.Name.StartsWith('.') && !segment.StartsWith('.')) || !Matches(entry.Name, segment)) {
                                continue;
                            }

                            if (last) {
                                found.Add(prefix + entry.Name);
                            }
                            else if (entry is DirectoryInfo) {
                                Walk(entry.FullName, $"{prefix}{entry.Name}/", index + 1);
                            }
                        }
                    }
                }

                FileSystemInfo[] Entries(string folder) {
                    try {
                        return new DirectoryInfo(folder).GetFileSystemInfos("*", options);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                        return [];
                    }
                }
            }),

        ["BASENAME", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the name at the end of a path, without the folders before it.

                S" photos/2026/beach.jpg" BASENAME TYPE  \ beach.jpg
                S" notes.txt" BASENAME TYPE  \ notes.txt

            It leaves what comes after the last / in the string, so it's empty if the path ends with /.
            On Windows, \ separates folders too.
            The string is the end of the one it was given, as -TRAILING leaves part of its string, so nothing is copied.

            BASENAME isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's the same as Gforth's BASENAME.

            See also: DIRNAME, EXTENSION, PATH-JOIN
            """
        ] =
            Region((state, address, length) => {
                var start = LastSeparator(state.Memory.Span(address, length)) + 1;

                state.Stack.Push(address + start, length - start);
            }),

        ["DIRNAME", """
            ( addr1 u1 -- addr1 u2 )

            Leaves the folders at the start of a path, up to and including the last /.

                S" photos/2026/beach.jpg" DIRNAME TYPE  \ photos/2026/
                S" notes.txt" DIRNAME NIP .  \ 0

            It's empty when there's no / in the path, which means the name is in the current folder.
            DIRNAME and BASENAME split a path in two, so the two strings together make the whole path.
            On Windows, \ separates folders too.
            The string is the start of the one it was given, so nothing is copied.

            DIRNAME isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's the same as Gforth's DIRNAME, which keeps the / at the end too.

            See also: BASENAME, PATH-JOIN, GET-DIR
            """
        ] =
            Region((state, address, length) => state.Stack.Push(address, LastSeparator(state.Memory.Span(address, length)) + 1)),

        ["EXTENSION", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the end of the name in a path from its last dot, such as .jpg, which usually says what kind of file it is.

                S" photos/beach.jpg" EXTENSION TYPE  \ .jpg
                S" backup.tar.gz" EXTENSION TYPE  \ .gz
                S" README" EXTENSION NIP .  \ 0

            It's empty when the name has no dot, or when its only dot is the first character, as in .gitignore.
            A dot in the name of a folder before it doesn't count.
            Like BASENAME, it leaves part of the string it was given, so subtracting its length leaves the path without it:

                S" notes/report.md" 2DUP EXTENSION NIP - TYPE  \ notes/report

            EXTENSION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BASENAME, DIRNAME, STRING-SUFFIX?
            """
        ] =
            Region((state, address, length) => {
                var path = state.Memory.Span(address, length);
                var start = LastSeparator(path) + 1;
                var dot = path[start..].LastIndexOf('.');

                if (dot > 0) {
                    state.Stack.Push(address + start + dot, length - start - dot);
                }
                else {
                    state.Stack.Push(address + length, 0);
                }
            }),

        ["PATH-JOIN", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the path made of the first path and then the second, with a / between them.

                S" photos" S" beach.jpg" PATH-JOIN TYPE  \ photos/beach.jpg
                S" photos/" S" 2026/beach.jpg" PATH-JOIN TYPE  \ photos/2026/beach.jpg

            It only adds the / when the first path doesn't end with one already, and leaves the other path as it is when either is empty.
            When the second path is a full path, such as /etc/hosts, it leaves the second path alone, because the first doesn't change where it leads.
            It only puts strings together, so the files don't need to exist, and .. stays as it is.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            PATH-JOIN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIRNAME, BASENAME, HOME-DIR, $+!
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                var memory = state.Memory;
                var start = memory.Span(first, firstLength);
                var end = memory.Span(second, secondLength);

                if (start.IsEmpty || end.IsEmpty || Path.IsPathRooted(ReadText(state, second, secondLength))) {
                    return PushCodes(state, end.IsEmpty ? start : end);
                }

                var joined = new long[firstLength + secondLength + 1];
                var at = firstLength;

                start.CopyTo(joined);

                if (!IsSeparator(start[^1])) {
                    joined[at++] = '/';
                }

                end.CopyTo(joined.AsSpan(at));

                return PushCodes(state, joined.AsSpan(0, at + secondLength));
            }),

        ["TEMP-FILE", """
            ( -- addr u )

            Makes a new empty file in the system's folder for temporary files, with a name that no other file has, and leaves its path.

                TEMP-FILE 2DUP FILE-EXISTS? .  \ -1
                DELETE-FILE THROW

            Use it for a file that a program only needs while it runs, such as one to hand to a command.
            Delete it when you've finished with it, because nothing else will.
            On Linux and macOS, only you can read it or write to it.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -37 if it can't make the file.

            TEMP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-DIR, DELETE-FILE
            """
        ] =
            new(state => {
                try {
                    return PushText(state, Path.GetTempFileName());
                }
                catch (IOException exception) {
                    return new Error(Errors.FileError, $"Unable to make a temporary file: {exception.Message}");
                }
            }),

        ["TEMP-DIR", """
            ( -- addr u )

            Makes a new empty folder in the system's folder for temporary files, with a name that nothing else there has, and leaves its path.

                TEMP-DIR 2DUP DIR-EXISTS? .  \ -1
                DELETE-TREE THROW

            Use it for files that a program only needs while it runs, and delete it and everything in it with DELETE-TREE when you've finished.
            On Linux and macOS, only you can see what's in it.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -37 if it can't make the folder.

            TEMP-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-FILE, DELETE-TREE, PATH-JOIN
            """
        ] =
            new(state => {
                try {
                    return PushText(state, Directory.CreateTempSubdirectory("ians-forth-").FullName);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    return new Error(Errors.FileError, $"Unable to make a temporary folder: {exception.Message}");
                }
            }),

        ["HOME-DIR", """
            ( -- addr u )

            Leaves the path of your home folder, such as /home/ada on Linux, /Users/ada on macOS or C:\Users\ada on Windows.

                HOME-DIR NIP 0> .  \ -1

            It comes from the environment variable HOME, or USERPROFILE on Windows.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -21 if that variable isn't set.

            HOME-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CONFIG-DIR, CACHE-DIR, PATH-JOIN, GETENV
            """
        ] =
            new(state => UserFolder(state, "USERPROFILE")),

        ["CONFIG-DIR", """
            ( -- addr u )

            Leaves the path of the folder where programs keep their settings for you, such as ~/.config on Linux, ~/Library/Application Support on macOS, or AppData\Roaming on Windows.

                : SETTINGS ( -- addr u )  CONFIG-DIR S" weather/settings.json" PATH-JOIN ;
                SETTINGS BASENAME TYPE  \ settings.json

            Keep a program's files in a folder of its own in there, named after the program, and make that folder with MAKE-DIR the first time.
            On Linux, the environment variable XDG_CONFIG_HOME can name another folder, as Go's os.UserConfigDir allows too.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -21 if the environment doesn't say where your home folder is.

            CONFIG-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CACHE-DIR, HOME-DIR, PATH-JOIN, MAKE-DIR
            """
        ] =
            new(state => UserFolder(state, "APPDATA", "XDG_CONFIG_HOME", "Library/Application Support", ".config")),

        ["CACHE-DIR", """
            ( -- addr u )

            Leaves the path of the folder where programs keep files they can make again, such as downloads, so they don't have to fetch them every time.
            It's ~/.cache on Linux, ~/Library/Caches on macOS, or AppData\Local on Windows.

                CACHE-DIR NIP 0> .  \ -1

            Keep a program's files in a folder of its own in there, as in CONFIG-DIR, and expect that someone might delete them to make room.
            On Linux, the environment variable XDG_CACHE_HOME can name another folder.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -21 if the environment doesn't say where your home folder is.

            CACHE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CONFIG-DIR, HOME-DIR, PATH-JOIN
            """
        ] =
            new(state => UserFolder(state, "LOCALAPPDATA", "XDG_CACHE_HOME", "Library/Caches", ".cache")),

        // Random numbers
        ["RANDOM", """
            ( -- u )

            Leaves a random number, which can be any number that fits in a cell.

                42 SEED !  RANDOM U.  \ 13679457532755275413

            Use CHOOSE for a random number in a smaller range.
            The numbers are different each time that Ian's Forth starts, unless you store a number in SEED first.

            RANDOM isn't part of the Forth 2012 standard, and in Gforth it takes a number and works like CHOOSE.

            See also: CHOOSE, FRANDOM, SEED
            """
        ] =
            new(state => {
                state.Stack.Push((long)NextRandom(state));
                return Result.Ok;
            }),

        ["CHOOSE", """
            ( u1 -- u2 )

            Leaves a random number from 0 up to u1, not including u1 itself.

                : ROLL-DIE ( -- n )  6 CHOOSE 1+ ;
                42 SEED !  ROLL-DIE . ROLL-DIE . ROLL-DIE .  \ 5 1 2

            It leaves 0 if u1 is 0.

            CHOOSE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, FRANDOM, SHUFFLE, SEED
            """
        ] =
            Take((state, limit) => state.Stack.Push((long)Math.BigMul(NextRandom(state), (ulong)limit, out _))),

        ["FRANDOM", """
            ( F: -- r )

            Leaves a random floating-point number from 0 up to 1, not including 1 itself.

                42 SEED !  FRANDOM F.  \ 0.741564878771823

            Multiply it for a number in another range, so FRANDOM 6E F* is from 0 up to 6.
            It comes from the same generator as RANDOM and CHOOSE, so storing a number in SEED makes it the same each time.

            FRANDOM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FNORMAL, RANDOM, SEED
            """
        ] =
            new(state => {
                state.Floats.Push((NextRandom(state) >> 11) / 9007199254740992.0);
                return Result.Ok;
            }),

        ["FNORMAL", """
            ( F: -- r )

            Leaves a random floating-point number from the normal distribution with a mean of 0 and a standard deviation of 1, as Go's NormFloat64 does.

                42 SEED !  FNORMAL F.  \ 0.41471975043153

            Most of them are near 0: about two in three are from -1 to 1, and fewer than three in a thousand are beyond -3 or 3.
            Multiply and add to get another mean and standard deviation, such as for heights with a mean of 170 and a standard deviation of 8:

                : HEIGHT ( F: -- r )  FNORMAL 8E F* 170E F+ ;

            That suits simulations, and test data that looks like real measurements.
            It comes from the same generator as RANDOM and CHOOSE, so storing a number in SEED makes it the same each time.

            FNORMAL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FRANDOM, FSTDDEV, SEED
            """
        ] =
            new(state => {
                var radius = Math.Sqrt(-2 * Math.Log(((NextRandom(state) >> 11) + 1) / 9007199254740992.0));
                var angle = 2 * Math.PI * ((NextRandom(state) >> 11) / 9007199254740992.0);

                state.Floats.Push(radius * Math.Cos(angle));
                
                return Result.Ok;
            }),

        ["SHUFFLE", """
            ( addr n -- )

            Puts the n cells starting at addr in a random order, where every order is as likely as every other.

                CREATE CARDS  1 , 2 , 3 , 4 , 5 ,
                : .CARDS ( -- )  5 0 DO  CARDS I CELLS + ?  LOOP ;
                42 SEED !  CARDS 5 SHUFFLE  .CARDS  \ 2 3 5 1 4

            It works on a vector's items too, as SORT does.
            It comes from the same generator as RANDOM and CHOOSE, so storing a number in SEED makes the order the same each time.

            SHUFFLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CHOOSE, SORT, SEED
            """
        ] =
            Region((state, address, length) => {
                var cells = state.Memory.Span(address, length);

                for (var i = cells.Length - 1; i > 0; i--) {
                    var j = (int)Math.BigMul(NextRandom(state), (ulong)(i + 1), out _);

                    (cells[i], cells[j]) = (cells[j], cells[i]);
                }
            }),

        ["SEED", """
            ( -- addr )

            Leaves the address of the variable that RANDOM, CHOOSE, FRANDOM, FNORMAL and SHUFFLE use to make random numbers.
            Store a number in it to get the same random numbers each time:

                42 SEED !  100 CHOOSE .  \ 74
                42 SEED !  100 CHOOSE .  \ 74

            Ian's Forth stores a different number in it each time that it starts.
            Every random number changes what's in it.

            SEED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, CHOOSE, FRANDOM, SHUFFLE
            """
        ] =
            Constant(State.Seed),

        ["RANDOM-BYTES", """
            ( u -- addr u )

            Leaves u random bytes from the operating system's secure random number generator.

                16 RANDOM-BYTES >HEX NIP .  \ 32

            Use them for anything that has to be hard to guess, such as a token, a key, or a salt for PBKDF2-SHA256.
            RANDOM and CHOOSE are quicker, and SEED makes them repeat, which suits games and tests, but someone who sees a few of their numbers can work out the rest.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -24 if u is negative.

            RANDOM-BYTES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, UUID, >HEX, >BASE64URL
            """
        ] =
            Take((state, count) => {
                if (count < 0) {
                    return Errors.Argument($"Requires a count of at least 0, not {count}.");
                }

                if (count > Memory.Limit) {
                    return new Error(-59, $"Requires a string of at most {Memory.Limit} characters.");
                }

                var bytes = new byte[count];

                return Entropy.TryFill(bytes) ? PushBytes(state, bytes) : new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
            }),

        ["UUID", """
            ( -- addr u )

            Leaves a new random UUID, a name of 32 hexadecimal digits that no other thing will have, written in groups:

                UUID NIP .  \ 36

            It's version 4, which is random apart from the 4 that starts the third group.
            Use UUID7 for names that sort in the order that they were made, such as keys in a database.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            UUID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UUID7, RANDOM-BYTES
            """
        ] =
            new(state => {
                Span<byte> bytes = stackalloc byte[16];

                if (!Entropy.TryFill(bytes)) {
                    return new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
                }

                bytes[6] = (byte)(bytes[6] & 0x0F | 0x40);
                bytes[8] = (byte)(bytes[8] & 0x3F | 0x80);

                return PushText(state, new Guid(bytes, bigEndian: true).ToString());
            }),

        ["UUID7", """
            ( -- addr u )

            Leaves a new UUID of version 7, which starts with the time in milliseconds, so the names sort in the order they were made.
            That keeps a database's index in order when they're its keys.
            Each one sorts after the one before, even in the same millisecond:

                UUID7 UUID7 COMPARE .  \ -1

            The rest is random, so no other thing will have the same one.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            UUID7 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UUID, RANDOM-BYTES, NOW
            """
        ] =
            new(state => {
                Span<byte> bytes = stackalloc byte[16];

                if (!Entropy.TryFill(bytes)) {
                    return new Error(Errors.Unsupported, "Unable to get random bytes from the operating system.");
                }

                var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                if (now > state.UuidTime) {
                    state.UuidTime = now;
                    state.UuidCounter = (bytes[6] << 8 | bytes[7]) & 0x7FF;
                }
                else if (++state.UuidCounter > 0xFFF) {
                    state.UuidTime++;
                    state.UuidCounter = 0;
                }

                for (var i = 0; i < 6; i++) {
                    bytes[i] = (byte)(state.UuidTime >> (40 - 8 * i));
                }

                bytes[6] = (byte)(0x70 | state.UuidCounter >> 8);
                bytes[7] = (byte)state.UuidCounter;
                bytes[8] = (byte)(bytes[8] & 0x3F | 0x80);

                return PushText(state, new Guid(bytes, bigEndian: true).ToString());
            }),
    };

    private static readonly SearchValues<char> UnixSafe = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_@%+=:,./-");
    private static readonly SearchValues<char> WindowsSafe = SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_@+=:,./-\\");

    private static bool IsSeparator(long code) =>
        code == '/' || code == '\\' && OperatingSystem.IsWindows();

    private static int LastSeparator(ReadOnlySpan<long> path) {
        for (var i = path.Length - 1; i >= 0; i--) {
            if (IsSeparator(path[i])) {
                return i;
            }
        }

        return -1;
    }

    private static Result UserFolder(State state, string windows, string? xdg = null, string? mac = null, string? other = null) {
        var named = OperatingSystem.IsWindows() ? windows : "HOME";
        var home = Environment.GetEnvironmentVariable(named);

        if (xdg is not null && !OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable(xdg) is { } set && Path.IsPathRooted(set)) {
            return PushText(state, set);
        }

        if (string.IsNullOrEmpty(home)) {
            return new Error(Errors.Unsupported, $"Requires the environment variable {named}.");
        }

        var under = OperatingSystem.IsWindows() ? null : OperatingSystem.IsMacOS() ? mac : other;

        return PushText(state, under is null ? home : Path.Combine(home, under));
    }

    private static Result Redirected(State state, Word word, Redirection to) {
        var output = state.Output;
        var previous = output.Redirect;
        Result result;

        output.Redirect = to;

        try {
            result = word.Call(state);
        }
        finally {
            output.Redirect = previous;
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

    private static Result Launch(State state, ProcessStartInfo start, string name, out Process process) {
        if (start.RedirectStandardInput) {
            start.StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }

        state.Output.Flush();

        try {
            process = Process.Start(start)!;
            return Result.Ok;
        }
        catch (Win32Exception exception) {
            process = null!;
            return new Error(Errors.StartFailed, $"Unable to start {name}: {new Win32Exception(exception.NativeErrorCode).Message}.");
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

        start.RedirectStandardOutput = true;
        start.RedirectStandardInput = input is not null;
        start.RedirectStandardError = errors;

        if (Launch(state, start, name, out var process) is Error failure) {
            return failure;
        }

        using (process) {
            var printed = new MemoryStream();
            var problems = new MemoryStream();
            var finished = Task.WhenAll(
                process.StandardOutput.BaseStream.CopyToAsync(printed),
                errors ? process.StandardError.BaseStream.CopyToAsync(problems) : Task.CompletedTask,
                process.WaitForExitAsync()
            );

            if (input is not null) {
                _ = Feed(process.StandardInput.BaseStream, input);
            }

            if (state.Scheduler.Await(finished) is Error error) {
                ProgramStream.Stop(process);
                return error;
            }

            state.CommandStatus = process.ExitCode;
            printed.Position = 0;
            problems.Position = 0;

            if (Slurp(state, new StreamChannel(printed, binary: false)) is Error tooLong) {
                return tooLong;
            }

            return errors ? Slurp(state, new StreamChannel(problems, binary: false)) : Result.Ok;
        }
    }

    private static Result Pipe(State state, ProcessStartInfo start, string name, long method, long failure) {
        var access = method & ~Binary;
        var reading = access != WriteOnly;
        var writing = access != ReadOnly;

        start.RedirectStandardOutput = reading || !state.Output.IsConsole;
        start.RedirectStandardInput = writing;

        if (Launch(state, start, name, out var process) is Error) {
            state.Stack.Push(0, failure);
            return Result.Ok;
        }

        var stream = new ProgramStream(process, state.Scheduler, reading, writing);

        state.Stack.Push(state.OpenFile(new PipeChannel(stream, (method & Binary) != 0, !reading && start.RedirectStandardOutput ? state.Output : null)), 0);
        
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

        if (FindProgram(name) is not { } path) {
            return new Error(Errors.StartFailed, $"Unable to find {name} in the folders that PATH names.");
        }

        start = new ProcessStartInfo(path);

        foreach (var argument in arguments.AsSpan(1)) {
            start.ArgumentList.Add(argument);
        }

        return Result.Ok;
    }

    private static string? FindProgram(string name) {
        const UnixFileMode Executable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

        if (name.Contains('\0')) {
            return null;
        }

        if (name.Contains('/') || OperatingSystem.IsWindows() && name.AsSpan().IndexOfAny('\\', ':') >= 0) {
            return Path.GetFullPath(name);
        }

        string[] extensions = OperatingSystem.IsWindows() && !Path.HasExtension(name)
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD").Split(';', StringSplitOptions.RemoveEmptyEntries)
            : [""];

        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)) {
            foreach (var extension in extensions) {
                var path = Path.Combine(folder, name + extension);

                if (File.Exists(path) && (OperatingSystem.IsWindows() || (File.GetUnixFileMode(path) & Executable) != 0)) {
                    return Path.GetFullPath(path);
                }
            }
        }

        return null;
    }

    private static Result Slurp(State state, Channel channel) {
        var codes = new long[4096];
        var count = 0;

        for (var code = channel.Read(); code >= 0; code = channel.Read()) {
            if (count == codes.Length) {
                if (count == Memory.Limit) {
                    return Errors.Thrown(-59);
                }

                Array.Resize(ref codes, Math.Min(count * 2, Memory.Limit));
            }

            codes[count++] = code;
        }

        state.Memory.TryAllocate(count, out var address);
        codes.AsSpan(0, count).CopyTo(state.Memory.Span(address, count));
        state.Stack.Push(address, count);

        return Result.Ok;
    }

    private static bool Matches(ReadOnlySpan<char> name, ReadOnlySpan<char> pattern) {
        var n = 0;
        var p = 0;
        var star = -1;
        var resume = 0;

        while (n < name.Length) {
            if (p < pattern.Length && pattern[p] == '*') {
                star = ++p;
                resume = n;
            }
            else if (p < pattern.Length && pattern[p] == '?') {
                p++;
                n += Width(name, n);
            }
            else if (p < pattern.Length && pattern[p] == name[n]) {
                p++;
                n++;
            }
            else if (star >= 0) {
                p = star;
                resume += Width(name, resume);
                n = resume;
            }
            else {
                return false;
            }
        }

        while (p < pattern.Length && pattern[p] == '*') {
            p++;
        }

        return p == pattern.Length;

        static int Width(ReadOnlySpan<char> text, int index) =>
            index + 1 < text.Length && char.IsSurrogatePair(text[index], text[index + 1]) ? 2 : 1;
    }

    private static ulong NextRandom(State state) {
        ref var seed = ref state.Memory[State.Seed];
        var mixed = (ulong)(seed += unchecked((long)0x9E3779B97F4A7C15));

        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;

        return mixed ^ (mixed >> 31);
    }
}
