using System.Diagnostics;
using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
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

    [GeneratedRegex(@"^\\ Environment: (?<name>\w+)=(?<value>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Variable();

    [GeneratedRegex(@"^ *(?<calls>\d+)  +(?<working>[0-9.]+ [nµm]?s)  +(?:(?<waiting>[0-9.]+ [nµm]?s)  )?(?<word>\S+)$")]
    private static partial Regex ProfileRow();
    
    private static readonly string Folder = Path.Combine(Suite.Root, "Forth.Tests/Programs/scripts");

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public Task Script(string file) =>
        Run(Folder, file, text => text, TestContext.Current.CancellationToken);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public Task FormattedScript(string file) =>
        Run(Formatted.Copy(Folder), file, text => Formatted.Relocate(Folder, text), TestContext.Current.CancellationToken);

    private static async Task Run(string folder, string file, Func<string, string> relocate, CancellationToken cancellation) {
        WebServer.Start();

        var path = Path.Combine(folder, file);
        var text = relocate(await File.ReadAllTextAsync(Path.Combine(Folder, file), cancellation));
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };

        foreach (var argument in CommandLine().Match(text) is { Success: true } line ? Argument().Matches(line.Groups["arguments"].Value).Select(match => match.Groups["argument"].Value) : [file]) {
            start.ArgumentList.Add(argument);
        }

        foreach (Match variable in Variable().Matches(text)) {
            start.Environment[variable.Groups["name"].Value] = variable.Groups["value"].Value;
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
                    Suite.ExampleTime(printed).TrimEnd('\n').Split('\n').Select(line => line.TrimEnd())
                );
            }

            Assert.Equal(
                Error().Matches(text).Select(line => line.Groups["text"].Value),
                Suite.ExampleTime(await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r'))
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

    [Fact(Timeout = 60_000)]
    public async Task EndedTasksGiveBackTheirStrings() {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Reads the memory in use from Linux's /proc.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(EndedTasksGiveBackTheirStrings));

        await File.WriteAllTextAsync(
            Path.Combine(workspace, "kept.fth"),
            """
            : RESIDENT ( -- u )  S" /proc/self/status" SLURP-FILE  OVER >R  S" VmRSS:" SEARCH 0= THROW  6 /STRING TRIM  0. 2SWAP >NUMBER 2DROP D>S  R> FREE THROW ;
            $USER KEPT
            300000 CHARS ALLOCATE THROW CONSTANT READINGS
            READINGS 300000 CHARS ERASE
            : KEEP ( -- )  READINGS 300000 KEPT $! ;
            : KEEP-EACH ( n -- )  0 ?DO  ['] KEEP EXECUTE-TASK  DUP JOIN  FREE THROW  LOOP ;
            20 KEEP-EACH  RESIDENT  200 KEEP-EACH  RESIDENT  SWAP - .
            """,
            cancellation
        );

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["kept.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
        })!;

        var printed = await forth.StandardOutput.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        Assert.Equal(0, forth.ExitCode);
        Assert.InRange(long.Parse(printed.Trim(), CultureInfo.InvariantCulture), long.MinValue, 100_000);
    }

    [Theory(Timeout = 30_000)]
    [InlineData("", "BYE")]
    [InlineData("", "")]
    [InlineData("--test", "")]
    public async Task OpenLayersAreFinished(string option, string ending) {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace($"{nameof(OpenLayersAreFinished)}{option}{ending}");
        var forth = Path.Combine(AppContext.BaseDirectory, "ians-forth");

        await File.WriteAllTextAsync(
            Path.Combine(workspace, "unfinished.fth"),
            $"""
            S" readings.txt.gz" W/O BIN CREATE-FILE THROW VALUE PACKED
            PACKED OPEN-GZIP THROW VALUE READINGS
            S" 2026-12-25 ws-07 19.5" READINGS WRITE-LINE THROW
            S" readings.b64" W/O BIN CREATE-FILE THROW OPEN-BASE64 THROW OPEN-GZIP THROW UTF8 OPEN-TEXT THROW VALUE ENCODED
            S" 2026-12-25 ws-08 −3.5" ENCODED WRITE-LINE THROW
            : STATION ( addr1 u1 addr2 u2 -- )  W/O CREATE-FILE THROW WRITE-LINE THROW ;
            S" stations.zip" W/O BIN CREATE-FILE THROW CREATE-ZIP-SYSTEM VALUE STATIONS
            S" 2026-12-25 ws-12 4.0" S" ws-12.txt" STATIONS ' STATION FILE-SYSTEM-EXECUTE
            S" stations.tar.gz" W/O BIN CREATE-FILE THROW OPEN-GZIP THROW CREATE-TAR-SYSTEM VALUE ARCHIVED
            S" 2026-12-25 ws-15 −1.0" S" ws-15.txt" ARCHIVED ' STATION FILE-SYSTEM-EXECUTE
            {ending}
            """,
            cancellation
        );

        using (var writer = Process.Start(new ProcessStartInfo(forth, option.Length > 0 ? [option, "unfinished.fth"] : ["unfinished.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
        })!) {
            await writer.WaitForExitAsync(cancellation);

            Assert.Equal(0, writer.ExitCode);
        }

        using var reader = Process.Start(new ProcessStartInfo(forth, ["-e", """S" readings.txt.gz" R/O BIN OPEN-FILE THROW OPEN-GUNZIP THROW STDOUT COPY-FID THROW  S" readings.b64" SLURP-FILE BASE64> GUNZIP UTF8> TYPE  S" ws-12.txt" S" stations.zip" UNZIP-FILE UTF8> TYPE  S" ws-15.txt" S" stations.tar.gz" UNTAR-FILE UTF8> TYPE BYE"""]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var printed = reader.StandardOutput.ReadToEndAsync(cancellation);
        var errors = reader.StandardError.ReadToEndAsync(cancellation);

        await reader.WaitForExitAsync(cancellation);

        Assert.Equal(("2026-12-25 ws-07 19.5\n2026-12-25 ws-08 −3.5\n2026-12-25 ws-12 4.0\n2026-12-25 ws-15 −1.0\n", "", 0), (await printed, await errors, reader.ExitCode));
    }

    [Fact(Timeout = 30_000)]
    public async Task RunningOutOfMemoryThrows() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(RunningOutOfMemoryThrows));

        await File.WriteAllTextAsync(Path.Combine(workspace, "survey.txt"), new string('a', 12_000_000), cancellation);
        await File.WriteAllTextAsync(
            Path.Combine(workspace, "survey.fth"),
            """
            : READ-SURVEY ( -- )  S" survey.txt" SLURP-FILE DROP FREE THROW ;
            ' READ-SURVEY CATCH . -59 ERROR$ TYPE CR
            TASK SURVEYOR  SURVEYOR CONSTRUCT
            ' READ-SURVEY SURVEYOR START-TASK  SURVEYOR ' JOIN CATCH NIP . -59 ERROR-LOCATION TYPE CR
            READ-SURVEY
            """,
            cancellation
        );

        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["survey.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.Environment["DOTNET_GCHeapHardLimit"] = "0x6000000";

        using var forth = Process.Start(start)!;
        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        Assert.Equal(
            ("-59 Out of memory.\n-59 READ-SURVEY in task SURVEYOR\n", "survey.fth:5:1: error: Out of memory. [-59]\n", 1),
            (await output, await errors, forth.ExitCode)
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task TlsFailuresNameTheWordAndThePackage() {
        static async Task<(string Output, string Errors)> Printed(string workspace, CancellationToken cancellation, params string[] arguments) {
            using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), arguments) {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            return (await output, await errors);
        }

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(TlsFailuresNameTheWordAndThePackage));
        var connect = """
            REQUIRE net
            ALSO NET
            : CONNECT ( -- )  S" 127.0.0.1" 8766 OPEN-TLS-SOCKET CLOSE-FILE THROW ;
            """;

        WebServer.Start();

        await File.WriteAllTextAsync(Path.Combine(workspace, "connect.fth"), $"{connect}\n' CONNECT CATCH . -274 ERROR$ TYPE CR\nCONNECT\n", cancellation);

        var (output, errors) = await Printed(workspace, cancellation, "connect.fth");

        Assert.StartsWith("-274 net: Unable to connect to 127.0.0.1 on port 8766: ", output);
        Assert.StartsWith("connect.fth:5:1: error: OPEN-TLS-SOCKET: net: Unable to connect to 127.0.0.1 on port 8766: ", errors);
        Assert.StartsWith("CONNECT: OPEN-TLS-SOCKET: net: Unable to connect to 127.0.0.1 on port 8766: ", (await Printed(workspace, cancellation, "-e", $"{connect} CONNECT")).Errors);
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

    [Fact(Timeout = 30_000)]
    public async Task ProgramsPrintStraightToStandardOutput() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses printf to print bytes that aren't UTF-8.");

        var cancellation = TestContext.Current.CancellationToken;

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["-e", """S" printf '\377'" SYSTEM  S" printf" S" \376" 2 W/O OPEN-PROGRAM THROW CLOSE-PIPE THROW BYE"""]) {
            RedirectStandardOutput = true,
        })!;
        using var printed = new MemoryStream();

        await forth.StandardOutput.BaseStream.CopyToAsync(printed, cancellation);
        await forth.WaitForExitAsync(cancellation);

        Assert.Equal([0xFF, 0xFE], printed.ToArray());
        Assert.Equal(0, forth.ExitCode);
    }

    [Fact(Timeout = 30_000)]
    public async Task PipesAndFilesGetExactlyWhatTheProgramWrote() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses sh and gzip.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(PipesAndFilesGetExactlyWhatTheProgramWrote));
        var forth = Path.Combine(AppContext.BaseDirectory, "ians-forth");

        await File.WriteAllTextAsync(Path.Combine(workspace, "backup.fth"), """S" 2026-12-25 ws-07 19.5" GZIP STDOUT >BYTES WRITE-FILE THROW""", cancellation);
        await File.WriteAllTextAsync(
            Path.Combine(workspace, "warned.fth"),
            """
            STDOUT >BYTES OPEN-GZIP THROW VALUE PACKED
            S" 2026-12-25 ws-07 19.5" PACKED WRITE-LINE THROW  PACKED FLUSH-FILE THROW
            : TWICE ( n -- n )  DUP ;
            S" 2026-12-25 ws-08 -3.5" PACKED WRITE-LINE THROW  PACKED CLOSE-FILE THROW
            """,
            cancellation
        );

        Assert.Equal(("2026-12-25 ws-07 19.5", "", 0), await Run("sh", "-c", $"'{forth}' backup.fth | gzip -dc"));
        Assert.Equal(
            ("2026-12-25 ws-07 19.5\n2026-12-25 ws-08 -3.5\n", "warned.fth:3:1: warning: TWICE says ( n -- n ) but leaves 2 items. [stack-comment]\n", 0),
            await Run("sh", "-c", $"'{forth}' warned.fth | gzip -dc")
        );
        Assert.Equal(("42", "", 0), await Run(forth, "-e", """." 42" """));
        Assert.Equal(("42", "", 0), await Run(forth, "-e", """." 42" BYE"""));
        Assert.Equal(("42", "/: Division by zero.\n", 1), await Run(forth, "-e", """." 42" 1 0 /"""));
        Assert.Equal(("", "", 0), await Run("sh", "-c", $"""'{forth}' -e '." 42"' > printed.txt"""));
        Assert.Equal("42", await File.ReadAllTextAsync(Path.Combine(workspace, "printed.txt"), cancellation));

        async Task<(string, string, int)> Run(string command, params string[] arguments) {
            using var process = Process.Start(new ProcessStartInfo(command, arguments) {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            var printed = process.StandardOutput.ReadToEndAsync(cancellation);
            var errors = process.StandardError.ReadToEndAsync(cancellation);

            await process.WaitForExitAsync(cancellation);

            return (await printed, await errors, process.ExitCode);
        }
    }

    [Fact(Timeout = 30_000)]
    public async Task GunzipsWhatsPipedIn() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses sh and gzip.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(GunzipsWhatsPipedIn));
        var forth = Path.Combine(AppContext.BaseDirectory, "ians-forth");

        await File.WriteAllTextAsync(
            Path.Combine(workspace, "count.fth"),
            """
            STDIN OPEN-GUNZIP THROW VALUE PACKED
            : .LINE ( addr u -- )  TYPE ." |" ;
            PACKED ' .LINE EACH-LINE  PACKED CLOSE-FILE THROW
            STDOUT OPEN-GUNZIP NIP .  STDERR OPEN-GUNZIP NIP .
            """,
            cancellation
        );

        using var process = Process.Start(new ProcessStartInfo("sh", ["-c", $"printf 'ws-07 19.5\\nws-08 -3.5\\n' | gzip | '{forth}' count.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var printed = process.StandardOutput.ReadToEndAsync(cancellation);
        var errors = process.StandardError.ReadToEndAsync(cancellation);

        await process.WaitForExitAsync(cancellation);

        Assert.Equal(("ws-07 19.5|ws-08 -3.5|-269 -269 ", "", 0), (await printed, await errors, process.ExitCode));
    }

    [Fact(Timeout = 30_000)]
    public async Task LineErrorsTakeAFilesForm() {
        static async Task<(string Output, string Errors, int Status)> Run(string workspace, string input, CancellationToken cancellation, params string[] arguments) {
            using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), arguments) {
                WorkingDirectory = workspace,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            })!;
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.StandardInput.WriteAsync(input.AsMemory(), cancellation);
            forth.StandardInput.Close();
            await forth.WaitForExitAsync(cancellation);

            return (await output, await errors, forth.ExitCode);
        }

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(LineErrorsTakeAFilesForm));
        var input = "10\n5\n0\n4\n";

        await File.WriteAllTextAsync(Path.Combine(workspace, "ratio.fth"), ": RATIO ( n -- )  100 SWAP / . CR ;\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "ratios.fth"), "INCLUDE ratio.fth\n10 RATIO 5 RATIO\n0 RATIO\n4 RATIO\n", cancellation);

        var lines = await Run(workspace, input, cancellation, "ratio.fth", "-n", "S>N? DROP RATIO");
        var file = await Run(workspace, "", cancellation, "ratios.fth");

        Assert.Equal(("10 \n20 \n", "stdin:3:1: error: /: Division by zero. [-10]\n  at RATIO (ratio.fth:1:28)\n", 1), lines);
        Assert.Equal(lines with { Errors = lines.Errors.Replace("stdin:3:1:", "ratios.fth:3:3:") }, file);

        var linesJson = await Run(workspace, input, cancellation, "--json", "ratio.fth", "-n", "S>N? DROP RATIO");
        var fileJson = await Run(workspace, "", cancellation, "--json", "ratios.fth");

        Assert.Equal(
            (
                """{"format":1,"release":null,"output":"10 \n20 \n","diagnostics":[{"code":-10,"severity":"error","file":"stdin","line":3,"column":1,"message":"/: Division by zero.","trace":[{"kind":"word","name":"RATIO","file":"ratio.fth","line":1,"column":28,"times":1}]}]}""" + "\n",
                "",
                1
            ),
            linesJson
        );
        Assert.Equal(linesJson with { Output = linesJson.Output.Replace("""stdin","line":3,"column":1""", """ratios.fth","line":3,"column":3""") }, fileJson);
    }

    [Fact(Timeout = 30_000)]
    public async Task ProgramsLeftOpenKeepRunning() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses sh and sleep.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ProgramsLeftOpenKeepRunning));
        var late = Path.Combine(workspace, "late.txt");

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["-e", """S" sh" S" -c" S" sleep 2; echo Late > late.txt" 3 R/O OPEN-PROGRAM THROW DROP BYE"""]) {
            WorkingDirectory = workspace,
        })!;

        await forth.WaitForExitAsync(cancellation);

        Assert.Equal(0, forth.ExitCode);
        Assert.False(File.Exists(late));

        while (!File.Exists(late) || new FileInfo(late).Length == 0) {
            await Task.Delay(50, cancellation);
        }

        Assert.Equal("Late\n", await File.ReadAllTextAsync(late, cancellation));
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
    public async Task CtrlCInterruptsBlockingFunction() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Sends Ctrl+C with kill.");

        var cancellation = TestContext.Current.CancellationToken;
        var library = Path.Combine(Suite.Root, "Forth.Tests/Programs/clibrary.fth");

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.StandardInput.WriteLineAsync($"S\" {library}\" INCLUDED  .( Waiting) CR  STDOUT FLUSH-FILE THROW  2000 ' CT-SLEEP CATCH .".AsMemory(), cancellation);
            await forth.StandardInput.FlushAsync(cancellation);

            Assert.Equal("Waiting", (await forth.StandardOutput.ReadLineAsync(cancellation))?.Trim());

            await Task.Delay(200, cancellation);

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

        Assert.Equal("3600 7200 2026-12-14 10:30 -1 \n3600 7200 2026 12 14 10 30 -1 \n", await Run("Europe/Paris"));
        Assert.Equal("-18000 -14400 2026-12-14 04:30 -1 \n-18000 -14400 2026 12 14 4 30 -1 \n", await Run("America/New_York"));
        Assert.Equal("19800 19800 2026-12-14 15:00 -1 \n19800 19800 2026 12 14 15 0 -1 \n", await Run("Asia/Kolkata"));
        Assert.Equal("0 0 2026-12-14 09:30 -1 \n0 0 2026 12 14 9 30 -1 \n", await Run("UTC"));

        async Task<string> Run(string zone) {
            var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), [
                "-e",
                """
                1797240600 UTC-OFFSET . 1782907200 UTC-OFFSET .
                1797240600 DUP UTC-OFFSET + S" %F %R" TIME>S TYPE SPACE
                TIME&DATE DATE>TIME NOW DUP UTC-OFFSET + - ABS 2 < . CR
                1797240600 S" " ZONE-OFFSET . 1782907200 S" " ZONE-OFFSET .
                1797240600 S" " TIME>ZONE-DATE . . . . . DROP
                1797240600 S" " TIME>ZONE-DATE S" " ZONE-DATE>TIME 1797240600 = . CR BYE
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
            (
                "task-test.fth",
                """
                TASK HELPER  HELPER CONSTRUCT
                : BREAK ( -- )  10 MS  1 0 / DROP ;
                T{ ' BREAK HELPER START-TASK -> }T
                """
            ),
            (
                "wait-test.fth",
                """
                TASK HELPER  HELPER CONSTRUCT
                : FINISH ( -- )  10 MS  ." Finished" CR ;
                T{ ' FINISH HELPER START-TASK -> }T
                """
            ),
        ]) {
            await File.WriteAllTextAsync(Path.Combine(workspace, name), text, cancellation);
        }

        var failure = "fail-test.fth:3:1: error: INCORRECT RESULT: T{ 2 4 AVERAGE -> 4 }T\n  Actual: 3\n";

        Assert.Equal(("2 tests passed.\n", "", 0), await Test("--test", "pass-test.fth"));
        Assert.Equal(
            ($"{failure}4 tests passed, 3 failed.\n", "stop-test.fth:3:3: error: Assertion failed at calc.fth:4. [-279]\n  at HALF (calc.fth:4:26)\nFile not found: missing.fth\n", 1),
            await Test("--test", "pass-test.fth", "fail-test.fth", "stop-test.fth", "missing.fth")
        );
        Assert.Equal(("1 test passed, 1 failed.\n", "bye-test.fth: Exit status 3.\n", 1), await Test("--test", "bye-test.fth"));
        Assert.Equal(("1 test passed, 1 failed.\n", "HELPER: BREAK: /: Division by zero.\n  at BREAK (task-test.fth:2:28)\ntask-test.fth: A task failed, and nothing joined it.\n", 1), await Test("--test", "task-test.fth"));
        Assert.Equal(("Finished\n1 test passed.\n", "", 0), await Test("--test", "wait-test.fth"));
        Assert.Equal(("2 tests passed.\n2 of 4 definitions ran. These didn't:\ncalc.fth:2: CUBE\ncalc.fth:5: AVERAGE\n", "", 0), await Test("--test", "--cover", "pass-test.fth"));
        Assert.Equal(($"{failure}3 tests passed, 1 failed.\nAll 4 definitions ran.\n", "", 1), await Test("--test", "--cover", "pass-test.fth", "fail-test.fth"));
        Assert.Equal(("", "Usage: ians-forth --test FILE..., ians-forth --test --cover FILE..., or ians-forth --test FILE:LINE\n", 2), await Test("--test", "--cover"));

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
    public async Task TestOptionReportsLeaks() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(TestOptionReportsLeaks));

        foreach (var (name, text) in ((string, string)[])[
            (
                "notes.fth",
                """
                : SCRATCH ( -- addr )  100 ALLOCATE THROW ;
                VARIABLE KEPT
                """
            ),
            (
                "leak-test.fth",
                """
                REQUIRE notes.fth
                T{ SCRATCH KEPT ! -> }T
                T{ SCRATCH FREE -> 0 }T
                S" notes.fth" R/O OPEN-FILE THROW CONSTANT NOTES
                TABLE CONSTANT NAMES
                10 ALLOCATE THROW FREE-LATER DROP
                S" notes.fth" R/O OPEN-FILE THROW CLOSE-LATER DROP
                TASK HELPER  HELPER CONSTRUCT
                : ASSIST ( -- )  SCRATCH DROP ;
                ' ASSIST HELPER START-TASK PAUSE
                """
            ),
            (
                "rounds-test.fth",
                """
                : ONE-ROUND ( -- )  100 ALLOCATE THROW FREE-LATER DROP  TABLE FREE-LATER DROP  S" x" SCANNER FREE-LATER DROP  S" text" S>FILE CLOSE-LATER DROP  S" abc" ['] TYPE >STRING-EXECUTE DROP FREE-LATER DROP  S" abc" GZIP 2DROP ;
                : ROUNDS ( n -- )  0 ?DO ['] ONE-ROUND SCOPE-EXECUTE LOOP ;
                T{ 1000 ROUNDS -> }T
                T{ 1000 ALLOCATE THROW FREE -> 0 }T
                """
            ),
            (
                "lifetimes-test.fth",
                """
                : SPEND ( -- )  20 0 ?DO  I N>S 2DROP  LOOP ;
                TASK SPENDER  SPENDER CONSTRUCT
                T{ ' SPEND SPENDER START-TASK PAUSE  S" abc" GZIP GUNZIP S" abc" STR= -> TRUE }T
                T{ S" abc" DEFLATE INFLATE S" abc" COMPARE  S" a b" TABULATE NIP -> 0 3 }T
                : WRITE-PACKED ( fileid -- )  >R S" abc" GZIP R> WRITE-FILE THROW ;
                S" packed.gz" W/O BIN ' WRITE-PACKED CREATE-FILE-EXECUTE
                : UNPACK ( fileid -- addr u )  ['] SLURP-FID OPEN-GUNZIP-EXECUTE ;
                T{ S" packed.gz" R/O BIN ' UNPACK OPEN-FILE-EXECUTE  OVER >R S" abc" COMPARE R> FREE -> 0 0 }T
                0 VALUE PACKED
                T{ S" packed.gz" R/O BIN OPEN-FILE THROW DUP TO PACKED OPEN-GUNZIP THROW CLOSE-FILE PACKED CLOSE-FILE -> 0 0 }T
                BEGIN-IMPLEMENTATION QUIET-FILE
                  CLOSER IMPLEMENTATION
                  : CLOSE-FILE ( fileid -- ior )  CLOSE-FILE ;
                END-IMPLEMENTATION
                T{ S" x" S>FILE QUIET-FILE CLOSE-FILE -> 0 }T
                1 CHANNEL VALUE HANDOFF
                : RECEIVER ( -- )  HANDOFF RECEIVE DROP FREE-LATER DROP ;
                T{ ' RECEIVER SPENDER START-TASK  TABLE HANDOFF SEND  PAUSE -> }T
                T{ HANDOFF FREE -> 0 }T
                """
            ),
            (
                "handed-test.fth",
                """
                : OPENED ( -- addr )  10 ALLOCATE THROW  DUP FREE-LATER HAND-OVER ;
                : USE-OPENED ( -- )  ['] OPENED SCOPE-EXECUTE DROP ;
                T{ ' USE-OPENED SCOPE-EXECUTE -> }T
                TASK HOLDER  HOLDER CONSTRUCT
                1 CHANNEL VALUE PASSED
                : KEEP-GIFT ( -- )  PASSED RECEIVE 2DROP ;
                : PASS-ON ( -- )  ['] KEEP-GIFT HOLDER START-TASK  20 ALLOCATE THROW FREE-LATER  DUP HOLDER GIVE  PASSED SEND  HOLDER JOIN ;
                T{ ' PASS-ON SCOPE-EXECUTE -> }T
                : FREED-BY-HAND ( -- )  30 ALLOCATE THROW  DUP FREE-LATER DISMISS  FREE THROW ;
                T{ ' FREED-BY-HAND SCOPE-EXECUTE -> }T
                : KEPT-FOR-GOOD ( -- )  40 ALLOCATE THROW  FREE-LATER DISMISS ;
                T{ ' KEPT-FOR-GOOD SCOPE-EXECUTE -> }T
                T{ PASSED FREE -> 0 }T
                """
            ),
            (
                "late-test.fth",
                """
                T{ 3 N>S SAVE-MEM OVER FREE-LATER DROP  4 N>S 2DROP  S" 3" STR= -> TRUE }T
                T{ 3 N>S  4 N>S 2DROP  S" 3" STR= -> TRUE }T
                """
            ),
        ]) {
            await File.WriteAllTextAsync(Path.Combine(workspace, name), text, cancellation);
        }

        Assert.Equal(("2 tests passed.\n", "", 0), await Test("--test", "rounds-test.fth"));
        Assert.Equal(("7 tests passed.\n", "", 0), await Test("--test", "lifetimes-test.fth"));
        Assert.Equal(("5 tests passed.\nhanded-test.fth left 1 block of memory allocated:\nhanded-test.fth:12: SCOPE-EXECUTE\n", "", 0), await Test("--test", "handed-test.fth"));
        Assert.Equal(("1 test passed, 1 failed.\n", "late-test.fth:2:30: error: STR=: Invalid address range. [-9]\n", 1), await Test("--test", "late-test.fth"));
        Assert.Equal(("0 \n", "", 0), await Test("late-test.fth", "-e", "#ERRORS @ . CR BYE"));
        Assert.Equal(
            ("2 tests passed.\nleak-test.fth left 3 blocks of memory allocated and 1 file open:\nleak-test.fth:2: SCRATCH\nleak-test.fth:4: OPEN-FILE\nleak-test.fth:5: TABLE\nleak-test.fth:10: PAUSE in task HELPER\n", "", 0),
            await Test("--test", "leak-test.fth")
        );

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

    [Fact(Timeout = 60_000)]
    public async Task UntrustedInputLeavesNothingBehind() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(UntrustedInputLeavesNothingBehind));

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--test", Path.Combine(Suite.Root, "Forth.Tests/Programs/untrustedtest.fth")]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        Assert.Equal(("", 0), (await errors, forth.ExitCode));
        Assert.Matches(@"^\nEnd of untrusted input tests\n\d+ tests passed\.\n$", await output);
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
        Assert.Equal("main.fth:8:5: error: /: Division by zero. [-10]\n", errors);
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

    [Fact(Timeout = 60_000)]
    public async Task BuiltProgramReadsEmbeddedFiles() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(BuiltProgramReadsEmbeddedFiles));
        var app = Path.Combine(workspace, "app");
        var elsewhere = Path.Combine(workspace, "elsewhere");
        var forth = Path.Combine(AppContext.BaseDirectory, "ians-forth");

        foreach (var (name, text) in ((string, string)[])[
            (
                "app/main.fth",
                """
                    S" data/words.txt" PROGRAM-PATH SLURP-FILE  2DUP TYPE  DROP FREE THROW
                    S" data/words.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW
                    S" data/notes.md" PROGRAM-PATH FILE-EXISTS? . CR
                    S" static/.secret" PROGRAM-PATH FILE-EXISTS? . CR
                    S" " PROGRAM-PATH NIP 1+ CONSTANT ROOT
                    : SHOW ( addr u -- )  ROOT /STRING TYPE SPACE ;
                    S" static/**" PROGRAM-PATH ' SHOW GLOB CR
                    S" */*.txt" PROGRAM-PATH ' SHOW GLOB CR
                    S" static/css" PROGRAM-PATH DIR-EXISTS? .  S" " PROGRAM-PATH DIR-EXISTS? . CR
                    S" " PROGRAM-PATH OPEN-DIR THROW VALUE TOP
                    PAD 80 TOP READ-DIR THROW DROP  PAD SWAP TYPE CR
                    TOP CLOSE-DIR THROW
                    S" static/css" PROGRAM-PATH OPEN-DIR THROW VALUE CSS
                    PAD 80 CSS READ-DIR THROW DROP  PAD SWAP TYPE CR
                    CSS CLOSE-DIR THROW
                    S" data/words.txt" PROGRAM-PATH R/O BIN OPEN-FILE THROW VALUE WORD-FILE
                    PAD 5 WORD-FILE READ-FILE THROW  PAD SWAP TYPE CR
                    WORD-FILE CLOSE-FILE THROW
                    S" data/words.txt" PROGRAM-PATH R/O OPEN-FILE THROW TO WORD-FILE
                    : BRACKET ( addr u -- )  ." [" TYPE ." ]" ;
                    WORD-FILE ' BRACKET EACH-LINE CR
                    WORD-FILE CLOSE-FILE THROW
                    S" static/index.html" PROGRAM-PATH TEMPLATE-FILE EXECUTE
                    S" lib/extra.fth" PROGRAM-PATH INCLUDED
                    S" data/words.txt" PROGRAM-PATH S" copy.txt" COPY-FILE .  S" copy.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW
                    S" data/words.txt" PROGRAM-PATH R/W OPEN-FILE NIP . CR
                    """
            ),
            ("app/project.fth", "MAIN main.fth\nOUTPUT reader\nEMBED data/*.txt\nEMBED static/**\n"),
            ("app/lib/extra.fth", ".( Included) CR\n"),
            ("app/data/words.txt", "embedded words\nsecond line\n"),
            ("app/data/notes.md", "Not embedded\n"),
            ("app/static/index.html", "<h1>{{ S\" Hello\" TYPE }}</h1>\n"),
            ("app/static/css/site.css", "body {}\n"),
            ("app/static/.secret", "Not embedded\n"),
            ("elsewhere/data/words.txt", "folder's words\n"),
        ]) {
            var path = Path.Combine(workspace, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellation);
        }

        string[] read = [
            "embedded words",
            "second line",
            "folder's words",
        ];
        string[] found = [
            "static/css static/css/site.css static/index.html",
            "data/words.txt",
            "-1 -1",
            "data",
            "site.css",
            "embed",
            "[embedded words][second line]",
            "<h1>Hello</h1>",
            "Included",
            "0 embedded words",
            "second line",
        ];

        Assert.Equal((0, string.Join('\n', [.. read, "-1", "-1", .. found, "0"]), ""), await Run(elsewhere, forth, "../app/main.fth"));

        Assert.Equal((0, "", ""), await Run(app, forth, "--build"));
        Assert.Equal((0, "", ""), await Run(app, forth, "--build", "main.fth", "-o", "../elsewhere/copy", "--embed", "data/*.txt", "--embed", "static"));

        Assert.Equal((1, "", "No files match nothing/*.\n"), await Run(app, forth, "--build", "main.fth", "-o", "missing", "--embed", "nothing/*"));
        Assert.Equal((1, "", "No files match missing.txt.\n"), await Run(app, forth, "--build", "--embed", "missing.txt"));
        Assert.Equal((1, "", "Unable to embed ../elsewhere/*, because embedded files have to be in main.fth's folder or a folder inside it.\n"), await Run(app, forth, "--build", "main.fth", "-o", "missing", "--embed", "../elsewhere/*"));
        Assert.Equal((2, "", "Usage: ians-forth --build FILE -o OUT, or ians-forth --build in a project, with --embed PATTERN for each pattern of files to embed\n"), await Run(app, forth, "--build", "main.fth", "--embed"));
        Assert.False(File.Exists(Path.Combine(app, "missing")));

        File.Move(Path.Combine(app, "reader"), Path.Combine(elsewhere, "reader"));
        Directory.Delete(app, recursive: true);

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(elsewhere, name));
        }

        foreach (var program in (string[])["reader", "copy"]) {
            Assert.Equal((0, string.Join('\n', [.. read, "0", "0", .. found, "-69"]), ""), await Run(elsewhere, Path.Combine(elsewhere, program)));
        }

        async Task<(int Status, string Output, string Errors)> Run(string folder, string program, params string[] arguments) {
            using var process = Process.Start(new ProcessStartInfo(program, arguments) {
                WorkingDirectory = folder,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;

            var printed = process.StandardOutput.ReadToEndAsync(cancellation);
            var reported = process.StandardError.ReadToEndAsync(cancellation);

            await process.WaitForExitAsync(cancellation);

            return (process.ExitCode, string.Join('\n', (await printed).TrimEnd('\n').Split('\n').Select(line => line.TrimEnd())), await reported);
        }
    }

    [Theory(Timeout = 30_000)]
    [InlineData("", 0, new string[0])]
    [InlineData("1 0 / DROP", 1, new[] { "profiled.fth:9:5: error: /: Division by zero. [-10]" })]
    [InlineData("3 (BYE)", 3, new string[0])]
    public async Task ProfileOptionShowsWorkingAndWaiting(string ending, int code, string[] reported) {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace($"{nameof(ProfileOptionShowsWorkingAndWaiting)}-{code}");

        await File.WriteAllTextAsync(
            Path.Combine(workspace, "profiled.fth"),
            $"""
            : SQUARE ( n -- n*n )  DUP * ;
            : SQUARES ( -- )  1000 0 DO I SQUARE DROP LOOP ;
            : DOZE ( -- )  50 MS ;
            TASK FIRST  FIRST CONSTRUCT
            TASK SECOND  SECOND CONSTRUCT
            ' DOZE FIRST START-TASK  ' DOZE SECOND START-TASK
            SQUARES  FIRST JOIN  SECOND JOIN
            .( Done) CR
            {ending}
            """,
            cancellation
        );

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--profile", "profiled.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            var lines = (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')).ToList();
            var header = lines.IndexOf("Calls  Working  Waiting  Word");

            Assert.Equal(code, forth.ExitCode);
            Assert.Equal("Done\n", await output);
            Assert.Equal(reported, lines[..Math.Max(header, 0)]);

            var rows = lines[(header + 1)..].Select(line => ProfileRow().Match(line)).ToList();

            Assert.All(rows, row => Assert.True(row.Success));
            Assert.Equal(["DOZE", "SQUARE", "SQUARES"], rows.Select(row => row.Groups["word"].Value).Order());

            var working = rows.Select(row => Seconds(row.Groups["working"].Value)).ToList();
            var named = rows.ToDictionary(row => row.Groups["word"].Value);

            Assert.Equal(working.OrderDescending(), working);
            Assert.Equal(("2", true), (named["DOZE"].Groups["calls"].Value, Seconds(named["DOZE"].Groups["waiting"].Value) >= 0.095));
            Assert.Equal(("1000", false), (named["SQUARE"].Groups["calls"].Value, named["SQUARE"].Groups["waiting"].Success));
            Assert.Equal(("1", false), (named["SQUARES"].Groups["calls"].Value, named["SQUARES"].Groups["waiting"].Success));
        }
        finally {
            forth.Kill();
        }

        static double Seconds(string duration) =>
            duration.Split(' ') is [var value, var unit]
                ? double.Parse(value, CultureInfo.InvariantCulture) * unit switch { "ns" => 1e-9, "µs" => 1e-6, "ms" => 1e-3, _ => 1 }
                : double.NaN;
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
            
            Assert.Equal(["part.fth:1:5: error: /: Division by zero. [-10]", "  included from main.fth:1:1"], [await Line(forth.StandardError), await Line(forth.StandardError)]);

            await File.WriteAllTextAsync(part, ".( Second) CR\n", cancellation);
            
            Assert.Equal(["Second", "Main"], [await Line(forth.StandardOutput), await Line(forth.StandardOutput)]);
        }
        finally {
            forth.Kill();
        }

        async Task<string?> Line(StreamReader reader) =>
            (await reader.ReadLineAsync(cancellation))?.TrimEnd();
    }

    [Fact(Timeout = 30_000)]
    public async Task WatchCancelsTasksLeftRunning() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(WatchCancelsTasksLeftRunning));
        var main = Path.Combine(workspace, "main.fth");
        var program = """
            TASK SERVER  SERVER CONSTRUCT
            : CLOSED ( x -- )  DROP ." Closed" CR ;
            : SERVE-FOREVER ( -- )  0 ['] CLOSED EXECUTE-LATER DROP  BEGIN 50 MS AGAIN ;
            ' SERVE-FOREVER SERVER START-TASK

            """;

        await File.WriteAllTextAsync(main, $"{program}.( First) CR\n", cancellation);

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--watch", "main.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            Assert.Equal("First", await Line(forth.StandardOutput));

            await File.WriteAllTextAsync(main, $"{program}.( Second) CR\n", cancellation);

            Assert.Equal(["Closed", "Second"], [await Line(forth.StandardOutput), await Line(forth.StandardOutput)]);
        }
        finally {
            forth.Kill();
        }

        async Task<string?> Line(StreamReader reader) =>
            (await reader.ReadLineAsync(cancellation))?.TrimEnd();
    }

    [Fact(Timeout = 30_000)]
    public async Task InstallScriptChecksTheDownload() {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Runs install.sh.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(InstallScriptChecksTheDownload));
        var name = $"ians-forth-{(OperatingSystem.IsMacOS() ? "osx" : "linux")}-{RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}";
        var releases = Path.Combine(workspace, "releases");
        var archive = Path.Combine(releases, "download/0.0.1", $"{name}.tar.gz");
        var sums = Path.Combine(releases, "download/0.0.1/SHA256SUMS");
        var bin = Path.Combine(workspace, "bin");
        var program = "#!/bin/sh\nexit 0\n";

        Directory.CreateDirectory(Path.GetDirectoryName(archive)!);

        await using (var file = File.Create(archive))
        await using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
        await using (var tar = new TarWriter(gzip)) {
            await tar.WriteEntryAsync(new PaxTarEntry(TarEntryType.Directory, $"{name}/"), cancellation);
            await tar.WriteEntryAsync(new PaxTarEntry(TarEntryType.RegularFile, $"{name}/ians-forth") {
                Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                DataStream = new MemoryStream(Encoding.UTF8.GetBytes(program)),
            }, cancellation);
        }

        var checksum = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(archive, cancellation)));
        var downloading = $"Downloading {new Uri(archive).AbsoluteUri}\n";

        Assert.Equal((1, downloading, $"error: could not download SHA256SUMS, so {name}.tar.gz could not be checked"), await Install());

        await File.WriteAllTextAsync(sums, $"{new string('0', 64)}  {name}.tar.gz\n", cancellation);
        Assert.Equal((1, downloading, $"error: {name}.tar.gz does not match its checksum in SHA256SUMS"), await Install());

        await File.WriteAllTextAsync(sums, $"{checksum}  ians-forth-freebsd-x64.tar.gz\n", cancellation);
        Assert.Equal((1, downloading, $"error: SHA256SUMS has no checksum for {name}.tar.gz"), await Install());

        Assert.Empty(Directory.GetFileSystemEntries(bin));

        await File.WriteAllTextAsync(sums, $"{checksum}  {name}.tar.gz\n", cancellation);
        Assert.Equal((0, $"{downloading}Installed {bin}/ians-forth\nTo start it, run: ians-forth\n", ""), await Install());
        Assert.Equal(program, await File.ReadAllTextAsync(Path.Combine(bin, "ians-forth"), cancellation));

        async Task<(int Status, string Output, string Error)> Install() {
            var start = new ProcessStartInfo("sh", [Path.Combine(Suite.Root, "install.sh")]) {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            start.Environment["IANS_FORTH_RELEASES"] = new Uri(releases).AbsoluteUri;
            start.Environment["IANS_FORTH_VERSION"] = "0.0.1";
            start.Environment["IANS_FORTH_INSTALL_DIR"] = bin;
            start.Environment["HOME"] = Path.Combine(workspace, "home");
            start.Environment["PATH"] = $"{bin}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";

            using var install = Process.Start(start)!;
            var output = install.StandardOutput.ReadToEndAsync(cancellation);
            var errors = install.StandardError.ReadToEndAsync(cancellation);

            await install.WaitForExitAsync(cancellation);

            return (install.ExitCode, await output, (await errors).TrimEnd('\n').Split('\n')[^1]);
        }
    }
}
