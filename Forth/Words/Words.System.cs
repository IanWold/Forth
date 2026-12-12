using System.ComponentModel;
using System.Diagnostics;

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

            SYSTEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $?, GETENV, BYE
            """
        ] =
            Text((state, command) => {
                var shell = OperatingSystem.IsWindows()
                    ? new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe") { Arguments = $"/c {command}" }
                    : new ProcessStartInfo("/bin/sh") { ArgumentList = { "-c", command } };

                shell.RedirectStandardOutput = !state.Output.IsConsole;
                state.Output.Flush();

                try {
                    using var process = Process.Start(shell)!;

                    if (shell.RedirectStandardOutput) {
                        Span<char> buffer = stackalloc char[4096];

                        for (var count = process.StandardOutput.Read(buffer); count > 0; count = process.StandardOutput.Read(buffer)) {
                            state.Output.Write(buffer[..count]);
                        }
                    }

                    process.WaitForExit();
                    state.CommandStatus = process.ExitCode;

                    return Result.Ok;
                }
                catch (Win32Exception exception) {
                    return new Error(Errors.Unsupported, $"Unable to run a command: {exception.Message}");
                }
            }),

        ["$?", """
            ( -- n )

            Leaves the exit status of the last command that SYSTEM ran.
            It's usually 0 if the command worked, and some other number if it didn't.

                S" exit 3" SYSTEM $? .  \ 3

            It leaves 0 if SYSTEM hasn't run anything yet.

            $? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SYSTEM
            """
        ] =
            new(state => {
                state.Stack.Push(state.CommandStatus);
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

            See also: STDOUT, STDERR, READ-LINE, ACCEPT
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

    private static ulong NextRandom(State state) {
        ref var seed = ref state.Memory[State.Seed];
        var mixed = (ulong)(seed += unchecked((long)0x9E3779B97F4A7C15));

        mixed = (mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9;
        mixed = (mixed ^ (mixed >> 27)) * 0x94D049BB133111EB;

        return mixed ^ (mixed >> 31);
    }
}
