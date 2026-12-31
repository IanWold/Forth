using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace Forth.Tests;

public class SignalTests {
    private const string Waiting = """
        : GOODBYE ( x -- )  DROP ." Released" CR ;
        0 ' GOODBYE EXECUTE-LATER DROP
        ." Waiting" CR  STDOUT FLUSH-FILE THROW

        """;

    private static readonly string Library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));

    private static string Forth =>
        Path.Combine(AppContext.BaseDirectory, "ians-forth");

    [Theory(Timeout = 30_000)]
    [InlineData("INT", 130)]
    [InlineData("TERM", 143)]
    [InlineData("HUP", 129)]
    public async Task ASignalEndsAScriptInOrder(string signal, int code) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace($"{nameof(ASignalEndsAScriptInOrder)}-{signal}", ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((code, "Released\n", ""), await Signalled(Start(workspace, Forth, "wait.fth"), [signal], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("TERM", 143)]
    [InlineData("HUP", 129)]
    public async Task ASignalFinishesTheLayersLeftOpen(string signal, int code) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;

        const string unfinished = """
            S" readings.txt.gz" W/O BIN CREATE-FILE THROW OPEN-GZIP THROW VALUE READINGS
            S" 2026-12-25 ws-07 19.5" READINGS WRITE-LINE THROW

            """;
        var workspace = await Workspace($"{nameof(ASignalFinishesTheLayersLeftOpen)}-{signal}", ("wait.fth", $"{unfinished}{Waiting}60000 MS\n"));

        Assert.Equal((code, "Released\n", ""), await Signalled(Start(workspace, Forth, "wait.fth"), [signal], cancellation));

        using var reader = Start(workspace, Forth, "-e", """S" readings.txt.gz" R/O BIN OPEN-FILE THROW OPEN-GUNZIP THROW STDOUT COPY-FID THROW BYE""");
        var errors = reader.StandardError.ReadToEndAsync(cancellation);
        var printed = await reader.StandardOutput.ReadToEndAsync(cancellation);

        await reader.WaitForExitAsync(cancellation);

        Assert.Equal(("2026-12-25 ws-07 19.5\n", "", 0), (printed, await errors, reader.ExitCode));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("-e", "INCLUDE wait.fth")]
    [InlineData("--test", "wait.fth")]
    [InlineData("--debug", "wait.fth")]
    [InlineData("--watch", "wait.fth")]
    public async Task ASignalEndsEachWayOfRunningInOrder(string option, string argument) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace($"{nameof(ASignalEndsEachWayOfRunningInOrder)}{option}", ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((143, "Released\n", ""), await Signalled(Start(workspace, Forth, option, argument), ["TERM"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalEndsAProfiledProgramAndShowsTheProfile() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalEndsAProfiledProgramAndShowsTheProfile), ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));
        var (code, output, errors) = await Signalled(Start(workspace, Forth, "--profile", "wait.fth"), ["TERM"], cancellation);

        Assert.Equal((143, "Released\n"), (code, output));
        Assert.StartsWith("Calls  Working  Waiting  Word\n", errors);
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalEndsCodeRunOnEachLineInOrder() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalEndsCodeRunOnEachLineInOrder), ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));
        using var forth = Start(workspace, Forth, "-n", "2DROP S\" wait.fth\" INCLUDED");

        await forth.StandardInput.WriteLineAsync("first".AsMemory(), cancellation);
        await forth.StandardInput.FlushAsync(cancellation);

        Assert.Equal((143, "Released\n", ""), await Signalled(forth, ["TERM"], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("TERM", 143, "Terminated")]
    [InlineData("HUP", 129, "Hangup")]
    public async Task AProgramThatASignalStopsEndsAsKilledByIt(string signal, int code, string report) {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Reads what Linux's sh says about a program that a signal ended.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace($"{nameof(AProgramThatASignalStopsEndsAsKilledByIt)}-{signal}", ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));
        using var shell = Start(workspace, "sh", "-c", "\"$0\" wait.fth; echo \"status $?\"", Forth);

        try {
            var errors = shell.StandardError.ReadToEndAsync(cancellation);

            Assert.Equal("Waiting", await shell.StandardOutput.ReadLineAsync(cancellation));

            using (var kill = Process.Start("pkill", [$"-{signal}", "-P", shell.Id.ToString()])!) {
                await kill.WaitForExitAsync(cancellation);
            }

            await shell.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            Assert.Equal($"Released\nstatus {code}\n", await shell.StandardOutput.ReadToEndAsync(cancellation));
            Assert.Contains(report, await errors);
        }
        finally {
            shell.Kill(entireProcessTree: true);
        }
    }

    [Fact(Timeout = 60_000)]
    public async Task ASignalEndsABuiltProgramInOrder() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalEndsABuiltProgramInOrder), ("source/wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));

        using (var build = Start(workspace, Forth, "--build", "source/wait.fth", "-o", "wait")) {
            await build.WaitForExitAsync(cancellation);

            Assert.Equal((0, ""), (build.ExitCode, await build.StandardError.ReadToEndAsync(cancellation)));
        }

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(workspace, name));
        }

        Assert.Equal((143, "Released\n", ""), await Signalled(Start(workspace, Path.Combine(workspace, "wait")), ["TERM"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalAtThePromptEndsTheSessionInOrder() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalAtThePromptEndsTheSessionInOrder));
        using var forth = Start(workspace, Forth);

        await forth.StandardInput.WriteLineAsync(Waiting.ReplaceLineEndings(" ").AsMemory(), cancellation);
        await forth.StandardInput.FlushAsync(cancellation);

        var (code, output, errors) = await Signalled(forth, ["TERM"], cancellation);

        Assert.Equal((143, ""), (code, errors));
        Assert.Contains("Released", output);
    }

    [Fact(Timeout = 30_000)]
    public async Task ASecondSignalBeforeTheFirstLandsEndsAtOnce() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));
        var workspace = await Workspace(nameof(ASecondSignalBeforeTheFirstLandsEndsAtOnce), ("stuck.fth", $"""
            C-LIBRARY stuck
            S" ctest" ADD-LIB
            C-FUNCTION STUCK announce_sleep_ms int -- void
            END-C-LIBRARY
            {Waiting}20000 STUCK
            .( Never) CR
            """));

        Directory.CreateDirectory(Path.Combine(workspace, "lib", Platform.Rid));
        File.Copy(library, Path.Combine(workspace, "lib", Platform.Rid, Platform.LibraryFile("ctest")));

        Assert.Equal((143, "Napping\n", ""), await Signalled(Start(workspace, Forth, "stuck.fth"), ["Napping", "TERM", "TERM"], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("", false, "INT", 130)]
    [InlineData("BLOCKING", false, "INT", 130)]
    [InlineData("", true, "INT", 130)]
    [InlineData("BLOCKING", true, "INT", 130)]
    [InlineData("BLOCKING", false, "TERM", 143)]
    [InlineData("", true, "HUP", 129)]
    public async Task ASignalStopsACFunctionThatReturnsEarly(string blocking, bool task, string signal, int code) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var ticking = task ? "TASK TICKING  TICKING CONSTRUCT  :NONAME ( -- )  BEGIN PAUSE AGAIN ; TICKING START-TASK\n" : "";
        var workspace = await Workspace($"{nameof(ASignalStopsACFunctionThatReturnsEarly)}-{blocking}{task}{signal}", ("nap.fth", $"""
            C-LIBRARY napping
            S" {Library}" ADD-LIB
            C-FUNCTION NAP announce_usleep uint -- int
            {blocking}
            END-C-LIBRARY
            {ticking}{Waiting}10000000 NAP DROP
            .( Never) CR
            """
        ));

        Assert.Equal((code, "Napping\nReleased\n", ""), await Signalled(Start(workspace, Forth, "nap.fth"), ["Napping", signal], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("")]
    [InlineData("BLOCKING")]
    public async Task CtrlCAtThePromptStopsACFunctionThatReturnsEarly(string blocking) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace($"{nameof(CtrlCAtThePromptStopsACFunctionThatReturnsEarly)}{blocking}");
        using var forth = Start(workspace, Forth);

        try {
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.StandardInput.WriteLineAsync($"C-LIBRARY napping  S\" {Library}\" ADD-LIB  C-FUNCTION NAP announce_usleep uint -- int  {blocking}  END-C-LIBRARY  10000000 ' NAP CATCH .".AsMemory(), cancellation);
            await forth.StandardInput.FlushAsync(cancellation);

            Assert.Equal("Napping", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            await Send(forth, "INT", cancellation);
            await forth.StandardInput.WriteLineAsync("BYE".AsMemory(), cancellation);
            forth.StandardInput.Close();
            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(5), cancellation);

            Assert.StartsWith("-28 ", await forth.StandardOutput.ReadToEndAsync(cancellation));
            Assert.Empty(await errors);
        }
        finally {
            forth.Kill();
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task CtrlCAtThePromptStopsAnSQLiteQuery() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(CtrlCAtThePromptStopsAnSQLiteQuery));
        var sqlite = OperatingSystem.IsMacOS() ? "/usr/lib/libsqlite3.dylib" : "libsqlite3.so.0";
        using var forth = Start(workspace, Forth);

        try {
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.StandardInput.WriteLineAsync($$"""C-LIBRARY announcing  S" {{Library}}" ADD-LIB  C-FUNCTION ANNOUNCE-QUERIES announce_queries s -- int  END-C-LIBRARY  S" {{sqlite}}" ANNOUNCE-QUERIES THROW  REQUIRE sqlite  ALSO SQL  S" :memory:" OPEN-SQLITE VALUE WEATHER  S" WITH RECURSIVE n(i) AS (SELECT announce() UNION ALL SELECT i + 1 FROM n) SELECT count(*) FROM n" WEATHER PREPARE VALUE ENDLESS  .( Waiting) CR  STDOUT FLUSH-FILE THROW  ENDLESS ' STEP CATCH .""".AsMemory(), cancellation);
            await forth.StandardInput.FlushAsync(cancellation);

            Assert.Equal("Waiting", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());
            Assert.Equal("Querying", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            await Send(forth, "INT", cancellation);
            await forth.StandardInput.WriteLineAsync("""CR S" SELECT 6 * 7" WEATHER PREPARE DUP STEP DROP 0 OVER COLUMN@ . FINALIZE  ENDLESS FINALIZE  WEATHER CLOSE-DB""".AsMemory(), cancellation);
            await forth.StandardInput.WriteLineAsync("BYE".AsMemory(), cancellation);
            forth.StandardInput.Close();
            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(5), cancellation);

            var printed = await forth.StandardOutput.ReadToEndAsync(cancellation);

            Assert.StartsWith("-28 ", printed);
            Assert.Contains("\n42 ", printed);
            Assert.Empty(await errors);
        }
        finally {
            forth.Kill();
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task OtherTasksRunUntilABlockingFunctionThatASignalStoppedReturns() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));
        var workspace = await Workspace(nameof(OtherTasksRunUntilABlockingFunctionThatASignalStoppedReturns), ("held.fth", $"""
            C-LIBRARY held
            S" ctest" ADD-LIB
            C-FUNCTION STAY announce_sleep_ms int -- void
            BLOCKING
            END-C-LIBRARY
            TASK LATER  LATER CONSTRUCT
            :NONAME ( -- )  300 MS  ." Ran" CR ; LATER START-TASK
            {Waiting}1000 STAY
            .( Never) CR
            """));

        Directory.CreateDirectory(Path.Combine(workspace, "lib", Platform.Rid));
        File.Copy(library, Path.Combine(workspace, "lib", Platform.Rid, Platform.LibraryFile("ctest")));

        Assert.Equal((130, "Napping\nRan\nReleased\n", ""), await Signalled(Start(workspace, Forth, "held.fth"), ["Napping", "INT"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalStopsACFunctionAsItReturns() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));
        var workspace = await Workspace(nameof(ASignalStopsACFunctionAsItReturns), ("held.fth", $"""
            C-LIBRARY held
            S" ctest" ADD-LIB
            C-FUNCTION STAY announce_sleep_ms int -- void
            END-C-LIBRARY
            : STAYING ( -- )  1000 STAY  ." Never" CR ;
            {Waiting}STAYING
            """
        ));

        Directory.CreateDirectory(Path.Combine(workspace, "lib", Platform.Rid));
        File.Copy(library, Path.Combine(workspace, "lib", Platform.Rid, Platform.LibraryFile("ctest")));

        Assert.Equal((130, "Napping\nReleased\n", ""), await Signalled(Start(workspace, Forth, "held.fth"), ["Napping", "INT"], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("")]
    [InlineData("BLOCKING")]
    public async Task ASignalStopsACFunctionAtAStopPointInItsCallback(string blocking) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));
        var workspace = await Workspace($"{nameof(ASignalStopsACFunctionAtAStopPointInItsCallback)}{blocking}", ("steps.fth", $"""
            C-LIBRARY steps
            S" ctest" ADD-LIB
            C-FUNCTION RUN-STEPS run_steps int int func -- int
            {blocking}
            END-C-LIBRARY
            C-CALLBACK PROGRESS -- int
            1 ON-THROW
            VARIABLE CHECKED
            : CHECK-IN ( -- n )  CHECKED @ 0= IF  TRUE CHECKED !  ." Checking" CR  STDOUT FLUSH-FILE THROW  THEN  STOP-POINT 0 ;
            {Waiting}100000 1 ' CHECK-IN PROGRESS RUN-STEPS
            .( Never) CR
            """
        ));

        Directory.CreateDirectory(Path.Combine(workspace, "lib", Platform.Rid));
        File.Copy(library, Path.Combine(workspace, "lib", Platform.Rid, Platform.LibraryFile("ctest")));

        Assert.Equal((130, "Checking\nReleased\n", ""), await Signalled(Start(workspace, Forth, "steps.fth"), ["Checking", "INT"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task ABlockingFunctionIsntCalledAfterASignalLands() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ABlockingFunctionIsntCalledAfterASignalLands), ("sorting.fth", $"""
            C-LIBRARY napping
            C-FUNCTION NAP usleep uint -- int
            BLOCKING
            END-C-LIBRARY
            0 NAP DROP
            2000000 CONSTANT SORTED
            SORTED CELLS ALLOCATE THROW CONSTANT NUMBERS
            : MIX ( -- )  SORTED 0 DO  I 7919 * 1000003 MOD  NUMBERS I CELLS + !  LOOP ;
            DEFER EARLIER?
            : FIRST-EARLIER? ( n1 n2 -- flag )  ['] < IS EARLIER?  ." Sorting" CR  STDOUT FLUSH-FILE THROW  < ;
            ' FIRST-EARLIER? IS EARLIER?
            : SORT-AND-NAP ( -- )  NUMBERS SORTED ['] EARLIER? SORT  60000000 NAP DROP ;
            MIX
            {Waiting}SORT-AND-NAP
            .( Never) CR
            """
        ));

        Assert.Equal((130, "Sorting\nReleased\n", ""), await Signalled(Start(workspace, Forth, "sorting.fth"), ["Sorting", "INT"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASecondSignalDuringCleanupEndsAtOnce() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASecondSignalDuringCleanupEndsAtOnce), ("slow.fth", $"""
            : SLOW ( x -- )  DROP ." Slow release" CR  STDOUT FLUSH-FILE THROW  60000 MS ;
            : QUICK ( x -- )  DROP ." Quick release" CR ;
            0 ' QUICK EXECUTE-LATER DROP
            0 ' SLOW EXECUTE-LATER DROP
            {Waiting}60000 MS
            """
        ));

        Assert.Equal((143, "Released\nSlow release\n", ""), await Signalled(Start(workspace, Forth, "slow.fth"), ["TERM", "Slow release", "TERM"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalThatIsCaughtLeavesTheNextOneToStopInOrder() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalThatIsCaughtLeavesTheNextOneToStopInOrder), ("caught.fth", $"""
            : NAP ( -- )  ." Napping" CR  STDOUT FLUSH-FILE THROW  60000 MS ;
            {Waiting}' NAP CATCH . CR
            60000 MS
            """
        ));

        Assert.Equal((143, "Napping\n-28 \nReleased\n", ""), await Signalled(Start(workspace, Forth, "caught.fth"), ["Napping", "TERM", "-28", "TERM"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task SignalsComeDownTheChannelOfSignals() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(SignalsComeDownTheChannelOfSignals), ("listen.fth", $"""
            : SHUT-DOWN ( signals -- )  ." Listening" CR  STDOUT FLUSH-FILE THROW  RECEIVE DROP  ." Stopping after signal " . CR ;
            {Waiting}' SHUT-DOWN SIGNALS-EXECUTE
            .( Stopped) CR
            """
        ));

        Assert.Equal((0, "Listening\nStopping after signal 15 \nStopped\nReleased\n", ""), await Signalled(Start(workspace, Forth, "listen.fth"), ["Listening", "TERM"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalWhileTheChannelIsFullEndsAtOnce() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalWhileTheChannelIsFullEndsAtOnce), ("full.fth", $"SIGNALS VALUE UNHEARD\n{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((130, "", ""), await Signalled(Start(workspace, Forth, "full.fth"), ["TERM", "INT"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task AnIgnoredSignalStaysIgnored() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(AnIgnoredSignalStaysIgnored), ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((143, "Released\n", ""), await Signalled(Start(workspace, "sh", "-c", $"trap '' HUP; exec '{Forth}' wait.fth"), ["HUP", "TERM"], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("OPEN-GUNZIP", "OPEN-GUNZIP THROW  DRAIN")]
    [InlineData("COPY-FID", "S\" /dev/null\" W/O BIN OPEN-FILE THROW  COPY-FID THROW")]
    public async Task ASignalStopsAWordReadingEndlessInput(string word, string reading) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(
            $"{nameof(ASignalStopsAWordReadingEndlessInput)}-{word}",
            ("members.fth", """
                VARIABLE MEMBERS
                : EMPTY-MEMBERS ( -- )  3000 0 DO  S" 1f8b08000000000000ff03000000000000000000" HEX> MEMBERS $+!  LOOP ;
                : ENDLESS ( fileid -- )  BEGIN  MEMBERS $@ 2 PICK WRITE-FILE THROW  AGAIN ;
                EMPTY-MEMBERS  STDOUT >BYTES ENDLESS
                """
            ),
            ("endless.fth", $"""
                : DRAIN ( fileid -- )  BEGIN  PAD 80 2 PICK READ-FILE THROW  0=  UNTIL  DROP ;
                S" '{Forth}' members.fth" R/O BIN OPEN-PIPE THROW VALUE ENDLESS
                PAD 20 ENDLESS READ-EXACTLY THROW DROP
                {Waiting}ENDLESS {reading}
                .( Never) CR
                """
            )
        );

        Assert.Equal((143, "Released\n", ""), await Signalled(Start(workspace, Forth, "endless.fth"), ["TERM"], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("INT", 130)]
    [InlineData("TERM", 143)]
    public async Task ASignalStopsATaskReadingInputThatIsAlwaysReady(string signal, int code) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace($"{nameof(ASignalStopsATaskReadingInputThatIsAlwaysReady)}-{signal}", ("ready.fth", $"""
            : DRAIN ( fileid -- )  BEGIN  PAD 1 2 PICK READ-FILE THROW  0=  UNTIL  DROP ;
            S" yes" R/O BIN OPEN-PIPE THROW VALUE READY
            PAD 2 READY READ-EXACTLY THROW DROP
            TASK DRAINER  DRAINER CONSTRUCT
            :NONAME ( -- )  READY DRAIN ; DRAINER START-TASK
            {Waiting}DRAINER JOIN
            .( Never) CR
            """
        ));

        Assert.Equal((code, "Released\n", ""), await Signalled(Start(workspace, Forth, "ready.fth"), [signal], cancellation));
    }

    [Theory(Timeout = 30_000)]
    [InlineData(""": Y ( -- )  BEGIN ." y" CR AGAIN ;  Y""")]
    [InlineData(""": Y ( -- )  BEGIN S" y" STDOUT WRITE-LINE THROW AGAIN ;  Y""")]
    [InlineData(""": Y ( -- )  BEGIN ." y" CR  10 MS AGAIN ;  Y""")]
    [InlineData("""TASK PRINTER  PRINTER CONSTRUCT  :NONAME ( -- )  BEGIN ." y" CR AGAIN ; PRINTER START-TASK""")]
    public async Task AClosedOutputEndsQuietly(string code) {
        var cancellation = TestContext.Current.CancellationToken;
        using var forth = Start(AppContext.BaseDirectory, Forth, "-e", code);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        Assert.Equal("y", await forth.StandardOutput.ReadLineAsync(cancellation));

        forth.StandardOutput.Close();

        await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

        Assert.Equal((141, ""), (forth.ExitCode, await errors));
    }

    [Theory(Timeout = 30_000)]
    [InlineData(""": Y ( -- )  BEGIN ." y" CR AGAIN ;  Y""")]
    [InlineData("""TASK PRINTER  PRINTER CONSTRUCT  :NONAME ( -- )  BEGIN ." y" CR AGAIN ; PRINTER START-TASK""")]
    public async Task AClosedOutputEndsAsKilledBySigpipe(string code) {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Reads the wait status with Linux's pipe2.");

        var cancellation = TestContext.Current.CancellationToken;

        Assert.Equal(("y", 13), await ClosedPipe.Run(Forth, ["-e", code], TimeSpan.FromSeconds(10), cancellation) is var (line, signal, _) ? (line, signal) : default);
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalStopsAServerAndTheRequestsItIsAnswering() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalStopsAServerAndTheRequestsItIsAnswering), ("serve.fth", $"""
            : LET-GO ( x -- )  DROP ." Request released" CR ;
            : KEEP-WAITING ( -- )  0 ['] LET-GO EXECUTE-LATER DROP  ." Holding" CR  STDOUT FLUSH-FILE THROW  60000 MS ;
            {Waiting}ALSO NET  0 CREATE-SERVER VALUE LISTENER
            LISTENER SERVER-PORT . CR  STDOUT FLUSH-FILE THROW
            LISTENER ' KEEP-WAITING HTTP-SERVE-ON
            .( Never) CR
            """
        ));
        using var forth = Start(workspace, Forth, "serve.fth");

        try {
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            Assert.Equal("Waiting", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            var port = int.Parse((await forth.StandardOutput.ReadLineAsync(cancellation))!.Trim());

            using var client = new TcpClient();

            await client.ConnectAsync("localhost", port, cancellation);

            var stream = client.GetStream();

            await stream.WriteAsync("GET /hold HTTP/1.1\r\nHost: localhost\r\n\r\n"u8.ToArray(), cancellation);

            Assert.Equal("Holding", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            await Send(forth, "TERM", cancellation);
            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            Assert.Equal((143, "Request released\nReleased\n", ""), (forth.ExitCode, await forth.StandardOutput.ReadToEndAsync(cancellation), await errors));
            Assert.Equal(0, await stream.ReadAsync(new byte[256], cancellation));
        }
        finally {
            forth.Kill();
        }
    }

    private static async Task<string> Workspace(string name, params (string Path, string Text)[] files) {
        var workspace = Suite.CreateWorkspace($"{nameof(SignalTests)}-{name}");

        foreach (var (path, text) in files) {
            var file = Path.Combine(workspace, path);

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, text, TestContext.Current.CancellationToken);
        }

        return workspace;
    }

    private static Process Start(string workspace, string program, params string[] arguments) =>
        Process.Start(new ProcessStartInfo(program, arguments) {
            WorkingDirectory = workspace,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

    private static async Task<(int Code, string Output, string Errors)> Signalled(Process forth, string[] steps, CancellationToken cancellation) {
        var heard = new StringBuilder();

        async Task Hear(string expected) {
            string? line;

            do {
                line = await forth.StandardOutput.ReadLineAsync(cancellation);

                Assert.NotNull(line);
                heard.Append(line).Append('\n');
            }
            while (line.Trim() != expected);
        }

        try {
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            Assert.Equal("Waiting", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            for (var i = 0; i < steps.Length - 1; i++) {
                if (steps[i] is not ("HUP" or "INT" or "TERM")) {
                    await Hear(steps[i]);
                    continue;
                }

                await Send(forth, steps[i], cancellation);

                if (steps[i + 1] is "HUP" or "INT" or "TERM") {
                    await Task.Delay(300, cancellation);
                }

                Assert.False(forth.HasExited, $"The program ended after SIG{steps[i]}.");
            }

            await Send(forth, steps[^1], cancellation);
            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            return (forth.ExitCode, heard + await forth.StandardOutput.ReadToEndAsync(cancellation), await errors);
        }
        finally {
            forth.Kill();
            forth.Dispose();
        }
    }

    private static async Task Send(Process process, string signal, CancellationToken cancellation) {
        using var kill = Process.Start("kill", [$"-{signal}", process.Id.ToString()])!;

        await kill.WaitForExitAsync(cancellation);
    }
}
