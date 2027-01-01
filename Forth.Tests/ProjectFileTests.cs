using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Forth.Tests;

public class ProjectFileTests {
    private const string LockAdvice = "but project.lock doesn't have it, so run ians-forth --get.";

    public static TheoryData<string> Projects =>
        [.. Directory.GetDirectories(Path.Combine(Suite.Root, "Examples"))
            .Where(folder => File.Exists(Path.Combine(folder, "project.fth")))
            .Select(folder => $"Examples/{Path.GetFileName(folder)}")
            .Append("Templates/package")
            .Order()
        ];

    [Theory(Timeout = 60_000)]
    [MemberData(nameof(Projects))]
    public async Task ExampleProjectsPassTheirCheck(string root) {
        var cancellation = TestContext.Current.CancellationToken;
        var folder = Path.Combine(Suite.Root, root);
        string[] files = [.. Directory.GetFiles(folder, "*.fth").Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];

        Assert.Contains("project.fth", files);

        await Reports(folder, ["project.fth"], 0, [], cancellation);
        await Reports(folder, files, 0, [], cancellation);
    }

    [Fact(Timeout = 60_000)]
    public async Task ManifestsFollowTheirGrammar() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(ManifestsFollowTheirGrammar)));
        var folder = Path.Combine(workspace, "dashboard");

        await Write(folder, [
            ("dashboard.fth", ": SHOW ( -- )  .\" sunny\" CR ;\nSHOW\n"),
            ("pages/index.html", "<p>Sunny</p>\n"),
            ("pages/style.css", "p { color: gold; }\n"),
            ("project.fth", """
                \ A weather station's dashboard
                MAIN
                MAIN dashboard.fth
                OUTPUT dashboard
                OUTPUT board
                EMBED pages/*.html
                EMBED pages/*.css
                IANS-FORTH 0.12
                IANS-FORTH 0.12.0 ( the oldest that has
                  every word this program uses )
                IANS-FORTH 0.13.0
                DEPENDS
                DEPENDS charts https://github.com/someone/charts-forth 1.0
                DEPENDS Charts https://github.com/someone/charts-forth v1.0.0
                DEPENDS charts https://github.com/someone/charts-forth v1.0.0
                DEPENDS gauges https://github.com/someone/gauges-forth v0.3.0
                DEPENDS charts https://github.com/someone/other-charts v1.1.0
                : SHOW ( -- )  ." sunny" ;
                2 3 + .

                """),
        ], cancellation);

        await Reports(folder, ["project.fth"], 1, [
            "project.fth:2:1: error: MAIN: Requires a file name. [-24]",
            "project.fth:5:1: error: OUTPUT: Line 4 already has output. [-24]",
            "project.fth:8:12: error: IANS-FORTH: 0.12 isn't a version such as 0.9.0. [-24]",
            "project.fth:11:1: error: IANS-FORTH: Line 9 already has ians-forth. [-24]",
            "project.fth:12:1: error: DEPENDS: Requires a name, a URL and a tag. [-24]",
            "project.fth:13:56: error: DEPENDS: 1.0 isn't a tag such as v1.2.0. [-24]",
            "project.fth:14:9: error: DEPENDS: Charts isn't a package name, which has only lowercase letters, digits and hyphens. [-24]",
            $"project.fth:15:9: warning: DEPENDS: project.fth asks for charts v1.0.0 from https://github.com/someone/charts-forth, {LockAdvice} [lockfile]",
            $"project.fth:16:9: warning: DEPENDS: project.fth asks for gauges v0.3.0 from https://github.com/someone/gauges-forth, {LockAdvice} [lockfile]",
            "project.fth:17:9: error: DEPENDS: Line 15 already has depends charts. [-24]",
            "project.fth:18:1: error: :: Only project words can be used here. [-13]",
            "project.fth:18:16: error: .\": Only project words can be used here. [-13]",
            "project.fth:19:1: error: 2: Only project words can be used here. [-13]",
        ], cancellation);

        Assert.Equal((1, "", "project.fth:2:1: error: MAIN: Requires a file name. [-24]\n"), await Run(folder, ["--build"], cancellation));

        await Write(folder, [("project.fth", "MAIN dashboard.fth\nMAIN show.fth\n")], cancellation);
        Assert.Equal((1, "", "project.fth:2:1: error: MAIN: Line 1 already has main. [-24]\n"), await Run(folder, ["--build"], cancellation));

        await Write(folder, [("project.fth", "MAIN dashboard.fth\nDEPENDS Charts https://github.com/someone/charts-forth v1.0.0\n")], cancellation);
        Assert.Equal((1, "", "project.fth:2:9: error: DEPENDS: Charts isn't a package name, which has only lowercase letters, digits and hyphens. [-24]\n"), await Run(folder, ["--build"], cancellation));

        await Write(folder, [("project.fth", "MAIN dashboard.fth\nOUTPUT board\nEMBED pages/*.html\nEMBED pages/*.css\n")], cancellation);
        await Reports(folder, ["project.fth", "dashboard.fth"], 0, [], cancellation);
        Assert.Equal((0, "", ""), await Run(folder, ["--build"], cancellation));
        Assert.True(File.Exists(Path.Combine(folder, OperatingSystem.IsWindows() ? "board.exe" : "board")));
    }

    [Fact(Timeout = 120_000)]
    public async Task InputsAndTheLockAreReportedApart() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(InputsAndTheLockAreReportedApart)));
        var folder = Path.Combine(workspace, "app");
        var manifest = """
            MAIN dashboard.fth
            EMBED pages/*.html
            DEPENDS charts ../repos/charts v1.0.0
            DEPENDS gauges ../repos/gauges v0.3.0

            """;

        await Tag(Path.Combine(workspace, "repos/charts"), "v1.0.0", [("charts.fth", ": BARS ( n -- )  0 ?DO [CHAR] # EMIT LOOP ;\n")], cancellation);
        await Tag(Path.Combine(workspace, "repos/gauges"), "v0.3.0", [("gauges.fth", ": NEEDLE ( n -- n )  10 MIN ;\n")], cancellation);
        await Write(folder, [("project.fth", manifest)], cancellation);

        await Reports(folder, ["project.fth"], 0, [
            "project.fth:1:6: warning: MAIN: File not found: dashboard.fth [missing-input]",
            "project.fth:2:7: warning: EMBED: No files match pages/*.html. [missing-input]",
            $"project.fth:3:9: warning: DEPENDS: project.fth asks for charts v1.0.0 from ../repos/charts, {LockAdvice} [lockfile]",
            $"project.fth:4:9: warning: DEPENDS: project.fth asks for gauges v0.3.0 from ../repos/gauges, {LockAdvice} [lockfile]",
        ], cancellation);

        await Write(folder, [("dashboard.fth", "REQUIRE charts\nREQUIRE gauges\n12 NEEDLE BARS CR\n"), ("pages/index.html", "<p>Sunny</p>\n")], cancellation);
        Assert.Equal((0, "Got charts v1.0.0\nGot gauges v0.3.0\n", ""), await Run(folder, ["--get"], cancellation));
        await Reports(folder, ["project.fth", "dashboard.fth"], 0, [], cancellation);

        Directory.Delete(Path.Combine(folder, "packages/gauges"), recursive: true);
        await Reports(folder, ["project.fth"], 0, ["project.fth:4:9: warning: DEPENDS: Package not found: gauges. project.lock has it, but packages/gauges isn't there, so run ians-forth --get. [lockfile]"], cancellation);

        Assert.Equal((0, "Got charts v1.0.0\nGot gauges v0.3.0\n", ""), await Run(folder, ["--get"], cancellation));
        await File.AppendAllTextAsync(Path.Combine(folder, "packages/charts/charts.fth"), ": MORE ( -- ) ;\n", cancellation);
        await Reports(folder, ["project.fth"], 0, ["project.fth:3:9: warning: DEPENDS: The files in packages/charts don't match project.lock: something changed them after --get fetched charts v1.0.0. Run ians-forth --get to put them back. [lockfile]"], cancellation);

        Assert.Equal((0, "Got charts v1.0.0\nGot gauges v0.3.0\n", ""), await Run(folder, ["--get"], cancellation));
        Directory.Move(Path.Combine(workspace, "repos/gauges"), Path.Combine(workspace, "repos/old-gauges"));
        await Reports(folder, ["project.fth"], 0, ["project.fth:4:16: warning: DEPENDS: Folder not found: ../repos/gauges [missing-input]"], cancellation);
        Assert.Equal((0, "##########\n", ""), await Run(folder, ["dashboard.fth"], cancellation));

        await using var server = await LanguageClient.Start(folder, cancellation);

        Assert.Equal(
            [
                "project.fth:4:16: warning: DEPENDS: Folder not found: ../repos/gauges [missing-input]",
                $"project.fth:5:9: warning: DEPENDS: project.fth asks for dials v0.1.0 from ../repos/dials, {LockAdvice} [lockfile]",
                "project.fth:5:15: warning: DEPENDS: Folder not found: ../repos/dials [missing-input]",
            ],
            Shown("project.fth", await server.Open("project.fth", $"{manifest}DEPENDS dials ../repos/dials v0.1.0\n"))
        );
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task TheEditorCompletesAndDescribesDirectives() {
        var cancellation = TestContext.Current.CancellationToken;
        var folder = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(TheEditorCompletesAndDescribesDirectives)));

        await Write(folder, [("station.fth", "42 . CR\n")], cancellation);
        await using var server = await LanguageClient.Start(folder, cancellation);

        Assert.Equal(
            ["project.fth:4:1: error: DE: Only project words can be used here. [-13]"],
            Shown("project.fth", await server.Open("project.fth", "MAIN station.fth\nIANS-FORTH 0.12.0\n\nDE\n"))
        );

        Assert.Equal(["depends"], await Labels(server, 3, 2));
        Assert.Equal(["(", "\\", "depends", "embed", "ians-forth", "main", "output"], (await Labels(server, 2, 0)).Order(StringComparer.Ordinal));
        Assert.StartsWith("```forth\nmain ( \"file\" -- )\n```\n\nNames, in a project file, the file that starts the program,", await Hover(server, 0, 2));
        Assert.StartsWith("```forth\nians-forth ( \"version\" -- )\n```\n\nNames, in a project file, the oldest version of Ian's Forth", await Hover(server, 1, 0));
        Assert.Null(await server.Ask("textDocument/hover", "project.fth", 1, 13));
        Assert.Equal([0, 0, 4, 1, 0, 0, 5, 11, 2, 0], (await server.Ask("textDocument/semanticTokens/full", "project.fth"))!["data"]!.AsArray().Take(10).Select(item => (int)item!));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 60_000)]
    public async Task TheVersionIsReportedAfterAnError() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(TheVersionIsReportedAfterAnError)));
        var folder = Path.Combine(workspace, "app");
        var running = Suite.Versioned(workspace, "1.0.0");
        var refusal = "project.fth:3:1: error: ians-forth: project.fth needs Ian's Forth 1.1.0 or newer, and this is 1.0.0. [-277]";

        await Write(folder, [("project.fth", "MAIN\n42 CONSTANT ANSWER\nIANS-FORTH 1.1.0\n"), ("hi.fth", "42 . CR\n")], cancellation);

        await Reports(folder, ["project.fth"], 1, [
            "project.fth:1:1: error: MAIN: Requires a file name. [-24]",
            "project.fth:2:1: error: 42: Only project words can be used here. [-13]",
            refusal,
        ], cancellation, running);
        await Reports(folder, ["hi.fth"], 1, [refusal], cancellation, running);
    }

    [Fact(Timeout = 120_000)]
    public async Task AVersionDeepInThePackagesIsReportedWhereTheProgramAsks() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(AVersionDeepInThePackagesIsReportedWhereTheProgramAsks)));
        var folder = Path.Combine(workspace, "app");
        var running = Suite.Versioned(workspace, "1.0.0");

        await Tag(Path.Combine(workspace, "repos/text"), "v1.0.0", [("text.fth", ": TEXT ( -- )  .\" text\" CR ;\n"), ("project.fth", "IANS-FORTH 1.1.0\n")], cancellation);
        await Tag(Path.Combine(workspace, "repos/greet"), "v1.0.0", [("greet.fth", "REQUIRE text\n: GREET ( -- )  .\" greet \" TEXT ;\n"), ("project.fth", "DEPENDS text ../text v1.0.0\n")], cancellation);
        await Write(folder, [("project.fth", "MAIN main.fth\nDEPENDS greet ../repos/greet v1.0.0\n"), ("main.fth", "REQUIRE greet\nGREET\n")], cancellation);

        Assert.Equal((0, "Got greet v1.0.0\nGot text v1.0.0\n", ""), await Run(folder, ["--get"], cancellation));
        await Reports(folder, ["main.fth"], 0, [], cancellation);
        await Reports(folder, ["project.fth", "main.fth"], 1, ["main.fth:1:1: error: REQUIRE: text needs Ian's Forth 1.1.0 or newer, and this is 1.0.0. [-277]"], cancellation, running, complete: false);
    }

    [Fact(Timeout = 120_000)]
    public async Task APackageThatCantLoadIsReportedWhereTheProgramAsks() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(APackageThatCantLoadIsReportedWhereTheProgramAsks)));
        var folder = Path.Combine(workspace, "app");
        var missing = "REQUIRE: Package gauges could not load calibration.fth. [-38]";

        await Tag(Path.Combine(workspace, "repos/gauges"), "v1.0.0", [("gauges.fth", "REQUIRE calibration.fth\n: NEEDLE ( n -- n )  10 MIN ;\n")], cancellation);
        await Tag(Path.Combine(workspace, "repos/station"), "v1.0.0", [("station.fth", "REQUIRE gauges\n: READING ( -- n )  12 NEEDLE ;\n"), ("project.fth", "DEPENDS gauges ../gauges v1.0.0\n")], cancellation);
        await Tag(Path.Combine(workspace, "repos/units"), "v1.0.0", [("units.fth", ": KILOMETRES ( n -- n )  DUP ;\nS\" : MILES ( n -- n )  1609 * ;\" EVALUATE\n: LEAGUES ( n -- n )  MILES 3 * ;\n")], cancellation);
        await Write(folder, [
            ("project.fth", "MAIN main.fth\nDEPENDS gauges ../repos/gauges v1.0.0\nDEPENDS station ../repos/station v1.0.0\nDEPENDS units ../repos/units v1.0.0\n"),
            ("main.fth", "REQUIRE gauges\n12 NEEDLE .\n"),
            ("relay.fth", "REQUIRE station\nREADING .\n"),
            ("convert.fth", "REQUIRE units\n2 LEAGUES .\n"),
        ], cancellation);

        Assert.Equal((0, "Got gauges v1.0.0\nGot station v1.0.0\nGot units v1.0.0\n", ""), await Run(folder, ["--get"], cancellation));
        Assert.Equal((1, "", $"{Path.Combine("packages", "gauges", "gauges.fth")}:1:1: error: REQUIRE: File not found: calibration.fth [-38]\n  included from main.fth:1:1\n"), await Run(folder, ["main.fth"], cancellation));
        await Reports(folder, ["main.fth"], 1, [$"main.fth:1:1: error: {missing}"], cancellation, complete: false);
        await Reports(folder, ["relay.fth"], 1, [$"relay.fth:1:1: error: {missing}"], cancellation, complete: false);
        await Reports(folder, ["convert.fth"], 0, [], cancellation);
    }

    [Fact(Timeout = 60_000)]
    public async Task APackageFileOutsideTheProjectFailsOnlyAStrictCheck() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(APackageFileOutsideTheProjectFailsOnlyAStrictCheck)));
        var folder = Path.Combine(workspace, "app");
        var unread = "calendar.fth:1:1: error: REQUIRE: Package almanac: INCLUDE: Not read, since ../../../shared/moons.fth is outside the project's folder. [outside-folder]";

        await Write(workspace, [("shared/moons.fth", ": MOON ( -- n )  4 ;\n")], cancellation);
        await Tag(Path.Combine(workspace, "repos/almanac"), "v1.0.0", [("almanac.fth", "INCLUDE ../../../shared/moons.fth\n: PHASE ( -- n )  MOON ;\n")], cancellation);
        await Write(folder, [("project.fth", "MAIN calendar.fth\nDEPENDS almanac ../repos/almanac v1.0.0\n"), ("calendar.fth", "REQUIRE almanac\nPHASE . CR\n")], cancellation);

        Assert.Equal((0, "Got almanac v1.0.0\n", ""), await Run(folder, ["--get"], cancellation));
        Assert.Equal((0, "4 \n", ""), await Run(folder, ["calendar.fth"], cancellation));
        await Reports(folder, ["calendar.fth"], 0, [], cancellation, complete: false);
        Assert.Equal((1, "", $"{unread}\n"), await Run(folder, ["--check", "--strict", "calendar.fth"], cancellation));
        Assert.Equal([unread], Listed(JsonNode.Parse((await Run(folder, ["--json", "--check", "--strict", "calendar.fth"], cancellation)).Output)!));
    }

    [Fact(Timeout = 120_000)]
    public async Task APackagesFirstErrorIsReportedWhereTheProgramAsks() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(APackagesFirstErrorIsReportedWhereTheProgramAsks)));
        var folder = Path.Combine(workspace, "app");
        var typo = $"REQUIRE: Package charts could not load: {Path.Combine("packages", "charts", "charts.fth")}:1:33: EMTI: Unable to recognize word. [-13]";

        await Tag(Path.Combine(workspace, "repos/charts"), "v1.0.0", [("charts.fth", ": BARS ( n -- )  0 ?DO [CHAR] # EMTI LOOP ;\n: BAR ( -- )  1 BRAS ;\n")], cancellation);
        await Tag(Path.Combine(workspace, "repos/dials"), "v1.0.0", [("dials.fth", ": POINTER ( n -- n )  2/\n")], cancellation);
        await Write(folder, [
            ("project.fth", "MAIN plot.fth\nDEPENDS charts ../repos/charts v1.0.0\nDEPENDS dials ../repos/dials v1.0.0\n"),
            ("plot.fth", "REQUIRE charts\n3 BARS CR\n"),
            ("late.fth", "S\" 2 3 + DROP\" EVALUATE\nREQUIRE charts\n"),
            ("dial.fth", "REQUIRE dials\n9 POINTER .\n"),
        ], cancellation);

        Assert.Equal((0, "Got charts v1.0.0\nGot dials v1.0.0\n", ""), await Run(folder, ["--get"], cancellation));
        await Reports(folder, ["plot.fth"], 1, [$"plot.fth:1:1: error: {typo}"], cancellation);
        await Reports(folder, ["late.fth"], 1, [$"late.fth:2:1: error: {typo}"], cancellation);
        await Reports(folder, ["dial.fth"], 1, [$"dial.fth:1:1: error: REQUIRE: Package dials could not load: {Path.Combine("packages", "dials", "dials.fth")}:1:1: Unclosed definition of POINTER. [-22]"], cancellation);
        Assert.Equal((0, "", ""), Formatted.WithoutCase(await Run(folder, ["--format", "--check", "dial.fth"], cancellation)));
    }

    [Fact(Timeout = 60_000)]
    public async Task ARequireUnderABrokenProjectFileGivesItsError() {
        var cancellation = TestContext.Current.CancellationToken;
        var folder = Suite.CreateWorkspace(Path.Combine(nameof(ProjectFileTests), nameof(ARequireUnderABrokenProjectFileGivesItsError)));

        await Write(folder, [("project.fth", "MAIN main.fth\nMAIN other.fth\n"), ("main.fth", "REQUIRE charts\n")], cancellation);

        Assert.Equal((1, "", "project.fth:2:1: error: MAIN: Line 1 already has main. [-24]\n  included from main.fth:1:1\n"), await Run(folder, ["main.fth"], cancellation));
        await Reports(folder, ["main.fth"], 1, ["main.fth:1:1: error: REQUIRE: project.fth:2:1: MAIN: Line 1 already has main. [-24]"], cancellation, complete: false);
    }

    private static async Task Reports(string folder, string[] files, int status, string[] expected, CancellationToken cancellation, string? program = null, bool complete = true) {
        var (code, output, errors) = await Run(folder, ["--json", "--check", .. files], cancellation, program);
        var document = JsonNode.Parse(output)!;
        var strict = await Run(folder, ["--check", "--strict", .. files], cancellation, program);

        Assert.Equal((status, string.Concat(expected.Select(line => $"{line}\n"))), await Shown(folder, files, program, cancellation));
        Assert.Equal((status, "", complete), (code, errors, (bool)document["complete"]!));
        Assert.Equal(complete ? status : 1, strict.Status);
        Assert.True(code == 0 || document["diagnostics"]!.AsArray().Count > 0, "The check failed without a diagnostic.");
        Assert.True(strict.Status == 0 || strict.Errors.Length > 0, "The strict check failed without a diagnostic.");
        Assert.Equal(expected, Listed(document));

        await using var server = await LanguageClient.Start(folder, cancellation, program: program);

        foreach (var file in files) {
            Assert.Equal(expected.Where(line => line.StartsWith($"{file}:", StringComparison.Ordinal)), Shown(file, await server.Open(file)));
        }

        Assert.Equal(0, await server.Exit());
    }

    private static IEnumerable<string> Listed(JsonNode document) =>
        document["diagnostics"]!.AsArray().Select(diagnostic => $"{diagnostic!["file"]}:{diagnostic["line"]}:{diagnostic["column"]}: {diagnostic["severity"]}: {diagnostic["message"]} [{diagnostic["code"]}]");

    private static async Task<(int Status, string Errors)> Shown(string folder, string[] files, string? program, CancellationToken cancellation) {
        var (status, _, errors) = await Run(folder, ["--check", .. files], cancellation, program);

        return (status, errors);
    }

    private static string[] Shown(string file, JsonArray diagnostics) =>
        [.. diagnostics
            .Select(diagnostic => (
                Line: (int)diagnostic!["range"]!["start"]!["line"]!,
                Column: (int)diagnostic["range"]!["start"]!["character"]!,
                Text: $"{(int)diagnostic["severity"]! switch { 1 => "error", 2 => "warning", _ => "note" }}: {diagnostic["message"]} [{diagnostic["code"]}]"
            ))
            .OrderBy(diagnostic => diagnostic.Line)
            .ThenBy(diagnostic => diagnostic.Column)
            .Select(diagnostic => $"{file}:{diagnostic.Line + 1}:{diagnostic.Column + 1}: {diagnostic.Text}")
        ];

    private static async Task<string[]> Labels(LanguageClient server, int line, int character) =>
        [.. (await server.Ask("textDocument/completion", "project.fth", line, character))!["items"]!.AsArray().Select(item => (string)item!["label"]!)];

    private static async Task<string> Hover(LanguageClient server, int line, int character) =>
        (string)(await server.Ask("textDocument/hover", "project.fth", line, character))!["contents"]!["value"]!;

    private static async Task Write(string folder, (string Name, string Text)[] files, CancellationToken cancellation) {
        foreach (var (name, text) in files) {
            var path = Path.Combine(folder, name);

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, text, cancellation);
        }
    }

    private static async Task Tag(string folder, string tag, (string Name, string Text)[] files, CancellationToken cancellation) {
        Directory.CreateDirectory(folder);
        Git(folder, "init", "-q");

        await Write(folder, files, cancellation);

        Git(folder, "add", "-A");
        Git(folder, "commit", "-q", "-m", tag);
        Git(folder, "tag", tag);
    }

    private static void Git(string folder, params string[] arguments) {
        var start = new ProcessStartInfo("git") {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in (string[])["-c", "init.defaultBranch=main", "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgSign=false", "-c", "tag.gpgSign=false", .. arguments]) {
            start.ArgumentList.Add(argument);
        }

        using var git = Process.Start(start)!;
        var errors = git.StandardError.ReadToEndAsync();

        git.StandardOutput.ReadToEnd();
        git.WaitForExit();

        Assert.True(git.ExitCode == 0, errors.Result);
    }

    private static async Task<(int Status, string Output, string Errors)> Run(string folder, string[] arguments, CancellationToken cancellation, string? program = null) {
        var start = new ProcessStartInfo(program ?? Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments) {
            start.ArgumentList.Add(argument);
        }

        start.Environment["XDG_DATA_HOME"] = Path.Combine(folder, ".home");

        using var forth = Process.Start(start)!;
        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        forth.StandardInput.Close();
        await forth.WaitForExitAsync(cancellation);

        return (forth.ExitCode, await output, await errors);
    }
}
