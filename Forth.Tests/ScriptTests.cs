using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class ScriptTests {
    [GeneratedRegex(@"^\\ Command line: ians-forth (?<arguments>.*)$", RegexOptions.Multiline)]
    private static partial Regex CommandLine();

    [GeneratedRegex("""'(?<argument>[^']*)'|"(?<argument>[^"]*)"|(?<argument>\S+)""")]
    private static partial Regex Argument();

    [GeneratedRegex(@"^\\ Input:(?: (?<text>.*?))?\r?$", RegexOptions.Multiline)]
    private static partial Regex Input();

    [GeneratedRegex(@"^\\ Output:(?: (?<text>.*?))?\r?$", RegexOptions.Multiline)]
    private static partial Regex Output();

    [GeneratedRegex(@"^\\ Error: (?<text>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Error();

    [GeneratedRegex(@"^\\ Exit code: (?<code>-?\d+)\r?$", RegexOptions.Multiline)]
    private static partial Regex ExitCode();
    
    private static readonly string Folder = Path.Combine(Suite.Root, "Forth.Tests/Programs/scripts");

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task Script(string file) {
        WebServer.Start();

        var cancellation = TestContext.Current.CancellationToken;
        var path = Path.Combine(Folder, file);
        var text = await File.ReadAllTextAsync(path, cancellation);
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };

        foreach (var argument in CommandLine().Match(text) is { Success: true } line ? Argument().Matches(line.Groups["arguments"].Value).Select(match => match.Groups["argument"].Value) : [file]) {
            start.ArgumentList.Add(argument);
        }

        using var forth = Process.Start(start)!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            foreach (Match line in Input().Matches(text)) {
                await forth.StandardInput.WriteLineAsync(line.Groups["text"].Value.AsMemory(), cancellation);
            }

            forth.StandardInput.Close();

            await forth.WaitForExitAsync(cancellation);

            var printed = await output;

            Assert.Empty(Suite.FindFailures(path, Result.Ok, printed));

            if (Output().Matches(text) is { Count: > 0 } expected) {
                Assert.Equal(
                    expected.Select(line => line.Groups["text"].Value.TrimEnd()),
                    printed.TrimEnd('\n').Split('\n').Select(line => line.TrimEnd())
                );
            }

            Assert.Equal(
                Error().Matches(text).Select(line => line.Groups["text"].Value),
                (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r'))
            );
            Assert.Equal(ExitCode().Match(text) is { Success: true } code ? int.Parse(code.Groups["code"].Value) : 0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task OpenFilesAreSaved() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(OpenFilesAreSaved));

        await File.WriteAllTextAsync(
            Path.Combine(workspace, "unclosed.fth"),
            """
            S" unclosed.txt" W/O CREATE-FILE THROW VALUE UNCLOSED
            S" Saved without CLOSE-FILE" UNCLOSED WRITE-LINE THROW
            """,
            cancellation
        );

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["unclosed.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
        })!;

        await forth.WaitForExitAsync(cancellation);

        Assert.Equal(0, forth.ExitCode);
        Assert.Equal("Saved without CLOSE-FILE\n", await File.ReadAllTextAsync(Path.Combine(workspace, "unclosed.txt"), cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task EditOpensTheEditor() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses a shell script as the editor.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(EditOpensTheEditor));
        var program = Path.Combine(workspace, "game.fth");
        var code = Path.Combine(workspace, "code");

        await File.WriteAllTextAsync(program, ": SQUARE ( n -- n*n )\n    DUP * ;\nVARIABLE SCORE\n", cancellation);
        await File.WriteAllTextAsync(code, "#!/bin/sh\necho \"code $*\"\n", cancellation);
        File.SetUnixFileMode(code, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        Assert.Equal($"+1 {program}\n+3 {program}\n", await Edit(("EDITOR", "echo")));
        Assert.Equal($"+1 {program}\n+3 {program}\n", await Edit(("VISUAL", "echo"), ("EDITOR", "./code")));
        Assert.Equal($"code -g {program}:1\ncode -g {program}:3\n", await Edit(("EDITOR", "./code")));
        Assert.Equal($"code --wait -g {program}:1\ncode --wait -g {program}:3\n", await Edit(("VISUAL", "./code --wait")));

        async Task<string> Edit(params (string Name, string Value)[] variables) {
            var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["-e", "INCLUDE game.fth EDIT SQUARE EDIT SCORE BYE"]) {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
            };

            start.Environment.Remove("VISUAL");
            start.Environment.Remove("EDITOR");

            foreach (var (name, value) in variables) {
                start.Environment[name] = value;
            }

            using var forth = Process.Start(start)!;
            var output = await forth.StandardOutput.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            return output;
        }
    }

    [Theory(Timeout = 30_000)]
    [InlineData("RUN", """S" sh" S" -c" S" echo $$ > sleeper.pid; exec sleep 30" 3 RUN""")]
    [InlineData("SYSTEM", """S" echo $$ > sleeper.pid; exec sleep 30" SYSTEM""")]
    [InlineData("READ-LINE", """S" sh" S" -c" S" echo $$ > sleeper.pid; exec sleep 30" 3 R/W OPEN-PROGRAM THROW PAD 80 ROT READ-LINE""")]
    public async Task CtrlCStopsTheProgram(string word, string line) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends Ctrl+C with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace($"{nameof(CtrlCStopsTheProgram)}-{word}");
        var recorded = Path.Combine(workspace, "sleeper.pid");

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = workspace,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.StandardInput.WriteLineAsync(line.AsMemory(), cancellation);
            await forth.StandardInput.FlushAsync(cancellation);

            while (!File.Exists(recorded) || (await File.ReadAllTextAsync(recorded, cancellation)).Trim().Length == 0) {
                await Task.Delay(20, cancellation);
            }

            using var sleeper = Process.GetProcessById(int.Parse(await File.ReadAllTextAsync(recorded, cancellation)));
            using var press = Process.Start("kill", ["-INT", forth.Id.ToString()]);

            await press.WaitForExitAsync(cancellation);
            await sleeper.WaitForExitAsync(cancellation);
            await forth.StandardInput.WriteLineAsync("BYE".AsMemory(), cancellation);
            forth.StandardInput.Close();
            await forth.WaitForExitAsync(cancellation);

            Assert.Contains($"{word}: User interrupt.", await output + await errors);
        }
        finally {
            forth.Kill();
        }
    }

    [Theory(Timeout = 30_000)]
    [InlineData(": SPIN ( -- )  BEGIN AGAIN ;", "20000 ' SPIN ' TIMEOUT-EXECUTE")]
    [InlineData("TASK SLEEPER  SLEEPER CONSTRUCT  :NONAME ( -- )  20000 MS ; SLEEPER START-TASK  0 CHANNEL VALUE EMPTY", "EMPTY ' RECEIVE")]
    [InlineData("TASK SLEEPER  SLEEPER CONSTRUCT  :NONAME ( -- )  20000 MS ; SLEEPER START-TASK  0 CHANNEL VALUE EMPTY", "5 EMPTY ' SEND")]
    [InlineData("TASK SLEEPER  SLEEPER CONSTRUCT  :NONAME ( -- )  20000 MS ; SLEEPER START-TASK  0 CHANNEL VALUE EMPTY", "EMPTY 1 -1 ' WAIT-CHANNELS")]
    public async Task CtrlCThrowsUserInterrupt(string setup, string waiting) {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends Ctrl+C with kill.");

        var cancellation = TestContext.Current.CancellationToken;

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.StandardInput.WriteLineAsync($"{setup}  .( Waiting) CR  STDOUT FLUSH-FILE THROW  {waiting} CATCH .".AsMemory(), cancellation);
            await forth.StandardInput.FlushAsync(cancellation);

            Assert.Equal("Waiting", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            using var press = Process.Start("kill", ["-INT", forth.Id.ToString()]);

            await press.WaitForExitAsync(cancellation);
            await forth.StandardInput.WriteLineAsync("BYE".AsMemory(), cancellation);
            forth.StandardInput.Close();

            Assert.StartsWith("-28 ", await forth.StandardOutput.ReadToEndAsync(cancellation));
            Assert.Empty(await errors);
        }
        finally {
            forth.Kill();
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task LocalTimeComesFromTZ() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows doesn't read TZ.");

        var cancellation = TestContext.Current.CancellationToken;

        Assert.Equal("3600 7200 2026-12-14 10:30 -1 \n", await Run("Europe/Paris"));
        Assert.Equal("-18000 -14400 2026-12-14 04:30 -1 \n", await Run("America/New_York"));
        Assert.Equal("19800 19800 2026-12-14 15:00 -1 \n", await Run("Asia/Kolkata"));
        Assert.Equal("0 0 2026-12-14 09:30 -1 \n", await Run("UTC"));

        async Task<string> Run(string zone) {
            var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), [
                "-e",
                """
                1797240600 UTC-OFFSET . 1782907200 UTC-OFFSET .
                1797240600 DUP UTC-OFFSET + S" %F %R" TIME>S TYPE SPACE
                TIME&DATE DATE>TIME NOW DUP UTC-OFFSET + - ABS 2 < . CR BYE
                """,
            ]) {
                RedirectStandardOutput = true,
            };

            start.Environment["TZ"] = zone;

            using var forth = Process.Start(start)!;
            var output = await forth.StandardOutput.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            return output;
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task TestOptionCountsTests() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(TestOptionCountsTests));

        foreach (var (name, text) in ((string, string)[])[
            (
                "calc.fth",
                """
                : SQUARE ( n -- n*n )  DUP * ;
                : CUBE ( n -- n*n*n )  DUP SQUARE * ;
                : HALF ( n -- n/2 )
                    ASSERT( DUP 2 MOD 0= )  2/ ;
                : AVERAGE ( n1 n2 -- n3 )  + 2/ ;
                """
            ),
            (
                "pass-test.fth",
                """
                REQUIRE calc.fth
                T{ 3 SQUARE -> 9 }T
                T{ 10 HALF -> 5 }T
                """
            ),
            (
                "fail-test.fth",
                """
                REQUIRE calc.fth
                : NEVER-RUN ( -- ) ;
                T{ 2 4 AVERAGE -> 4 }T
                T{ 2 CUBE -> 8 }T
                """
            ),
            (
                "stop-test.fth",
                """
                REQUIRE calc.fth
                T{ 1 -> 1 }T
                7 HALF
                T{ 2 -> 2 }T
                """
            ),
            (
                "bye-test.fth",
                """
                T{ 1 -> 1 }T
                3 (BYE)
                """
            ),
        ]) {
            await File.WriteAllTextAsync(Path.Combine(workspace, name), text, cancellation);
        }

        var failure = "fail-test.fth:3: INCORRECT RESULT: T{ 2 4 AVERAGE -> 4 }T\n  Actual: 3\n";

        Assert.Equal(("2 tests passed.\n", "", 0), await Test("--test", "pass-test.fth"));
        Assert.Equal(
            ($"{failure}4 tests passed, 3 failed.\n", $"stop-test.fth:3: HALF: Assertion failed at {Path.Combine(workspace, "calc.fth")}:4.\nFile not found: missing.fth\n", 1),
            await Test("--test", "pass-test.fth", "fail-test.fth", "stop-test.fth", "missing.fth")
        );
        Assert.Equal(("1 test passed, 1 failed.\n", "bye-test.fth: Exit status 3.\n", 1), await Test("--test", "bye-test.fth"));
        Assert.Equal(("2 tests passed.\n2 of 4 definitions ran. These didn't:\ncalc.fth:2: CUBE\ncalc.fth:5: AVERAGE\n", "", 0), await Test("--test", "--cover", "pass-test.fth"));
        Assert.Equal(($"{failure}3 tests passed, 1 failed.\nAll 4 definitions ran.\n", "", 1), await Test("--test", "--cover", "pass-test.fth", "fail-test.fth"));
        Assert.Equal(("", "Usage: ians-forth --test FILE..., or ians-forth --test --cover FILE...\n", 1), await Test("--test", "--cover"));

        async Task<(string Output, string Errors, int Status)> Test(params string[] arguments) {
            using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), arguments) {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;

            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            return (await output, await errors, forth.ExitCode);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task BuiltProgramRuns() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(BuiltProgramRuns));
        var source = Path.Combine(workspace, "source");

        foreach (var (name, text) in ((string, string)[])[
            (
                "source/main.fth",
                """
                    INCLUDE lib/greet.fth
                    REQUIRE ./lib/../lib/greet.fth
                    0 ARG TYPE CR
                    NEXT-ARG GREET
                    NEXT-ARG TYPE CR
                    INCLUDE disk.fth
                    S" .hidden/secret.fth" ' INCLUDED CATCH . 2DROP CR
                    1 0 /
                    """
            ),
            (
                "source/lib/greet.fth",
                """
                    REQUIRE ../shared.fth
                    : GREET ( addr u -- )  ." Hello, " TYPE ." !" CR ;
                    """
            ),
            ("source/shared.fth", ".( Shared) CR"),
            ("source/notes.txt", "Not a program"),
            ("source/.hidden/secret.fth", ".( INCORRECT RESULT: bundled a hidden folder) CR"),
            ("lib/greet.fth", ".( INCORRECT RESULT: read the disk before the bundle) CR"),
            ("disk.fth", ".( From the disk) CR"),
        ]) {
            var path = Path.Combine(workspace, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellation);
        }

        var (built, _, buildErrors) = await Run(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--build", "source/main.fth", "-o", "greet"]);
        
        Assert.Equal((0, ""), (built, buildErrors));

        Directory.Delete(source, recursive: true);

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(workspace, name));
        }

        var (status, output, errors) = await Run(Path.Combine(workspace, "greet"), ["Ada", "--help"]);

        Assert.Equal(["Shared", "greet", "Hello, Ada!", "--help", "From the disk", "-38"], output.TrimEnd().Split('\n').Select(line => line.TrimEnd()));
        Assert.Equal("main.fth:8: /: Division by zero.\n", errors);
        Assert.Equal(1, status);

        async Task<(int Status, string Output, string Errors)> Run(string program, string[] arguments) {
            using var forth = Process.Start(new ProcessStartInfo(program, arguments) {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;

            var printed = forth.StandardOutput.ReadToEndAsync(cancellation);
            var reported = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);
            return (forth.ExitCode, await printed, await reported);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task WatchRunsAgain() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(WatchRunsAgain));
        var part = Path.Combine(workspace, "part.fth");

        await File.WriteAllTextAsync(Path.Combine(workspace, "main.fth"), "INCLUDE part.fth\n.( Main) CR\n", cancellation);
        await File.WriteAllTextAsync(part, ".( First) CR\n", cancellation);

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--watch", "main.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            Assert.Equal(["First", "Main"], [await Line(forth.StandardOutput), await Line(forth.StandardOutput)]);

            await File.WriteAllTextAsync(part, "1 0 /\n", cancellation);
            
            Assert.Equal($"{part}:1: /: Division by zero.", await Line(forth.StandardError));

            await File.WriteAllTextAsync(part, ".( Second) CR\n", cancellation);
            
            Assert.Equal(["Second", "Main"], [await Line(forth.StandardOutput), await Line(forth.StandardOutput)]);
        }
        finally {
            forth.Kill();
        }

        async Task<string?> Line(StreamReader reader) =>
            (await reader.ReadLineAsync(cancellation))?.TrimEnd();
    }
}
