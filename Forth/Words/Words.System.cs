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
            Text(Command),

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
            The file can also be a pipe from OPEN-PIPE or a socket.
            CR ends a line with a single line feed, as WRITE-LINE does.

            Afterwards, printing goes back to where it went before, even if the word throws an exception, so a word run by OUTFILE-EXECUTE can use OUTFILE-EXECUTE or >STRING-EXECUTE itself.
            Only the task that runs it is redirected, so other tasks keep printing to the screen.
            Colors, styles and cursor words such as AT-XY and PAGE do nothing while printing goes to a file.
            Error messages and warnings still go to the screen, and so does what's written to STDOUT or STDERR with WRITE-FILE.

            It throws exception -37 if the file isn't open for writing, or if writing to it fails.

            OUTFILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >STRING-EXECUTE, WRITE-FILE, STDOUT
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
                catch (Interruption) {
                    return Errors.Thrown(Errors.UserInterrupt);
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
            The number n stands for the file, and comes from OPEN-FILE or OPEN-PIPE, or is STDIN.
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
                catch (Interruption) {
                    return Errors.Thrown(Errors.UserInterrupt);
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

        ["FILE-EXISTS?", """
            ( addr u -- flag )

            Leaves true if there's a file with the name in the string, or false if there isn't.

                S" greeting.txt" FILE-EXISTS? .  \ 0
                S" Hello" S" greeting.txt" SPIT-FILE
                S" greeting.txt" FILE-EXISTS? .  \ -1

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

                if (segments.Length > 0) {
                    Walk(root.Length > 0 ? root : ".", root, 0);
                }

                if (state.Interrupted) {
                    return Interrupt(state);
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
                    if (state.Interrupted) {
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
            state.Interrupted = false;
        }

        return result is Ok && to.Failure is { } failure ? failure : result;
    }

    private static Result Command(State state, string command) {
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
    }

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
