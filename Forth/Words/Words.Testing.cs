using System.Globalization;
using System.Numerics;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet TestingWords() => new("Testing") {
        ["t{", """
            ( -- )

            Starts a test, which runs some code and checks what it leaves.
            Write the code, then ->, then what it should leave, then }T:

                T{ 1 2 + -> 3 }T
                T{ 1 2 + -> 4 }T
                \ INCORRECT RESULT: T{ 1 2 + -> 4 }T
                \ Actual: 3

            A test that passes prints nothing.
            One that fails prints the test and what the code actually left, and adds 1 to #ERRORS.
            In a file, that starts with the file, the line and the column where the test starts, then error:, so that an editor or CI can show it in the right place.
            A T{ in a file that never gets to its }T is an error, at the line where the T{ is.
            The stack can have items on it before T{, and the test only looks at the ones above them.
            ians-forth --test runs files of tests and counts how many passed.

            T{ isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.
            A file that loads tester.fth or ttester.fs gets that file's T{ instead, which works the same way but isn't counted by --test.
            Loading one warns that each of its words replaces a built-in word, unless 0 WARNINGS ! comes before it.

            See also: ->, }T, TESTING, #ERRORS, PRINTS?, FOR-ALL
            """
        ] =
            new(state => {
                if (state.Job.Trial is { Source: FileSource source } open && ReferenceEquals(source, state.Source)) {
                    state.Job.Trial = null;
                    return Errors.Mismatch("Unclosed t{.") with { Opened = (open.Number, open.Start + 1) };
                }

                var testing = state.Testing;
                var place = testing.Placing ? Place(state) : default;
                var counted = testing.Only is not { } only || Chosen(only, place);

                if (!counted && state.Depth == 0) {
                    return SkipTest(state);
                }

                state.Job.Trial = new Trial(state.Stack.Count, state.Floats.Count, state.Bigs.Count, state.Source, state.Source.Text, state.TokenStart, state.Source.Line) { Place = place, Counted = counted };

                return Result.Ok;
            }),

        ["->", """
            ( i*x -- )

            Ends the code of a test that T{ started, and keeps what the code left for }T to check.

                T{ 2 3 SWAP -> 3 2 }T

            It throws exception -22 if there's no T{ before it.

            -> isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: T{, }T
            """
        ] =
            new(state => {
                if (state.Job.Trial is not { } trial) {
                    return Errors.Mismatch("-> without t{.");
                }

                trial.ResultDepth = state.Stack.Count;
                trial.FloatResultDepth = state.Floats.Count;
                trial.BigResultDepth = state.Bigs.Count;
                trial.Results = Above(state.Stack, trial.Depth);
                trial.FloatResults = Above(state.Floats, trial.Floats);
                trial.BigResults = Above(state.Bigs, trial.Bigs);

                state.Stack.Resize(Math.Min(state.Stack.Count, trial.Depth));
                state.Floats.Resize(Math.Min(state.Floats.Count, trial.Floats));
                state.Bigs.Resize(Math.Min(state.Bigs.Count, trial.Bigs));

                return Result.Ok;
            }),

        ["}t", """
            ( i*x -- )

            Ends a test, and checks that the code between T{ and -> left the same items as there are between -> and }T.

                T{ 2 3 SWAP -> 3 2 }T
                T{ 2 3 SWAP -> 2 3 }T
                \ INCORRECT RESULT: T{ 2 3 SWAP -> 2 3 }T
                \ Actual: 3 2

            It prints INCORRECT RESULT when an item is different, and WRONG NUMBER OF RESULTS when there are more or fewer of them.
            It checks the floating-point stack in the same way, printing INCORRECT FP RESULT or WRONG NUMBER OF FP RESULTS, and SET-NEAR makes it allow small differences there.
            It checks the big-integer stack too, printing INCORRECT BIG-INTEGER RESULT or WRONG NUMBER OF BIG-INTEGER RESULTS:

                T{ BIG 2 BIG 3 B* -> BIG 6 }T
                T{ BIG 2 BIG 3 B* BDUP -> BIG 6 }T
                \ WRONG NUMBER OF BIG-INTEGER RESULTS: T{ BIG 2 BIG 3 B* BDUP -> BIG 6 }T
                \ Actual: B: 6 6

            When a test fails, the data, floating-point and big-integer stacks go back to the sizes they had before T{.
            It throws exception -22 if there's no T{ and -> before it.

            }T isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: T{, ->, SET-NEAR, #ERRORS
            """
        ] =
            new(state => {
                if (state.Job.Trial is not { Results: { } results } trial) {
                    return Errors.Mismatch(state.Job.Trial is null ? "}t without t{." : "}t without ->.");
                }

                state.Job.Trial = null;

                if (trial.Counted) {
                    state.Testing.TestsRun++;
                }

                var expected = Above(state.Stack, trial.Depth);
                var expectedFloats = Above(state.Floats, trial.Floats);
                var expectedBigs = Above(state.Bigs, trial.Bigs);
                var problem = trial switch {
                    _ when state.Stack.Count != trial.ResultDepth => "WRONG NUMBER OF RESULTS",
                    _ when !expected.AsSpan().SequenceEqual(results) => "INCORRECT RESULT",
                    _ when state.Floats.Count != trial.FloatResultDepth => "WRONG NUMBER OF FP RESULTS",
                    _ when !FloatsMatch(state, expectedFloats, trial.FloatResults) => "INCORRECT FP RESULT",
                    _ when state.Bigs.Count != trial.BigResultDepth => "WRONG NUMBER OF BIG-INTEGER RESULTS",
                    _ when !expectedBigs.AsSpan().SequenceEqual(trial.BigResults) => "INCORRECT BIG-INTEGER RESULT",
                    _ => null,
                };

                if (trial.Counted && state.Testing.Results is { } recorded) {
                    TestResult record = new(trial.Place, state.Testing.Label, "t{", problem is null ? "passed" : "failed") {
                        Problem = problem,
                        Expected = Items(expected, expectedFloats, expectedBigs, 10),
                        Actual = Items(results, trial.FloatResults, trial.BigResults, 10),
                    };

                    recorded.Add(record);
                }

                if (problem is null) {
                    state.Stack.Resize(Math.Min(state.Stack.Count, trial.Depth));
                    state.Floats.Resize(Math.Min(state.Floats.Count, trial.Floats));
                    state.Bigs.Resize(Math.Min(state.Bigs.Count, trial.Bigs));

                    return Result.Ok;
                }

                state.Stack.Resize(trial.Depth);
                state.Floats.Resize(trial.Floats);
                state.Bigs.Resize(trial.Bigs);

                if (!trial.Counted) {
                    return Result.Ok;
                }

                var source = state.Source;
                var end = state.Tokens.End;
                var single = ReferenceEquals(source, trial.Source) && ReferenceEquals(source.Text, trial.Line) && end > trial.Start && end <= source.Text.Length;
                var test = single ? source.Text[trial.Start..end] : source.Text;
                var start = single ? trial.Start : source.Text.Length - source.Text.TrimStart().Length;
                var where = ReferenceEquals(source, state.Reading()?.File) ? state.Location(column: start + 1) : state.Location();

                Fail(state, problem, test, where, $"Actual: {Shown(state, results, trial.FloatResults, trial.BigResults)}");

                return Result.Ok;
            }),

        ["testing", """
            ( "text" -- )

            Says what the tests that follow are about, and is otherwise ignored, like \.

                TESTING SWAP and OVER
                T{ 1 2 SWAP -> 2 1 }T
                T{ 1 2 OVER -> 1 2 1 }T

            TESTING isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: T{, \
            """
        ] =
            Write(state => {
                if (state.Testing.Results is not null && state.Source.Block <= 0) {
                    state.Testing.Label = state.Tokens.ReadUntil('\n', out _).Trim().ToString();
                    return;
                }

                SkipLine(state);
            }),

        ["#errors", """
            ( -- addr )

            Leaves the address of a variable that counts the tests that failed.

                T{ 1 1 + -> 3 }T
                \ INCORRECT RESULT: T{ 1 1 + -> 3 }T
                \ Actual: 2
                #ERRORS ?  \ 1

            A program can check it at the end, and leave with a status that says whether its tests passed:

                : FINISH ( -- )  #ERRORS @ 0<> 1 AND (BYE) ;

            ians-forth --test counts the tests that passed and failed for you, and sets the status.

            #ERRORS isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: T{, }T, FOR-ALL
            """
        ] =
            Constant(State.TestErrors),

        ["set-near", """
            ( -- )

            Makes }T count two floating-point numbers as equal when they're close, rather than only when they're exactly the same:

                T{ 0.1E 0.2E F+ -> 0.3E }T
                \ INCORRECT FP RESULT: T{ 0.1E 0.2E F+ -> 0.3E }T
                \ Actual: F: 0.30000000000000004
                SET-NEAR
                T{ 0.1E 0.2E F+ -> 0.3E }T

            Close means that they differ by less than REL-NEAR times their sizes added together, or by less than ABS-NEAR.

            SET-NEAR isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: SET-EXACT, REL-NEAR, ABS-NEAR, F~
            """
        ] =
            Write(state => state.ExactFloats = false),

        ["set-exact", """
            ( -- )

            Makes }T count two floating-point numbers as equal only when they're exactly the same, which is how it starts:

                SET-EXACT
                T{ 0.5E 0.25E F+ -> 0.75E }T

            Exactly the same means that even 0E and -0E are different.

            SET-EXACT isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: SET-NEAR, }T
            """
        ] =
            Write(state => state.ExactFloats = true),

        ["rel-near", """
            ( -- addr )

            Leaves the address of a floating-point variable that says how close two numbers have to be for }T to count them as equal after SET-NEAR, as a fraction of their sizes added together.
            It starts at 1E-12, about one part in a trillion:

                SET-NEAR  1E-3 REL-NEAR F!
                T{ 1000.1E -> 1000E }T

            REL-NEAR isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: ABS-NEAR, SET-NEAR, F~
            """
        ] =
            Constant(State.RelativeNear),

        ["abs-near", """
            ( -- addr )

            Leaves the address of a floating-point variable that says how far apart two numbers can be for }T to count them as equal after SET-NEAR, whatever their sizes.
            It starts at 0E, which turns this check off, so that only REL-NEAR counts.
            It helps with results close to zero, where a fraction of their size is tiny:

                SET-NEAR  1E-9 ABS-NEAR F!
                T{ 1E-10 -> 0E }T

            ABS-NEAR isn't part of the Forth 2012 standard, but the standard's own tests use it, and other Forths get it by loading ttester.fs.

            See also: REL-NEAR, SET-NEAR, F~
            """
        ] =
            Constant(State.AbsoluteNear),

        ["prints?", """
            ( addr u xt -- flag )

            Runs xt, and leaves true if what it printed is exactly the string, or false if it isn't.
            It's for testing words that print:

                : GREET ( -- )  ." Hello!" ;
                S" Hello!" ' GREET PRINTS? .  \ -1
                T{ S" Hi!" ' GREET PRINTS? -> TRUE }T
                \ INCORRECT RESULT: T{ S" Hi!" ' GREET PRINTS? -> TRUE }T
                \ Actual: 0

            What xt prints doesn't reach the screen.
            It can use the items under the string, as . does here:

                42 S" 42 " ' . PRINTS? .  \ -1

            PRINTS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >STRING-EXECUTE, T{
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(state.Stack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var expected = ReadText(state, address, length).ToString();
                var printed = new Redirection(state);

                if (Redirected(state, word, printed) is not Ok and var result) {
                    return result;
                }

                state.Stack.Push(Flag(printed.Text == expected));

                return Result.Ok;
            }),

        ["for-all", """
            ( n xt1 xt2 -- )

            Tests a property n times, with random inputs.
            Each time, xt1 makes an input, and xt2 takes it and leaves true if the property holds:

                : TWO-NUMBERS ( -- n1 n2 )  1000 RANDOM 1000 RANDOM ;
                : ADDS-BOTH-WAYS ( n1 n2 -- flag )  2DUP + -ROT SWAP + = ;
                100 ' TWO-NUMBERS ' ADDS-BOTH-WAYS FOR-ALL

            When the property doesn't hold, FOR-ALL stops, adds 1 to #ERRORS, and prints the input, along with the seed that makes the input come first the next time:

                : SMALL ( n1 n2 -- flag )  + 1500 < ;
                42 SEED!
                100 ' TWO-NUMBERS ' SMALL FOR-ALL
                \ FOR-ALL FAILED: 100 ' TWO-NUMBERS ' SMALL FOR-ALL
                \ Run 14 of 100 failed with 741 785.
                \ Put 1270680123050334796 seed! before it to run it first.

            An exception in xt1 or xt2 counts as the property not holding.
            After each run, the data, floating-point and big-integer stacks go back to the sizes they had before it.
            When xt1 or xt2 throws, the return stack goes back too, as it does for CATCH.
            FOR-ALL counts as one test for ians-forth --test.

            FOR-ALL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: T{, RANDOM, RND, SEED!
            """
        ] =
            new(state => {
                var stack = state.Stack;
                if (stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var second = stack.Pop();
                var first = stack.Pop();
                var count = stack.Pop();

                if (!state.TryGetWord(first, out var generator) || !state.TryGetWord(second, out var property)) {
                    return Errors.Token();
                }

                if (count < 1) {
                    return Errors.Argument("Requires a count of at least 1.");
                }

                var line = state.Source.Text;
                var where = state.Location();
                var testing = state.Testing;
                var place = testing.Placing ? Place(state) : default;

                if (testing.Only is { } only && !Chosen(only, place)) {
                    return Result.Ok;
                }

                testing.TestsRun++;

                var initial = state.Memory[State.Seed];

                for (var run = 1L; run <= count; run++) {
                    var seed = state.Memory[State.Seed];
                    var depth = stack.Count;
                    var floats = state.Floats.Count;
                    var bigs = state.Bigs.Count;
                    var returns = state.ReturnStack.Count;
                    var loops = state.Loops.Count;
                    var frame = state.LocalBase;
                    var top = state.LocalTop;
                    long[]? made = null;
                    double[] madeFloats = [];
                    BigInteger[] madeBigs = [];
                    var result = generator.Call(state);

                    if (result is Ok) {
                        made = Above(stack, depth);
                        madeFloats = Above(state.Floats, floats);
                        madeBigs = Above(state.Bigs, bigs);
                        result = property.Call(state);
                    }

                    if (result is not (Ok or Error { Code: not Errors.UserInterrupt, Leaving: null })) {
                        return result;
                    }

                    var holds = result is Ok && stack.Count > depth && stack.Pop() != 0;

                    stack.Resize(depth);
                    state.Floats.Resize(floats);
                    state.Bigs.Resize(bigs);

                    if (result is Error) {
                        state.ReturnStack.Resize(returns);
                        state.Loops.Count = loops;
                        state.LocalBase = frame;
                        state.LocalTop = top;
                    }

                    if (!holds) {
                        var with = made is null || made.Length + madeFloats.Length + madeBigs.Length == 0 ? "" : $" with {Shown(state, made, madeFloats, madeBigs)}";
                        var what = result is Error error ? $"threw an exception{with}: {error.Message}" : $"failed{with}.";
                        var seeded = seed.ToString(CultureInfo.InvariantCulture);

                        TestResult record = new(place, testing.Label, "for-all", result is Error ? "threw" : "failed") {
                            Problem = $"Run {run} of {count} {what}",
                            Actual = made is null ? null : Items(made, madeFloats, madeBigs, 10),
                            Seed = seeded,
                        };

                        testing.Results?.Add(record);

                        Fail(state, "FOR-ALL FAILED", line, where, $"Run {run} of {count} {what}", $"Put {seeded} seed! before it to run it first.");

                        return Result.Ok;
                    }

                    if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                        return interrupted;
                    }
                }

                testing.Results?.Add(new(place, testing.Label, "for-all", "passed") { Seed = initial.ToString(CultureInfo.InvariantCulture) });

                return Result.Ok;
            }),

        ["assert(", """
            ( -- )

            Starts an assertion, which checks something that should always be true when the definition runs.
            The code up to ) should leave a flag, and the assertion throws exception -279 if it's false:

                : HALF ( n -- n/2 )  ASSERT( DUP 2 MOD 0= )  2/ ;
                10 HALF .  \ 5
                7 ' HALF CATCH .  \ -279

            In a file, the message says which file and line the assertion is on.
            ASSERT( is the same as ASSERT1(, and ASSERT-LEVEL says which assertions are compiled, so that slow checks can be left out.
            An assertion that isn't compiled is a comment, which costs nothing when the definition runs.
            It can only be used inside a definition.

            ASSERT( is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ), ASSERT0(, ASSERT2(, ASSERT-LEVEL, T{
            """
        ] =
            Assertion(1, "assert("),

        ["assert0(", """
            ( -- )

            Starts an assertion that's always compiled, even when ASSERT-LEVEL is 0, for checks that matter too much to leave out:

                0 ASSERT-LEVEL !
                : HALF ( n -- n/2 )  ASSERT0( DUP 2 MOD 0= )  2/ ;
                7 ' HALF CATCH .  \ -279

            It can only be used inside a definition.

            ASSERT0( is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ASSERT(, ASSERT-LEVEL
            """
        ] =
            Assertion(0, "assert0("),

        ["assert1(", """
            ( -- )

            Starts an assertion that's compiled when ASSERT-LEVEL is 1 or more, which it is to begin with.
            It's the same as ASSERT(:

                : HALF ( n -- n/2 )  ASSERT1( DUP 2 MOD 0= )  2/ ;
                7 ' HALF CATCH .  \ -279

            It can only be used inside a definition.

            ASSERT1( is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ASSERT(, ASSERT-LEVEL
            """
        ] =
            Assertion(1, "assert1("),

        ["assert2(", """
            ( -- )

            Starts an assertion that's only compiled when ASSERT-LEVEL is 2 or more, for checks that help while debugging:

                : HALF ( n -- n/2 )  ASSERT2( DUP 2 MOD 0= )  2/ ;
                7 HALF .  \ 3
                2 ASSERT-LEVEL !
                : HALF ( n -- n/2 )  ASSERT2( DUP 2 MOD 0= )  2/ ;
                7 ' HALF CATCH .  \ -279

            It can only be used inside a definition.

            ASSERT2( is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ASSERT(, ASSERT3(, ASSERT-LEVEL
            """
        ] =
            Assertion(2, "assert2("),

        ["assert3(", """
            ( -- )

            Starts an assertion that's only compiled when ASSERT-LEVEL is 3, for checks so slow that you'd only turn them on to hunt for a bug:

                3 ASSERT-LEVEL !
                : HALF ( n -- n/2 )  ASSERT3( DUP 2 MOD 0= )  2/ ;
                7 ' HALF CATCH .  \ -279

            It can only be used inside a definition.

            ASSERT3( is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ASSERT(, ASSERT2(, ASSERT-LEVEL
            """
        ] =
            Assertion(3, "assert3("),

        [")", """
            ( -- )

            Ends an assertion that ASSERT( or one of the other assertion words started, and checks the flag that the assertion's code leaves.

                : HALF ( n -- n/2 )  ASSERT( DUP 2 MOD 0= )  2/ ;
                7 ' HALF CATCH .  \ -279

            It throws exception -22 if there's no assertion to end.
            It can only be used inside a definition.

            ) is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ASSERT(
            """
        ] =
            Compiling(state => {
                if (state.Compiler.Control is not [.., AssertSys assertion]) {
                    return Errors.Mismatch(") without assert(.");
                }

                state.Compiler.Control.RemoveAt(state.Compiler.Control.Count - 1);
                state.Compile(running => running.Stack.Count < 1 ? Errors.Underflow(1) : running.Stack.Pop() != 0 ? Result.Ok : new Error(Errors.AssertionFailed, assertion.Message), Effect.Pop);

                return Result.Ok;
            }),

        ["assert-level", """
            ( -- addr )

            Leaves the address of a variable that says which assertions are compiled.
            It starts at 1, which compiles ASSERT0(, ASSERT1( and ASSERT(, and leaves out ASSERT2( and ASSERT3(.
            Set it before the definitions that it should change:

                0 ASSERT-LEVEL !
                : HALF ( n -- n/2 )  ASSERT( DUP 2 MOD 0= )  2/ ;
                7 HALF .  \ 3

            ASSERT-LEVEL is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ASSERT(, ASSERT0(, ASSERT2(, ASSERT3(
            """
        ] =
            Constant(State.AssertLevel),
    };

    private static Word Assertion(int level, string name) => Compiling(state => {
        if (level <= state.Memory[State.AssertLevel]) {
            state.Compiler.Control.Add(new AssertSys(name, state.Location(column: -1) is { } where ? $"Assertion failed at {where}." : "Assertion failed."));
            return Result.Ok;
        }

        var line = state.Source.Line;
        var column = state.TokenStart + 1;

        state.Tokens.ReadUntil(')', out var closed);

        while (!closed && state.Source is FileSource) {
            if (!state.Refill()) {
                return new Error(Errors.EndOfFile, $"Unclosed {name}.") { Opened = (line, column) };
            }

            state.Tokens.ReadUntil(')', out closed);
        }

        return Result.Ok;
    });

    private static T[] Above<T>(Stack<T> stack, int depth) where T : struct {
        var items = new T[Math.Max(stack.Count - depth, 0)];

        for (var i = 0; i < items.Length; i++) {
            items[i] = stack.PeekAt(items.Length - 1 - i);
        }

        return items;
    }

    private static bool FloatsMatch(State state, double[] expected, double[] actual) {
        var relative = BitConverter.Int64BitsToDouble(state.Memory[State.RelativeNear]);
        var absolute = BitConverter.Int64BitsToDouble(state.Memory[State.AbsoluteNear]);

        for (var i = 0; i < expected.Length; i++) {
            if (!Near(actual[i], expected[i], 0) && (state.ExactFloats || !Near(actual[i], expected[i], -relative) && !Near(actual[i], expected[i], absolute))) {
                return false;
            }
        }

        return true;
    }

    private static string Shown(State state, long[] cells, double[] floats, BigInteger[] bigs) =>
        Items(cells, floats, bigs, state.Radix > 0 ? state.Radix : 10) is { Length: > 0 } items ? items : "nothing";

    private static string Items(long[] cells, double[] floats, BigInteger[] bigs, int radix) {
        var items = new StringBuilder();

        foreach (var cell in cells) {
            items.Append(items.Length > 0 ? " " : "").Append(Number.Format(cell, radix));
        }

        if (floats.Length > 0) {
            items.Append(items.Length > 0 ? " F:" : "F:");

            foreach (var value in floats) {
                items.Append(' ').Append(Shortest(value));
            }
        }

        if (bigs.Length > 0) {
            items.Append(items.Length > 0 ? " B:" : "B:");

            foreach (var value in bigs) {
                items.Append(' ').Append(Number.Format(value, radix));
            }
        }

        return items.ToString();

        static string Shortest(double value) {
            for (var precision = 15; ; precision++) {
                var text = Number.FormatFixed(value, precision);

                if (precision == 17 || !double.IsFinite(value) || double.Parse(text, CultureInfo.InvariantCulture) == value) {
                    return text;
                }
            }
        }
    }

    private static (string? File, int Line, int Column) Place(State state) =>
        state.Reading() is ({ } file, var column)
            ? (file.FullPath, file.Line, column)
            : (null, state.Source.Line, state.TokenStart + 1);

    private static bool Chosen((string File, int Line) only, (string? File, int Line, int Column) place) =>
        place.Line == only.Line && string.Equals(place.File, only.File, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    private static Result SkipTest(State state) {
        var line = state.Source.Line;
        var column = state.TokenStart + 1;

        while (true) {
            var token = state.Tokens.Next();

            if (token.IsEmpty) {
                if (!state.Refill()) {
                    return state.Source is FileSource
                        ? Errors.Mismatch("Unclosed t{.") with { Opened = (line, column) }
                        : Result.Ok;
                }

                continue;
            }

            if (token.Equals("}t", StringComparison.OrdinalIgnoreCase)) {
                return Result.Ok;
            }
        }
    }

    private static void Fail(State state, string problem, string test, string? where, params string[] details) {
        state.Testing.TestsFailed++;
        state.Memory[State.TestErrors]++;

        if (state.Testing.Results is not null) {
            return;
        }

        state.Output.EndLine();
        state.Output.WriteLine(where is null ? $"{problem}: {test.Trim()}" : state.Reading() is null ? $"{where}: {problem}: {test.Trim()}" : $"{where}: error: {problem}: {test.Trim()}");

        foreach (var detail in details) {
            state.Output.WriteLine($"  {detail}");
        }
    }
}
