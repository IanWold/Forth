using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using Forth.Embedding;

namespace Alerts.Tests;

public class LifetimeTests {
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);

    [Fact]
    public void InterpretersShareNothing() {
        var first = new StringWriter();
        var second = new StringWriter();
        using var a = new Interpreter(new InterpreterOptions { Output = first, Errors = first });
        using var b = new Interpreter(new InterpreterOptions { Output = second, Errors = second });

        Assert.Null(a.Evaluate("""
            VARIABLE TALLY  5 TALLY !
            : DUP ( x -- x x )  DROP 1 1 ;
            : SHOW ( -- )  TALLY @ .  7 DUP . . ;
            """,
            Stop
        ));
        Assert.Null(b.Evaluate("""
            VARIABLE TALLY  9 TALLY !
            : SHOW ( -- )  TALLY @ .  7 DUP . . ;
            """,
            Stop
        ));
        first.GetStringBuilder().Clear();

        Assert.Null(a.Evaluate("SHOW", Stop));
        Assert.Null(b.Evaluate("SHOW", Stop));
        Assert.Equal("5 1 1 ", first.ToString());
        Assert.Equal("9 7 7 ", second.ToString());
        Assert.Equal(ErrorCodes.Undefined, b.Evaluate("LEFT-OVER", Stop)?.Code);
        Assert.Null(a.Evaluate(": LEFT-OVER ( -- ) ;", Stop));
        Assert.Null(b.Find("LEFT-OVER"));
        Assert.Throws<ArgumentException>(() => b.Stacks.Push(a.Find("LEFT-OVER")!.Value));
    }

    [Fact]
    public async Task InterpretersRunSideBySide() {
        var alone = Day();
        var together = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Factory.StartNew(Day, Stop, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

        Assert.All(together, alerts => Assert.Equal(alone, alerts));

        static List<string> Day() {
            using var host = new AlertHost(new InterpreterOptions { Output = TextWriter.Null, Errors = TextWriter.Null });
            var station = new Station("roof") { Forecast = Forecast };
            List<string> alerts = [];

            Assert.Null(host.Load(Path.Combine(AppContext.BaseDirectory, "rules.fth")));
            host.Add(station);

            for (var hour = 0; hour < 200; hour++) {
                station.Latest = new(hour % 30 - 5, hour * 7 % 100, hour * 11 % 80);
                alerts.AddRange(host.Check(Stop).Select(alert => $"{hour} {alert.Text}"));
                Assert.Empty(host.Problems);
            }

            return alerts;
        }

        static async Task<int> Forecast(CancellationToken cancellation) {
            await Task.Yield();
            return 0;
        }
    }

    [Fact]
    public async Task WordsWrittenInForthRunSideBySide() {
        var stations = Enumerable.Range(1, 8).ToList();
        var together = await Task.WhenAll(stations.Select(station => Task.Factory.StartNew(() => Summary(station), Stop, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

        Assert.Equal(stations.Select(station => $"0 {2 * station}. {3 * station}. "), together);

        static string Summary(int station) {
            var output = new StringWriter();
            using var forth = new Interpreter(new InterpreterOptions { Output = output, Errors = output });

            Assert.Null(forth.Evaluate($$"""
                CREATE GUSTS  3 FLOATS ALLOT
                {{station}}E GUSTS F!  {{3 * station}}E GUSTS FLOAT+ F!  {{2 * station}}E GUSTS 2 FLOATS + F!
                VARIABLE WRONG
                : TYPICAL ( -- ) ( F: -- r )  GUSTS 3 FMEDIAN ;
                : STRONGEST ( -- ) ( F: -- r )  GUSTS 3 100E FPERCENTILE ;
                : AGREES ( -- flag )  TYPICAL {{2 * station}}E F=  STRONGEST {{3 * station}}E F=  AND ;
                : CHECK ( n -- )  0 ?DO  AGREES 0= IF  1 WRONG +!  THEN  LOOP ;
                10000 CHECK  WRONG ?  TYPICAL F.  STRONGEST F.
                """,
                Stop
            ));

            return output.ToString();
        }
    }

    [Fact]
    public async Task CancelStopsASpinningRule() {
        using var host = new AlertHost(Quiet());
        var started = Signal(host.Interpreter);

        Assert.Null(host.Interpreter.Evaluate(": STUCK ( station -- )  DROP STARTED  BEGIN AGAIN ;  ' STUCK RULE", Stop));
        host.Add(new Station("roof"));

        var check = Task.Run(() => host.Check(Stop), Stop);

        await started.WaitAsync(Stop);
        host.Interpreter.Cancel();

        Assert.Empty(await check);
        Assert.Equal(ErrorCodes.UserInterrupt, Assert.Single(host.Problems).Error.Code);
        Assert.Null(host.Interpreter.Evaluate("1 DROP", Stop));
    }

    [Fact]
    public async Task TokenStopsASpinningRule() {
        using var host = new AlertHost(Quiet());
        using var cancellation = new CancellationTokenSource();
        var started = Signal(host.Interpreter);

        Assert.Null(host.Interpreter.Evaluate(": STUCK ( station -- )  DROP STARTED  BEGIN AGAIN ;  ' STUCK RULE", Stop));
        host.Add(new Station("roof"));

        var check = Task.Run(() => host.Check(cancellation.Token), Stop);

        await started.WaitAsync(Stop);
        await cancellation.CancelAsync();

        Assert.Empty(await check);
        Assert.Equal(ErrorCodes.UserInterrupt, Assert.Single(host.Problems).Error.Code);
        Assert.Equal(ErrorCodes.UserInterrupt, host.Interpreter.Evaluate("1 DROP", cancellation.Token)?.Code);
    }

    [Fact]
    public async Task CancelLandsOnce() {
        var output = new StringWriter();
        using var forth = new Interpreter(new InterpreterOptions { Output = output, Errors = output });
        var started = Signal(forth);

        var call = Task.Run(
            () => forth.Evaluate(
                """
                : SPIN ( -- )  STARTED  BEGIN AGAIN ;
                : SWALLOW ( -- )  ['] SPIN CATCH .  3 0 DO  I .  LOOP ;
                SWALLOW
                """,
                Stop
            ),
            Stop
        );

        await started.WaitAsync(Stop);
        forth.Cancel();

        Assert.Null(await call);
        Assert.Equal("-28 0 1 2 ", output.ToString());
    }

    [Fact]
    public void CancelWhileIdleDoesNothing() {
        var output = new StringWriter();
        using var forth = new Interpreter(new InterpreterOptions { Output = output, Errors = output });

        forth.Cancel();

        Assert.Null(forth.Evaluate(": COUNTED ( -- n )  0  100000 0 DO  1+  LOOP ;  COUNTED .", Stop));
        Assert.Equal("100000 ", output.ToString());
    }

    [Fact]
    public async Task CancelEndsAWaitingForecast() {
        var asked = new SemaphoreSlim(0);
        var abandoned = new TaskCompletionSource();
        using var host = new AlertHost(Quiet());

        Assert.Null(host.Load(Path.Combine(AppContext.BaseDirectory, "rules.fth")));
        host.Add(new Station("roof") { Forecast = Forever });

        var check = Task.Run(() => host.Check(Stop), Stop);

        await asked.WaitAsync(Stop);
        host.Interpreter.Cancel();

        Assert.Empty(await check);
        Assert.Equal(ErrorCodes.UserInterrupt, Assert.Single(host.Problems).Error.Code);
        await abandoned.Task.WaitAsync(Stop);

        async Task<int> Forever(CancellationToken cancellation) {
            cancellation.Register(() => abandoned.SetResult());
            asked.Release();
            await Task.Delay(Timeout.Infinite, cancellation);
            return 0;
        }
    }

    [Fact]
    public void DisposeEndsEveryTask() {
        var file = Path.Combine(Path.GetTempPath(), $"alerts-{Guid.NewGuid():N}.txt");
        List<long> released = [];

        try {
            var (elapsed, error, interpreter) = Disposed(file, released);

            Assert.True(elapsed < Limit + TimeSpan.FromSeconds(1), $"Dispose took {elapsed}.");
            Assert.Equal("The interpreter was disposed.", error?.Message);
            Assert.Equal([0, 1, 2, 3, 4], released.Order());
            Assert.Equal("Logged.", File.ReadAllText(file).TrimEnd());
            Assert.True(Collected(interpreter), "The interpreter is still reachable after Dispose.");
        }
        finally {
            File.Delete(file);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static (TimeSpan, ForthError?, WeakReference) Disposed(string file, List<long> released) {
            var forth = new Interpreter(new InterpreterOptions { Output = TextWriter.Null, Errors = TextWriter.Null, DisposeTimeout = Limit });
            var started = Signal(forth);

            forth.Define("RELEASED", "( n -- )\n\nTells the test that release n ran.", stacks => {
                var n = stacks.Pop();

                lock (released) {
                    released.Add(n);
                }
            });

            var call = Task.Run(
                () => forth.Evaluate(
                    $$"""
                    \ Four tasks for Dispose to end: one waits on a channel, one sleeps in a loop, one catches its cancellation and carries on, and one never waits.

                    0 CHANNEL VALUE NOTHING
                    TASK RECEIVER  RECEIVER CONSTRUCT
                    TASK SLEEPER  SLEEPER CONSTRUCT
                    TASK STUBBORN  STUBBORN CONSTRUCT
                    TASK SPINNER  SPINNER CONSTRUCT

                    : RECEIVING ( -- )  1 ['] RELEASED EXECUTE-LATER DROP  NOTHING RECEIVE 2DROP ;
                    : SLEEPING ( -- )  2 ['] RELEASED EXECUTE-LATER DROP  BEGIN  10 MS  AGAIN ;
                    : CARRYING-ON ( -- )  3 ['] RELEASED EXECUTE-LATER DROP  BEGIN  [: BEGIN  10 MS  AGAIN ;] CATCH DROP  AGAIN ;
                    : SPINNING ( -- )  4 ['] RELEASED EXECUTE-LATER DROP  STARTED  BEGIN AGAIN ;

                    0 ' RELEASED EXECUTE-LATER DROP
                    S" {{file}}" W/O CREATE-FILE THROW VALUE LOG
                    S" Logged." LOG WRITE-LINE THROW

                    ' RECEIVING RECEIVER START-TASK  ' SLEEPING SLEEPER START-TASK  ' CARRYING-ON STUBBORN START-TASK  ' SPINNING SPINNER START-TASK
                    PAUSE
                    """,
                    Stop
                ),
                Stop
            );

            started.Wait(Stop);

            var timer = Stopwatch.StartNew();

            forth.Dispose();

            var elapsed = timer.Elapsed;

            return (elapsed, call.Result, new WeakReference(forth));
        }
    }

    [Fact]
    public async Task DisposeEndsARunningCall() {
        var forth = new Interpreter(new InterpreterOptions { Output = TextWriter.Null, Errors = TextWriter.Null, DisposeTimeout = Limit });
        var started = Signal(forth);

        var call = Task.Run(() => forth.Evaluate(": HOLD-ON ( -- )  STARTED  BEGIN  ['] PAUSE CATCH DROP  AGAIN ;  HOLD-ON", Stop), Stop);

        await started.WaitAsync(Stop);

        var timer = Stopwatch.StartNew();

        forth.Dispose();

        Assert.True(timer.Elapsed < Limit, $"Dispose took {timer.Elapsed}.");

        var error = await call;

        Assert.Equal(ErrorCodes.UserInterrupt, error?.Code);
        Assert.Equal("The interpreter was disposed.", error?.Message);
        Assert.Throws<ObjectDisposedException>(() => forth.Evaluate("1", Stop));
        Assert.Throws<ObjectDisposedException>(() => forth.Stacks.Depth);
    }

    [Fact]
    public async Task CallsRunOneAtATime() {
        using var forth = new Interpreter(Quiet());
        var started = Signal(forth);

        forth.Define("REENTER", "( -- )\n\nCalls back into its own interpreter.", _ => forth.Evaluate("1", Stop));

        var call = Task.Run(() => forth.Evaluate(": SPIN ( -- )  STARTED  BEGIN AGAIN ;  SPIN", Stop), Stop);

        await started.WaitAsync(Stop);

        Assert.Throws<InvalidOperationException>(() => forth.Evaluate("1", Stop));
        Assert.Throws<InvalidOperationException>(() => forth.Stacks.Push(1));
        Assert.Throws<InvalidOperationException>(() => forth.Find("SPIN"));

        forth.Cancel();

        Assert.Equal(ErrorCodes.UserInterrupt, (await call)?.Code);

        var reentered = forth.Evaluate("REENTER", Stop);

        Assert.Equal(ErrorCodes.Unsupported, reentered?.Code);
        Assert.IsType<InvalidOperationException>(reentered?.Exception);
    }

    [Fact]
    public void MainTaskRunsOnTheCallingThread() {
        using var forth = new Interpreter(Quiet());
        List<int> threads = [];
        int? worker = null;
        ForthError? error = null;

        forth.Define("NOTE-THREAD", "( -- )\n\nTells the test which thread runs the word.", _ => threads.Add(Environment.CurrentManagedThreadId));

        Assert.Null(forth.Evaluate("NOTE-THREAD", Stop));

        var thread = new Thread(() => {
            worker = Environment.CurrentManagedThreadId;
            error = forth.Evaluate("NOTE-THREAD  TASK HELPER  HELPER CONSTRUCT  ' NOTE-THREAD HELPER START-TASK  HELPER JOIN", Stop);
        });

        thread.Start();
        thread.Join();

        Assert.Null(error);
        Assert.Equal(3, threads.Count);
        Assert.Equal(Environment.CurrentManagedThreadId, threads[0]);
        Assert.Equal(worker, threads[1]);
        Assert.DoesNotContain(threads[2], (int[])[threads[0], threads[1]]);
    }

    [Fact]
    public void XtKeepsItsWordUntilMarkerForgetsIt() {
        using var forth = new Interpreter(Quiet());

        Assert.Null(forth.Evaluate("MARKER FORGET-RULES  : LEVEL ( -- n )  1 ;", Stop));

        var level = forth.Find("LEVEL")!.Value;

        Assert.Null(forth.Evaluate(": LEVEL ( -- n )  2 ;  : OTHER ( -- )  ;", Stop));
        Assert.NotEqual(level, forth.Find("LEVEL"));
        Assert.Null(forth.Execute(level, Stop));
        Assert.Equal(1, forth.Stacks.Pop());
        Assert.Null(forth.Execute(forth.Find("LEVEL")!.Value, Stop));
        Assert.Equal(2, forth.Stacks.Pop());
        Assert.Null(forth.Evaluate("FORGET-RULES", Stop));
        Assert.Null(forth.Find("LEVEL"));
        Assert.Null(forth.Find("OTHER"));

        var forgotten = forth.Execute(level, Stop);

        Assert.Equal(ErrorCodes.Forgotten, forgotten?.Code);
        Assert.Equal("LEVEL was forgotten by FORGET-RULES.", forgotten?.Message);
        Assert.Equal(0, forth.Stacks.Depth);
        Assert.Null(forth.Evaluate("VARIABLE LEVEL  99 LEVEL !  : LEVEL ( -- n )  LEVEL @ ;", Stop));
        Assert.Equal(ErrorCodes.Forgotten, forth.Execute(level, Stop)?.Code);
        Assert.Null(forth.Execute(forth.Find("LEVEL")!.Value, Stop));
        Assert.Equal(99, forth.Stacks.Pop());

        forth.Stacks.Push(level);

        Assert.Equal(ErrorCodes.Forgotten, Assert.Throws<ForthException>(() => forth.Stacks.PopXt()).Code);
    }

    [Fact]
    public void ByeSetsTheExitStatus() {
        using var main = new Interpreter(Quiet());
        using var task = new Interpreter(Quiet());

        Assert.Null(main.Evaluate("3 (BYE)  .\" Never printed.\"", Stop));
        Assert.Equal(3, main.ExitStatus);
        Assert.Throws<InvalidOperationException>(() => main.Evaluate("1", Stop));

        Assert.Null(task.Evaluate("TASK LEAVER  LEAVER CONSTRUCT  : LEAVING ( -- )  4 (BYE) ;  ' LEAVING LEAVER START-TASK  LEAVER JOIN", Stop));
        Assert.Equal(4, task.ExitStatus);
    }

    [Theory]
    [InlineData("' LEAVING RUN-XT  .\" Never printed.\"")]
    [InlineData("' LEAVING RUN-XT-ANYWAY  .\" Never printed.\"")]
    [InlineData("TASK LEAVER  LEAVER CONSTRUCT  :NONAME ( -- )  ['] LEAVING RUN-XT ; LEAVER START-TASK  LEAVER JOIN  .\" Never printed.\"")]
    public void ByeInsideAHostsWordEndsTheProgram(string source) {
        var output = new StringWriter();
        using var forth = new Interpreter(new InterpreterOptions { Output = output, Errors = output });

        forth.Define("RUN-XT", "( xt -- )\n\nRuns a word.", stacks => stacks.Execute(stacks.PopXt()));
        forth.Define("RUN-XT-ANYWAY", "( xt -- )\n\nRuns a word, and ignores its error.", stacks => {
            try {
                stacks.Execute(stacks.PopXt());
            }
            catch (ForthException) {
            }
        });

        Assert.Null(forth.Evaluate($": LEAVING ( -- )  3 (BYE) ;  {source}", Stop));
        Assert.Equal(3, forth.ExitStatus);
        Assert.Equal("", output.ToString());
    }

    [Fact]
    public void InterpretersCanCallEachOther() {
        using var first = new Interpreter(Quiet());
        using var second = new Interpreter(Quiet());

        Assert.Null(first.Evaluate(": DOUBLE ( n -- n )  2* ;", Stop));

        var twice = first.Find("DOUBLE")!.Value;

        second.Define("DOUBLE-FIRST", "( -- )\n\nDoubles the number on the first interpreter's stack.", _ => {
            first.Stacks.Execute(twice);
            first.Stacks.Wait(cancellation => Task.Delay(1, cancellation));
        });
        first.Define("ASK-SECOND", "( n -- n )\n\nHas the second interpreter double the number.", _ => Assert.Null(second.Evaluate("DOUBLE-FIRST", Stop)), waits: true);

        Assert.Null(first.Evaluate("21 ASK-SECOND", Stop));
        Assert.Equal(42, first.Stacks.Pop());
        Assert.Throws<InvalidOperationException>(() => first.Stacks.Execute(twice));
    }

    [Fact]
    public void FailureNothingJoinsGoesToTheHost() {
        var errors = new StringWriter();
        ForthError? failure = null;
        using var forth = new Interpreter(new InterpreterOptions { Output = TextWriter.Null, Errors = errors, TaskFailed = error => failure = error });

        Assert.Null(forth.Evaluate("TASK DIVIDER  DIVIDER CONSTRUCT  : DIVIDE ( -- )  1 0 / DROP ;  ' DIVIDE DIVIDER START-TASK", Stop));
        Assert.Null(failure);
        Assert.Null(forth.AwaitTasks(Stop));
        Assert.Equal(-10, failure?.Code);
        Assert.Equal("DIVIDER", failure?.Task);
        Assert.Contains(failure!.Message, errors.ToString());
    }

    [Fact]
    public void AwaitTasksReportsADeadlock() {
        using var forth = new Interpreter(Quiet());

        Assert.Null(forth.Evaluate("0 CHANNEL VALUE NOTHING  TASK WAITER  WAITER CONSTRUCT  : WAITING ( -- )  NOTHING RECEIVE 2DROP ;  ' WAITING WAITER START-TASK", Stop));
        Assert.Equal(ErrorCodes.Deadlock, forth.AwaitTasks(Stop)?.Code);
    }

    [Fact]
    public void StacksCarryValuesBothWays() {
        using var forth = new Interpreter(Quiet());

        Assert.Null(forth.Evaluate(": AREA ( w h -- n )  * ;  : HALF ( F: r -- r )  2E0 F/ ;  : SHOUT ( addr u -- addr u )  UPPER ;", Stop));

        forth.Stacks.Push(6);
        forth.Stacks.Push(7);
        Assert.Null(forth.Execute(forth.Find("area")!.Value, Stop));
        Assert.Equal(42, forth.Stacks.Pop());

        forth.Stacks.Push(5.0);
        Assert.Null(forth.Execute(forth.Find("HALF")!.Value, Stop));
        Assert.Equal(2.5, forth.Stacks.PopFloat());

        forth.Stacks.Push("Grüße 🌦");
        Assert.Null(forth.Execute(forth.Find("SHOUT")!.Value, Stop));
        Assert.Equal("GRÜSSE 🌦", forth.Stacks.PopString());

        forth.Stacks.Push(forth.Find("AREA")!.Value);
        Assert.Equal("AREA", forth.Stacks.PopXt().Name);

        Assert.Equal(0, forth.Stacks.Depth);
        Assert.Equal(ErrorCodes.StackUnderflow, Assert.Throws<ForthException>(() => forth.Stacks.Pop()).Code);
        Assert.Equal(ErrorCodes.FloatStackUnderflow, Assert.Throws<ForthException>(() => forth.Stacks.PopFloat()).Code);

        forth.Stacks.Push(12345);
        Assert.Equal(ErrorCodes.InvalidToken, Assert.Throws<ForthException>(() => forth.Stacks.PopXt()).Code);
    }

    [Fact]
    public void PushedStringsLastUntilTheNextCallReturns() {
        var output = new StringWriter();
        using var forth = new Interpreter(new InterpreterOptions { Output = output, Errors = output });

        Assert.Null(forth.Evaluate("""
            : SAME-AFTER-MAKING ( addr1 u1 addr2 u2 -- flag )  1 N>S 2DROP  COMPARE 0= ;
            : FIRST-OF-NINE ( addr1 u1 ... addr9 u9 -- flag )  8 0 DO 2DROP LOOP  S" s0" COMPARE 0= ;
            2VARIABLE KEPT
            : KEEP ( addr u -- )  KEPT 2! ;
            """,
            Stop
        ));

        forth.Stacks.Push("rain");
        forth.Stacks.Push("rain");
        Assert.Null(forth.Execute(forth.Find("SAME-AFTER-MAKING")!.Value, Stop));
        Assert.True(forth.Stacks.PopFlag());

        foreach (var i in Enumerable.Range(0, 9)) {
            forth.Stacks.Push($"s{i}");
        }

        Assert.Null(forth.Execute(forth.Find("FIRST-OF-NINE")!.Value, Stop));
        Assert.True(forth.Stacks.PopFlag());

        forth.Stacks.Push("hail");
        Assert.Null(forth.Execute(forth.Find("KEEP")!.Value, Stop));
        Assert.Equal(ErrorCodes.InvalidAddress, forth.Evaluate("KEPT 2@ DROP C@", Stop)?.Code);
        Assert.Equal(0, forth.Stacks.Depth);

        forth.Define("TWO-NAMES", "( -- addr1 u1 addr2 u2 )\n\nLeaves the names of two stations.", stacks => {
            stacks.Push("hill");
            stacks.Push("roof");
        });
        output.GetStringBuilder().Clear();

        Assert.Null(forth.Evaluate("TWO-NAMES COMPARE .  HELP TWO-NAMES", Stop));
        Assert.StartsWith("-1 ", output.ToString());
        Assert.Contains("Leaves the names of two stations.\nEach string is short-lived", output.ToString());
    }

    [Fact]
    public void DefineRefusesHelpWithoutAStackEffect() {
        using var forth = new Interpreter(Quiet());

        Assert.Throws<ArgumentException>(() => forth.Define("VAGUE", "Does something.", _ => { }));
        Assert.Throws<ArgumentException>(() => forth.Define("TWO WORDS", "( -- )\n\nHas a space.", _ => { }));
        Assert.Equal(ErrorCodes.Undefined, forth.Evaluate("VAGUE", Stop)?.Code);
    }

    [Fact]
    public void NumbersAndCaseIgnoreTheHostsCulture() {
        var culture = CultureInfo.CurrentCulture;

        try {
            foreach (var name in (string[])["de-DE", "tr-TR"]) {
                var output = new StringWriter();
                using var forth = new Interpreter(new InterpreterOptions { Output = output, Errors = output });

                CultureInfo.CurrentCulture = new CultureInfo(name);

                Assert.Null(forth.Evaluate("1.5E0 F.  S\" 2.25\" >FLOAT DROP F.  1 2 nip .  S\" ilk\" UPPER TYPE", Stop));
                Assert.Equal("1.5 2.25 2 ILK", output.ToString());
            }
        }
        finally {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static CancellationToken Stop =>
        TestContext.Current.CancellationToken;

    private static InterpreterOptions Quiet() =>
        new() { Output = TextWriter.Null, Errors = TextWriter.Null };

    private static SemaphoreSlim Signal(Interpreter forth) {
        var started = new SemaphoreSlim(0);

        forth.Define("STARTED", "( -- )\n\nTells the test that the word has started.", _ => started.Release());

        return started;
    }

    private static bool Collected(WeakReference reference) {
        for (var i = 0; i < 10 && reference.IsAlive; i++) {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        return !reference.IsAlive;
    }
}
