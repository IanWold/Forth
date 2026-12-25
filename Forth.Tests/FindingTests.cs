using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class FindingTests {
    [GeneratedRegex(@"\\([\\`*_\[\]<>#|~&])")]
    private static partial Regex Escaped();

    private static readonly string Program = Path.Combine(AppContext.BaseDirectory, "ians-forth");

    [Fact(Timeout = 60_000)]
    public async Task ExplainsAWordAlikeEverywhere() {
        var workspace = Suite.CreateWorkspace(nameof(ExplainsAWordAlikeEverywhere));
        string[] names = ["DUP", "S\"", ">R", "KEY", "SLURP-FILE", "JSON-NULL", "SQRT", "FMEAN"];
        var lines = (string[])["ALSO JSON", ": SAMPLE", .. names.Select(name => name == "S\"" ? "  S\" rain\" 2DROP" : $"  {name}"), ";"];

        await File.WriteAllLinesAsync(Path.Combine(workspace, "sample.fth"), lines, TestContext.Current.CancellationToken);
        await using var server = await LanguageClient.Start(workspace, TestContext.Current.CancellationToken);
        await server.Open("sample.fth");

        foreach (var name in names) {
            var record = Record(await Run(workspace, "--json", "--help", name));
            var help = (string)record["help"]!;
            var hover = (string)(await server.Ask("textDocument/hover", "sample.fth", Array.IndexOf(lines, lines.First(line => line.StartsWith($"  {name}", StringComparison.Ordinal))), 2))!["contents"]!["value"]!;

            Assert.Equal((0, help + "\n", ""), await Run(workspace, "--help", name));
            Assert.Equal((0, help + "\n", ""), await Run(workspace, "-e", $"HELP {name}"));
            Assert.Equal(
                $"```forth\n{record["name"]} {record["effect"]}\n```\n\n{help.Split('\n', 2)[1].Trim('\n')}\n\n[{record["set"]} reference]({record["reference"]})\n",
                string.Join('\n', hover.Split('\n').Select(line => line.StartsWith("    ", StringComparison.Ordinal) ? line : Escaped().Replace(line, "$1")))
            );
        }

        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task DescribesWhereEachWordComesFrom() {
        var workspace = Suite.CreateWorkspace(nameof(DescribesWhereEachWordComesFrom));
        var dup = Record(await Run(workspace, "--json", "--help", "dup"));
        var forward = Record(await Run(workspace, "--help", "FORWARD", "--json"));
        var turtle = await File.ReadAllLinesAsync(Path.Combine(Suite.Root, "Packages/turtle/turtle.fth"), TestContext.Current.CancellationToken);

        Assert.Equal(
            """{"name":"DUP","wordList":"FORTH","set":"Stack","layer":"core-language","origin":"standard","package":null,"effect":"( x -- x x )","checked":"contract",""",
            dup.ToJsonString()[..dup.ToJsonString().IndexOf("\"help\"", StringComparison.Ordinal)]
        );
        Assert.Equal(["5 DUP .S  \\ <2> 5 5"], dup["examples"]!.AsArray().Select(example => (string)example!).Take(1));
        Assert.Contains("?DUP", dup["seeAlso"]!.AsArray().Select(name => (string)name!));
        Assert.Equal("https://ian.wold.guru/Forth/reference-stack.html#DUP", (string)dup["reference"]!);
        Assert.Null(dup["file"]);

        Assert.Equal(("turtle", "turtle", "official-package", "ians-forth", "agreed"), ((string)forward["wordList"]!, (string)forward["package"]!, (string)forward["layer"]!, (string)forward["origin"]!, (string)forward["checked"]!));
        Assert.Equal(("turtle/turtle.fth", Array.FindIndex(turtle, line => line.StartsWith(": FORWARD ", StringComparison.Ordinal)) + 1), ((string)forward["file"]!, (int)forward["line"]!));
        Assert.EndsWith("FORWARD is in the turtle package, so REQUIRE turtle first.\n\nSee also: BACK, RIGHT, LEFT, PEN-UP, DRAW, TURTLE", (string)forward["help"]!);

        var sqrt = Record(await Run(workspace, "--json", "--help", "SQRT"));
        var jsonNull = Record(await Run(workspace, "--json", "--help", "JSON-NULL"));

        Assert.Equal(("ians-forth", "Floating point"), ((string)sqrt["origin"]!, (string)sqrt["set"]!));
        Assert.Equal(("JSON", "standard-library"), ((string)jsonNull["wordList"]!, (string)jsonNull["layer"]!));
    }

    [Theory(Timeout = 30_000)]
    [InlineData(0, "--json", "--version")]
    [InlineData(0, "--version", "--json")]
    [InlineData(0, "--json", "--help")]
    [InlineData(0, "--json", "--help", "S\"")]
    [InlineData(1, "--json", "--help", "NUMBER")]
    [InlineData(0, "--json", "--search", "read", "a", "line")]
    [InlineData(1, "--json", "--search", "qqzzx")]
    [InlineData(1, "--json", "--search")]
    [InlineData(0, "--json", "--words")]
    [InlineData(0, "--words", "file systems", "--json")]
    [InlineData(1, "--json", "--words", "nothing")]
    [InlineData(1, "--json")]
    [InlineData(1, "--json", "--test", "weather.fth")]
    [InlineData(1, "--json", "-e", "1 .")]
    [InlineData(1, "--check", "weather.fth", "--json")]
    [InlineData(1, "--json", "--portability")]
    [InlineData(1, "--portability", "weather.fth", "--json")]
    public async Task PrintsOneDocument(int status, params string[] arguments) {
        var workspace = Suite.CreateWorkspace(nameof(PrintsOneDocument));
        var (exit, output, errors) = await Run(workspace, arguments);
        var document = JsonNode.Parse(output)!.AsObject();
        var version = (await Run(workspace, "--version")).Output.Trim();

        Assert.Equal((status, ""), (exit, errors));
        Assert.Single(output.TrimEnd('\n').Split('\n'));
        Assert.Equal(["format", "release"], document.Select(member => member.Key).Take(2));
        Assert.Equal(1, (int)document["format"]!);
        Assert.Equal(version == "Ian's Forth, built without a version" ? null : version["Ian's Forth ".Length..], (string?)document["release"]);
        Assert.Equal("diagnostics", document.Last().Key);
        Assert.Equal(status == 0, document["diagnostics"]!.AsArray().All(diagnostic => (string)diagnostic!["severity"]! != "error"));
    }

    [Fact(Timeout = 30_000)]
    public async Task SuggestsNamesForAnUnknownOne() {
        var workspace = Suite.CreateWorkspace(nameof(SuggestsNamesForAnUnknownOne));
        var number = JsonNode.Parse((await Run(workspace, "--json", "--help", "NUMBER")).Output)!;
        var search = JsonNode.Parse((await Run(workspace, "--json", "--search", "STR=")).Output)!;
        var set = JsonNode.Parse((await Run(workspace, "--json", "--words", "randm numbers")).Output)!;

        Assert.Empty(number["words"]!.AsArray());
        Assert.Equal([">NUMBER"], number["suggestions"]!.AsArray().Select(word => (string)word!["name"]!));
        Assert.Equal("""[{"code":-13,"severity":"error","message":"Unable to recognize NUMBER."}]""", number["diagnostics"]!.ToJsonString());

        Assert.Equal(("STR=", "COMPARE"), ((string)search["query"]!, (string)search["words"]![0]!["name"]!));
        Assert.True((int)search["total"]! > search["words"]!.AsArray().Count);
        Assert.Equal(20, search["words"]!.AsArray().Count);

        Assert.Null(set["set"]);
        Assert.Equal(["Random numbers"], set["suggestions"]!.AsArray().Select(found => (string)found!["name"]!));
        Assert.Equal("Unable to recognize the word set randm numbers.", (string)set["diagnostics"]![0]!["message"]!);
    }

    [Fact(Timeout = 30_000)]
    public async Task ListsTheSetsInTheirLayers() {
        var workspace = Suite.CreateWorkspace(nameof(ListsTheSetsInTheirLayers));
        var sets = JsonNode.Parse((await Run(workspace, "--json", "--words")).Output)!["sets"]!.AsArray();
        var (status, text, errors) = await Run(workspace, "--words");
        var design = await File.ReadAllTextAsync(Path.Combine(Suite.Root, "Docs/Design.md"), TestContext.Current.CancellationToken);
        var start = design.IndexOf("\n## Layers\n", StringComparison.Ordinal);
        var section = design[start..design.IndexOf("\n## ", start + 1, StringComparison.Ordinal)].Split('\n');

        void Lists(string marker, string after, string layer) {
            var line = section.First(said => said.Contains(marker, StringComparison.Ordinal));
            var rest = line[(line.IndexOf(after, StringComparison.Ordinal) + after.Length)..];

            foreach (var name in sets.Where(set => (string)set!["layer"]! == layer).Select(set => (string)set!["name"]!).OrderByDescending(name => name.Length)) {
                var item = new Regex($@"(?<=^|, | and )(the )?{Regex.Escape(name)}(?=, | and |\.$)", RegexOptions.IgnoreCase);

                Assert.True(item.IsMatch(rest), $"Design.md's Layers section doesn't list {name} in {layer}.");
                rest = item.Replace(rest, "", 1);
            }

            Assert.True(Regex.IsMatch(rest, @"^(, | and )*\.$"), $"Design.md's Layers section lists more in {layer}: {rest}");
        }

        Lists("**core language**", ": ", "core-language");
        Lists("Its sets are ", "Its sets are ", "standard-library");
        Lists("**official packages**", "such as ", "official-package");

        Assert.Equal((0, ""), (status, errors));
        Assert.Equal(["Core language", "Standard library", "Packages that come with Ian's Forth, which need REQUIRE"], text.Split('\n').Where(line => line.Length > 0 && !line.StartsWith(' ')));

        foreach (var set in sets) {
            var label = (string?)set!["package"] is { } package ? $"{set["name"]} ({package})" : (string)set["name"]!;

            Assert.Matches($@"^    {Regex.Escape(label)}  +{(int)set["count"]!} words$", text.Split('\n').Single(line => line.StartsWith($"    {label}  ", StringComparison.Ordinal)));
        }

        var random = JsonNode.Parse((await Run(workspace, "--json", "--words", "RANDOM NUMBERS")).Output)!;

        Assert.Equal(
            random["words"]!.AsArray().Select(word => $"{word!["name"]} {word["effect"]}"),
            (await Run(workspace, "--words", "random-numbers")).Output.TrimEnd('\n').Split('\n')
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task UsageListsTheOptionsItsDocumentDoes() {
        var workspace = Suite.CreateWorkspace(nameof(UsageListsTheOptionsItsDocumentDoes));
        var options = JsonNode.Parse((await Run(workspace, "--json", "--help")).Output)!["options"]!.AsArray();
        var usage = (await Run(workspace, "--help")).Output.TrimEnd('\n').Split('\n');

        Assert.Equal("Usage:", usage[0]);
        Assert.Equal(
            options.Select(option => ((string)option!["usage"]!, (string)option["does"]!)),
            usage[1..].Select(line => Regex.Match(line, "^  (?<usage>.+?)  +(?<does>.+)$") is var match ? (match.Groups["usage"].Value, match.Groups["does"].Value) : default)
        );
        Assert.Contains(("ians-forth --search TEXT", "Find the words whose names or help match TEXT"), options.Select(option => ((string)option!["usage"]!, (string)option["does"]!)));
    }

    [Fact(Timeout = 60_000)]
    public async Task FindsTheWordsOfAProjectsPackages() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(FindsTheWordsOfAProjectsPackages));
        var station = Path.Combine(workspace, "station");
        var repository = Path.Combine(workspace, "repos", "gauges");

        Directory.CreateDirectory(station);
        Directory.CreateDirectory(repository);
        await File.WriteAllTextAsync(Path.Combine(station, "project.fth"), "DEPENDS gauges ../repos/gauges v1.0.0\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(repository, "project.fth"), "", cancellation);
        await File.WriteAllTextAsync(
            Path.Combine(repository, "gauges.fth"),
            """
            : RAINFALL ( mm -- in )  10 * 254 / ;
            \G Turns millimetres of rain into inches.

            : GUST ( n1 n2 -- n3 )  MAX ;

            VARIABLE READINGS

            """,
            cancellation
        );
        Git(repository, "init", "-q");
        Git(repository, "add", "-A");
        Git(repository, "commit", "-q", "-m", "v1.0.0");
        Git(repository, "tag", "v1.0.0");

        const string Unread = "project.fth asks for gauges v1.0.0 from ../repos/gauges, but project.lock doesn't have it, so run ians-forth --get.";
        var unfetched = await Run(station, "--words");

        Assert.Equal((0, ""), (unfetched.Status, unfetched.Errors));
        Assert.Matches($@"\nPackages in this project\n    gauges +{Regex.Escape(Unread)}\n$", unfetched.Output);
        Assert.Equal((1, "", $"Warning: the gauges package's words weren't read, since {Unread[0..1].ToLowerInvariant()}{Unread[1..]}\nUnable to recognize RAINFALL.\nTry ians-forth --search 'RAINFALL', which looks through the help as well as the names.\n"), await Run(station, "--help", "RAINFALL"));
        Assert.Equal((1, "", $"{Unread}\n"), await Run(station, "--words", "gauges"));

        Assert.Equal(0, (await Run(station, "--get")).Status);

        var rainfall = Record(await Run(station, "--json", "--help", "rainfall"));
        var readings = Record(await Run(station, "--json", "--help", "READINGS"));

        Assert.Equal((0, "RAINFALL ( mm -- in )\n\nTurns millimetres of rain into inches.\n\nRAINFALL is in the gauges package, so REQUIRE gauges first.\n", ""), await Run(station, "--help", "RAINFALL"));
        Assert.Equal(("gauges", "package", "package", "agreed", "packages/gauges/gauges.fth", 1), ((string)rainfall["wordList"]!, (string)rainfall["layer"]!, (string)rainfall["origin"]!, (string)rainfall["checked"]!, (string)rainfall["file"]!, (int)rainfall["line"]!));
        Assert.Null(rainfall["reference"]);
        Assert.Equal((null, "skipped", 6), ((string?)readings["effect"], (string)readings["checked"]!, (int)readings["line"]!));
        Assert.Equal((0, "RAINFALL ( mm -- in )\nGUST ( n1 n2 -- n3 )\nREADINGS\n", ""), await Run(station, "--words", "gauges"));
        Assert.StartsWith("RAINFALL ( mm -- in )  Turns millimetres of rain into inches. (in the gauges package)\n", (await Run(station, "--search", "rain")).Output);
        Assert.Equal((1, "", "Unable to recognize GUSTS.\nDid you mean GUST (in the gauges package)?\n"), await Run(station, "--help", "GUSTS"));
        Assert.Equal((1, "", "Unable to recognize RAINFALL.\nTry ians-forth --search 'RAINFALL', which looks through the help as well as the names.\n"), await Run(workspace, "--help", "RAINFALL"));
    }

    private static JsonNode Record((int Status, string Output, string Errors) run) {
        Assert.Equal((0, ""), (run.Status, run.Errors));

        return JsonNode.Parse(run.Output)!["words"]!.AsArray().Single()!;
    }

    private static async Task<(int Status, string Output, string Errors)> Run(string folder, params string[] arguments) {
        var cancellation = TestContext.Current.CancellationToken;
        var start = new ProcessStartInfo(Program) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments) {
            start.ArgumentList.Add(argument);
        }

        start.Environment["XDG_DATA_HOME"] = Path.Combine(folder, "home");

        using var forth = Process.Start(start)!;
        forth.StandardInput.Close();

        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        return (forth.ExitCode, await output, await errors);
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
}
