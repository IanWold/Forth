using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class PortabilityTests {
    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^  (?<name>\S+)", RegexOptions.Multiline)]
    private static partial Regex Listed();

    [Fact(Timeout = 120_000)]
    public async Task ListsTheWordsWhoseHelpSaysTheyAreOutsideTheStandard() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ListsTheWordsWhoseHelpSaysTheyAreOutsideTheStandard));
        var names = Words.Lists.SelectMany(list => list.Value.Keys.Select(name => (List: list.Key, Name: name))).ToList();
        var asking = new StringBuilder();
        var uses = new StringBuilder();

        foreach (var list in names.GroupBy(word => word.List)) {
            var other = list.Key != "forth";

            foreach (var program in new[] { asking, uses }) {
                program.AppendLine(other ? $"ALSO {list.Key}" : "");
            }

            foreach (var (_, name) in list) {
                asking.AppendLine($"CR .( ===) CR HELP {name}");
                uses.AppendLine($"' {name}");
            }

            foreach (var program in new[] { asking, uses }) {
                program.AppendLine(other ? "PREVIOUS" : "");
            }
        }

        await File.WriteAllTextAsync(Path.Combine(workspace, "asking.fth"), asking.ToString(), cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "uses.fth"), uses.ToString(), cancellation);

        var helps = (await Run(workspace, cancellation, "asking.fth")).Split("\n===\n")[1..];
        var report = await Run(workspace, cancellation, "--portability", "uses.fth");

        Assert.Equal(names.Count, helps.Length);

        var said = names.Zip(helps, (word, help) => (word.Name, Help: Spaces().Replace(help, " "))).ToList();
        var listed = Listed().Matches(report).Select(match => match.Groups["name"].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var headings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var heading = "";

        foreach (var line in report.Split('\n')) {
            if (Listed().Match(line) is { Success: true } match) {
                headings[match.Groups["name"].Value] = heading;
            }
            else if (line.Length > 0) {
                heading = line;
            }
        }

        Assert.DoesNotContain("Not known without running the program:", report);
        Assert.Contains("SLURP-FILE", listed);
        Assert.DoesNotContain("DUP", listed);
        Assert.Equal(
            said.Where(word => word.Help.Contains("isn't part of the Forth 2012 standard", StringComparison.Ordinal) || word.Help.Contains("is new in the next version of the Forth standard", StringComparison.Ordinal)).Select(word => word.Name).Order(StringComparer.OrdinalIgnoreCase),
            said.Where(word => listed.Contains(word.Name)).Select(word => word.Name).Order(StringComparer.OrdinalIgnoreCase)
        );
        Assert.Equal("Gforth has them too:", headings["SLURP-FILE"]);
        Assert.Contains("  open-socket (unix/socket.fs)  ", report);
        Assert.Equal(
            said.Where(word => word.Help.Contains($"{word.Name} is in Gforth", StringComparison.OrdinalIgnoreCase) && !headings[word.Name].StartsWith("Tied to the platform", StringComparison.Ordinal)).Select(word => word.Name).Order(StringComparer.OrdinalIgnoreCase),
            headings.Where(word => word.Value == "Gforth has them too:").Select(word => word.Key).Order(StringComparer.OrdinalIgnoreCase)
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task DefinesTheWordsOnItsListOfTheStandardsWords() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(DefinesTheWordsOnItsListOfTheStandardsWords));
        var names = Standard.Sets.SelectMany(set => set.Words).Distinct();

        await File.WriteAllLinesAsync(Path.Combine(workspace, "standard.fth"), names.Select(name => $"[UNDEFINED] {name} [IF] .( {name}) CR [THEN]"), cancellation);

        Assert.Equal(";code\nassembler\ncode\neditor\nforget\n", await Run(workspace, cancellation, "standard.fth"));
    }

    [Fact(Timeout = 30_000)]
    public async Task PrintsOneDocumentWithTheWordsOfEveryPlatformsBranch() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(PrintsOneDocumentWithTheWordsOfEveryPlatformsBranch));

        await File.WriteAllTextAsync(Path.Combine(workspace, "station.fth"), """
            REQUIRE turtle
            S" PLATFORM" ENVIRONMENT? DROP S" win-" STRING-PREFIX? [IF]
                : WIPE ( -- )  S" cls" SYSTEM DROP  CONSOLE-RESET ;
            [ELSE]
                : WIPE ( -- )  S" clear" SYSTEM DROP  TERMINAL-RESET ;
            [THEN]
            WIPE 100 FORWARD
            S" done" UPPER TYPE

            """,
            cancellation
        );

        var document = JsonNode.Parse(await Run(workspace, cancellation, "--portability", "station.fth", "--json"))!.AsObject();

        Assert.Equal(["format", "release", "files", "words", "complete", "diagnostics"], document.Select(member => member.Key));
        Assert.Equal(["station.fth"], document["files"]!.AsArray().Select(file => (string)file!));
        Assert.True((bool)document["complete"]!);
        Assert.Empty(document["diagnostics"]!.AsArray());
        Assert.Equal(
            [
                ("upper", "ians-forth", null, null, 8, 10),
                ("string-prefix?", "gforth", null, null, 2, 41),
                ("REQUIRE turtle", "package", "turtle", null, 1, 1),
                ("FORWARD", "package", "turtle", null, 7, 10),
                ("system", "platform", null, "the shell", 3, 28),
                ("system", "platform", null, "the shell", 5, 30),
                ("CONSOLE-RESET", "unknown", null, null, 3, 41),
                ("TERMINAL-RESET", "unknown", null, null, 5, 43),
            ],
            document["words"]!.AsArray().Select(word => ((string)word!["name"]!, (string)word["group"]!, (string?)word["package"], (string?)word["platform"], (int)word["line"]!, (int)word["column"]!))
        );
        Assert.Equal("system is tied to the platform through the shell, and isn't part of the Forth 2012 standard.", (string)document["words"]![4]!["message"]!);
    }

    private static async Task<string> Run(string folder, CancellationToken cancellation, params string[] arguments) {
        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), arguments) {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        Assert.Equal("", await errors);
        Assert.Equal(0, forth.ExitCode);

        return (await output).ReplaceLineEndings("\n");
    }
}
