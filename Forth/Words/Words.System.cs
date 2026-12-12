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

            The string is temporary: it's replaced once you've made eight more strings like it with GETENV or with S" outside of a definition.
            To keep it for longer, copy it somewhere else with MOVE.

            GETENV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, ARG
            """
        ] =
            Text((state, name) => {
                var address = state.Transient(name.Length > 0 ? Environment.GetEnvironmentVariable(name) : "", out var length);

                state.Stack.Push(address, length);
                return Result.Ok;
            }),

        ["SYSTEM", """
            ( addr u -- )

            Runs a command, as if it had been typed into the operating system's command line, and waits for it to finish.

                S" echo Hello" SYSTEM  \ Hello

            The command runs in sh on Linux and macOS, and in cmd on Windows.
            Afterwards, $? leaves the command's exit status, which is usually 0 if it worked:

                S" exit 3" SYSTEM $? .  \ 3

            Use SH-GET instead to keep what the command prints as a string.

            SYSTEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SH-GET, OPEN-PIPE, $?, GETENV, BYE
            """
        ] =
            Text((state, command) => {
                try {
                    using var process = Shell(state, command, capture: !state.Output.IsConsole);

                    if (process.StartInfo.RedirectStandardOutput) {
                        Span<char> buffer = stackalloc char[4096];

                        for (var count = process.StandardOutput.Read(buffer); count > 0; count = process.StandardOutput.Read(buffer)) {
                            state.Output.Write(buffer[..count]);
                        }
                    }

                    process.WaitForExit();
                    state.CommandStatus = process.ExitCode;

                    return state.Interrupted ? Interrupt(state) : Result.Ok;
                }
                catch (Win32Exception exception) {
                    return new Error(Errors.Unsupported, $"Unable to run a command: {exception.Message}");
                }
            }),

        ["SH-GET", """
            ( addr1 u1 -- addr2 u2 )

            Runs a command, waits for it to finish, and leaves what it printed as a string.

                S" echo Hello" SH-GET TYPE  \ Hello

            The command runs in sh on Linux and macOS, and in cmd on Windows, as it does for SYSTEM.
            Afterwards, $? leaves the command's exit status.
            The string usually ends with a line break, because most commands print one at the end.
            What the command prints to standard error still goes to the screen.

            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it:

                S" echo Hello" SH-GET  2DUP TYPE  DROP FREE THROW  \ Hello

            In Gforth, the string lasts until the next SH-GET instead, so Gforth programs don't use FREE on it.

            SH-GET isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, $?, OPEN-PIPE, FREE
            """
        ] =
            Text((state, command) => {
                Process process;

                try {
                    process = Shell(state, command, capture: true);
                }
                catch (Win32Exception exception) {
                    return new Error(Errors.Unsupported, $"Unable to run a command: {exception.Message}");
                }

                using (process) {
                    var printed = process.StandardOutput.BaseStream;
                    var result = Slurp(state, new StreamChannel(printed, binary: false));

                    printed.Dispose();
                    process.WaitForExit();
                    state.CommandStatus = process.ExitCode;

                    return result is Ok && state.Interrupted ? Interrupt(state) : result;
                }
            }),

        ["$?", """
            ( -- n )

            Leaves the exit status of the last command that SYSTEM or SH-GET ran.
            It's usually 0 if the command worked, and some other number if it didn't.

                S" exit 3" SYSTEM $? .  \ 3

            It leaves 0 if they haven't run anything yet.
            CLOSE-PIPE leaves the exit status of a pipe's command itself, so it doesn't change $?.

            $? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM, SH-GET, CLOSE-PIPE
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
            It doesn't work with R/W.
            The ior is 0 if it worked or -69 if it didn't, so you can use THROW after it.
            A command that doesn't exist still opens, because the shell starts, and then CLOSE-PIPE leaves an exit status that isn't 0.

            OPEN-PIPE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-PIPE, SH-GET, SYSTEM, READ-LINE, WRITE-LINE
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

                var command = ReadText(state, address, length).ToString();
                var access = method & ~Binary;

                if (access is ReadOnly or WriteOnly) {
                    var writing = access == WriteOnly;

                    try {
                        var process = Shell(state, command, capture: !writing || !state.Output.IsConsole, feed: writing);

                        stateStack.Push(state.OpenFile(new PipeChannel(process, writing, (method & Binary) != 0, state.Output)), 0);
                        return Result.Ok;
                    }
                    catch (Win32Exception) {
                    }
                }

                stateStack.Push(0, -69);
                return Result.Ok;
            }),

        ["CLOSE-PIPE", """
            ( n1 -- n2 ior )

            Closes a pipe that OPEN-PIPE opened, waits for its command to finish, and leaves the command's exit status n2.
            The exit status is usually 0 if the command worked, and some other number if it didn't.
            The ior is 0 if it worked or -62 if it didn't.

                S" exit 3" R/O OPEN-PIPE THROW CLOSE-PIPE THROW .  \ 3

            If you close a pipe that you're reading from before the command has finished printing, the command usually stops early.

            CLOSE-PIPE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-PIPE, CLOSE-FILE, $?
            """
        ] =
            Take((state, id) => {
                if (state.TryGetFile(id, out var channel) && channel is PipeChannel pipe && state.CloseFile(id)) {
                    state.Stack.Push(pipe.Status, 0);
                }
                else {
                    state.Stack.Push(0, -62);
                }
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

            CLOSE-FILE leaves it open.

            STDOUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STDERR, STDIN, WRITE-LINE, TYPE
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
            The number n stands for the file, and comes from OPEN-FILE or OPEN-PIPE, or is STDIN.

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
                catch (IOException exception) {
                    return new Error(Errors.FileError, $"Unable to read the file: {exception.Message}");
                }
                catch (NotSupportedException) {
                    return new Error(Errors.FileError, "Unable to read the file.");
                }
            }),

        ["EACH-LINE", """
            ( xt n -- )

            Reads the rest of an open file a line at a time, and runs the word with the execution token xt on each line.
            The word gets the line as a string, without the end of the line, so it takes ( addr u -- ).
            The number n stands for the file, and comes from OPEN-FILE or OPEN-PIPE, or is STDIN.

                S\" One\nTwo\n" S" example.txt" SPIT-FILE
                : .LINE ( addr u -- )  TYPE ." !" SPACE ;
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                ' .LINE EXAMPLE EACH-LINE  \ One! Two!
                EXAMPLE CLOSE-FILE THROW

            The word can also use what's under the string on the stack, so this counts the lines that are piped into Ian's Forth:

                : COUNT-LINE ( n1 addr u -- n2 )  2DROP 1+ ;
                : COUNT-LINES ( -- n )  0 ['] COUNT-LINE STDIN EACH-LINE ;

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

                var id = stateStack.Pop();

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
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

        // Random numbers
        ["RANDOM", """
            ( -- u )

            Leaves a random number, which can be any number that fits in a cell.

                42 SEED !  RANDOM U.  \ 13679457532755275413

            Use CHOOSE for a random number in a smaller range.
            The numbers are different each time that Ian's Forth starts, unless you store a number in SEED first.

            RANDOM isn't part of the Forth 2012 standard, and in Gforth it takes a number and works like CHOOSE.

            See also: CHOOSE, SEED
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

            See also: RANDOM, SEED
            """
        ] =
            Take((state, limit) => state.Stack.Push((long)Math.BigMul(NextRandom(state), (ulong)limit, out _))),

        ["SEED", """
            ( -- addr )

            Leaves the address of the variable that RANDOM and CHOOSE use to make random numbers.
            Store a number in it to get the same random numbers each time:

                42 SEED !  100 CHOOSE .  \ 74
                42 SEED !  100 CHOOSE .  \ 74

            Ian's Forth stores a different number in it each time that it starts.
            Every random number changes what's in it.

            SEED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RANDOM, CHOOSE
            """
        ] =
            Constant(State.Seed),
    };

    private static Process Shell(State state, string command, bool capture, bool feed = false) {
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe") { Arguments = $"/c {command}" }
            : new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", command } };

        start.RedirectStandardOutput = capture;
        start.RedirectStandardInput = feed;

        if (feed) {
            start.StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }

        state.Output.Flush();

        return Process.Start(start)!;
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

    private static ulong NextRandom(State state) {
        ref var seed = ref state.Memory[State.Seed];
        var mixed = (ulong)(seed += unchecked((long)0x9E3779B97F4A7C15));

        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;

        return mixed ^ (mixed >> 31);
    }
}
