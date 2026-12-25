using System.Diagnostics;

namespace Forth.Tests;

public class SignalTests {
    private const string Waiting = """
        : GOODBYE ( x -- )  DROP ." Released" CR ;
        0 ' GOODBYE EXECUTE-LATER DROP
        ." Waiting" CR  STDOUT FLUSH-FILE THROW

        """;

    private static string Forth =>
        Path.Combine(AppContext.BaseDirectory, "ians-forth");

    [Theory(Timeout = 30_000)]
    [InlineData("INT", 130)]
    [InlineData("TERM", 143)]
    [InlineData("HUP", 129)]
    public async Task ASignalEndsAScriptInOrder(string signal, int code) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace($"{nameof(ASignalEndsAScriptInOrder)}-{signal}", ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((code, "Released\n", ""), await Signalled(Start(workspace, Forth, "wait.fth"), signal));
    }

    [Theory(Timeout = 30_000)]
    [InlineData("-e", "INCLUDE wait.fth")]
    [InlineData("--test", "wait.fth")]
    [InlineData("--debug", "wait.fth")]
    [InlineData("--watch", "wait.fth")]
    public async Task ASignalEndsEachWayOfRunningInOrder(string option, string argument) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace($"{nameof(ASignalEndsEachWayOfRunningInOrder)}{option}", ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((143, "Released\n", ""), await Signalled(Start(workspace, Forth, option, argument), "TERM"));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalEndsAProfiledProgramAndShowsTheProfile() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace(nameof(ASignalEndsAProfiledProgramAndShowsTheProfile), ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));
        var (code, output, errors) = await Signalled(Start(workspace, Forth, "--profile", "wait.fth"), "TERM");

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

        Assert.Equal((143, "Released\n", ""), await Signalled(forth, "TERM"));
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

        Assert.Equal((143, "Released\n", ""), await Signalled(Start(workspace, Path.Combine(workspace, "wait")), "TERM"));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalAtThePromptEndsTheSessionInOrder() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = await Workspace(nameof(ASignalAtThePromptEndsTheSessionInOrder));
        using var forth = Start(workspace, Forth);

        await forth.StandardInput.WriteLineAsync(Waiting.ReplaceLineEndings(" ").AsMemory(), cancellation);
        await forth.StandardInput.FlushAsync(cancellation);

        var (code, output, errors) = await Signalled(forth, "TERM");

        Assert.Equal((143, ""), (code, errors));
        Assert.Contains("Released", output);
    }

    [Fact(Timeout = 30_000)]
    public async Task ASecondSignalBeforeTheFirstLandsEndsAtOnce() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/lib", Platform.Rid, Platform.LibraryFile("ctest"));
        var workspace = await Workspace(nameof(ASecondSignalBeforeTheFirstLandsEndsAtOnce), ("stuck.fth", $"""
            C-LIBRARY stuck
            S" ctest" ADD-LIB
            C-FUNCTION STUCK sleep_ms int -- void
            END-C-LIBRARY
            {Waiting}20000 STUCK
            .( Never) CR
            """));

        Directory.CreateDirectory(Path.Combine(workspace, "lib", Platform.Rid));
        File.Copy(library, Path.Combine(workspace, "lib", Platform.Rid, Platform.LibraryFile("ctest")));

        Assert.Equal((143, "", ""), await Signalled(Start(workspace, Forth, "stuck.fth"), "TERM", "TERM"));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASecondSignalDuringCleanupEndsAtOnce() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace(nameof(ASecondSignalDuringCleanupEndsAtOnce), ("slow.fth", $"""
            : SLOW ( x -- )  DROP ." Slow release" CR  STDOUT FLUSH-FILE THROW  60000 MS ;
            : QUICK ( x -- )  DROP ." Quick release" CR ;
            0 ' QUICK EXECUTE-LATER DROP
            0 ' SLOW EXECUTE-LATER DROP
            {Waiting}60000 MS
            """));

        Assert.Equal((143, "Released\nSlow release\n", ""), await Signalled(Start(workspace, Forth, "slow.fth"), "TERM", "TERM"));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalThatIsCaughtLeavesTheNextOneToStopInOrder() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace(nameof(ASignalThatIsCaughtLeavesTheNextOneToStopInOrder), ("caught.fth", $"""
            : NAP ( -- )  60000 MS ;
            {Waiting}' NAP CATCH . CR
            60000 MS
            """));

        Assert.Equal((143, "-28 \nReleased\n", ""), await Signalled(Start(workspace, Forth, "caught.fth"), "TERM", "TERM"));
    }

    [Fact(Timeout = 30_000)]
    public async Task SignalsComeDownTheChannelOfSignals() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace(nameof(SignalsComeDownTheChannelOfSignals), ("listen.fth", $"""
            : SHUT-DOWN ( signals -- )  RECEIVE DROP  ." Stopping after signal " . CR ;
            {Waiting}' SHUT-DOWN SIGNALS-EXECUTE
            .( Stopped) CR
            """));

        Assert.Equal((0, "Stopping after signal 15 \nStopped\nReleased\n", ""), await Signalled(Start(workspace, Forth, "listen.fth"), "TERM"));
    }

    [Fact(Timeout = 30_000)]
    public async Task ASignalWhileTheChannelIsFullEndsAtOnce() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace(nameof(ASignalWhileTheChannelIsFullEndsAtOnce), ("full.fth", $"SIGNALS VALUE UNHEARD\n{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((130, "", ""), await Signalled(Start(workspace, Forth, "full.fth"), "TERM", "INT"));
    }

    [Fact(Timeout = 30_000)]
    public async Task AnIgnoredSignalStaysIgnored() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends signals with kill.");

        var workspace = await Workspace(nameof(AnIgnoredSignalStaysIgnored), ("wait.fth", $"{Waiting}60000 MS\n.( Never) CR\n"));

        Assert.Equal((143, "Released\n", ""), await Signalled(Start(workspace, "sh", "-c", $"trap '' HUP; exec '{Forth}' wait.fth"), "HUP", "TERM"));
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

        Assert.Equal(("y", 13), await ClosedPipe.Run(Forth, ["-e", code], TimeSpan.FromSeconds(10)) is var (line, signal, _) ? (line, signal) : default);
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

    private static async Task<(int Code, string Output, string Errors)> Signalled(Process forth, params string[] signals) {
        var cancellation = TestContext.Current.CancellationToken;

        try {
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            Assert.Equal("Waiting", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            foreach (var signal in signals[..^1]) {
                await Send(forth, signal);
                await Task.Delay(300, cancellation);

                Assert.False(forth.HasExited, $"The program ended after SIG{signal}.");
            }

            await Send(forth, signals[^1]);
            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            return (forth.ExitCode, await forth.StandardOutput.ReadToEndAsync(cancellation), await errors);
        }
        finally {
            forth.Kill();
            forth.Dispose();
        }
    }

    private static async Task Send(Process process, string signal) {
        using var kill = Process.Start("kill", [$"-{signal}", process.Id.ToString()])!;

        await kill.WaitForExitAsync(TestContext.Current.CancellationToken);
    }
}
