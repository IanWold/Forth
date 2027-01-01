using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class FindingTests {
    [GeneratedRegex(@"\\([\\`*_\[\]<>#|~&])")]
    private static partial Regex Escaped();

    [GeneratedRegex(@"\[`(?<name>[^`]+)`\]\(reference-[\w-]+\.md\)")]
    private static partial Regex SiteLink();

    [GeneratedRegex(@"^## `(?<name>[^ `]+)[^\n]*`\n\n(?<from>[^\n]*)$", RegexOptions.Multiline)]
    private static partial Regex Origin();

    private static readonly string Program = Path.Combine(AppContext.BaseDirectory, "ians-forth");

    [Fact(Timeout = 60_000)]
    public async Task ExplainsAWordAlikeEverywhere() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ExplainsAWordAlikeEverywhere));
        string[] names = ["DUP", "S\"", ">R", "KEY", "SLURP-FILE", "JSON-NULL", "XEMIT", "FMEAN"];
        var lines = (string[])["ALSO JSON", ": SAMPLE", .. names.Select(name => name == "S\"" ? "  S\" rain\" 2DROP" : $"  {name}"), ";"];

        await File.WriteAllLinesAsync(Path.Combine(workspace, "sample.fth"), lines, cancellation);
        await using var server = await LanguageClient.Start(workspace, cancellation);
        await server.Open("sample.fth");

        foreach (var name in names) {
            var record = Record(await Run(workspace, ["--json", "--help", name], cancellation));
            var help = (string)record["help"]!;
            var hover = (string)(await server.Ask("textDocument/hover", "sample.fth", Array.IndexOf(lines, lines.First(line => line.StartsWith($"  {name}", StringComparison.Ordinal))), 2))!["contents"]!["value"]!;

            Assert.Equal(name.ToLowerInvariant(), (string)record["name"]!);
            Assert.StartsWith($"{name.ToLowerInvariant()} (", help, StringComparison.Ordinal);
            Assert.Equal((0, help + "\n", ""), await Run(workspace, ["--help", name], cancellation));
            Assert.Equal((0, help + "\n", ""), await Run(workspace, ["-e", $"HELP {name}"], cancellation));
            Assert.Equal(
                $"```forth\n{record["name"]} {record["effect"]}\n```\n\n{help.Split('\n', 2)[1].Trim('\n')}\n\n[{record["set"]} reference]({record["reference"]})\n",
                string.Join('\n', hover.Split('\n').Select(line => line.StartsWith("    ", StringComparison.Ordinal) ? line : Escaped().Replace(line, "$1")))
            );
        }

        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task DescribesWhereEachWordComesFrom() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(DescribesWhereEachWordComesFrom));
        var dup = Record(await Run(workspace, ["--json", "--help", "dup"], cancellation));
        var forward = Record(await Run(workspace, ["--help", "FORWARD", "--json"], cancellation));
        var turtle = await File.ReadAllLinesAsync(Path.Combine(Suite.Root, "Packages/turtle/turtle.fth"), cancellation);

        Assert.Equal(
            """{"name":"dup","wordList":"forth","set":"Stack","layer":"core-language","origin":"standard","package":null,"effect":"( x -- x x )","checked":"contract","immediate":false,"compileOnly":false,"lifetime":null,"waits":false,""",
            dup.ToJsonString()[..dup.ToJsonString().IndexOf("\"help\"", StringComparison.Ordinal)]
        );
        Assert.Equal(["5 DUP .S  \\ <2> 5 5"], dup["examples"]!.AsArray().Select(example => (string)example!).Take(1));
        Assert.Contains("?DUP", dup["seeAlso"]!.AsArray().Select(name => (string)name!));
        Assert.Equal("https://ian.wold.guru/Forth/reference.html#dup", (string)dup["reference"]!);
        Assert.Null(dup["file"]);

        Assert.Equal(("turtle", "turtle", "official-package", "ians-forth", "agreed"), ((string)forward["wordList"]!, (string)forward["package"]!, (string)forward["layer"]!, (string)forward["origin"]!, (string)forward["checked"]!));
        Assert.Equal(("turtle/turtle.fth", Array.FindIndex(turtle, line => line.StartsWith(": FORWARD ", StringComparison.Ordinal)) + 1), ((string)forward["file"]!, (int)forward["line"]!));
        Assert.EndsWith("FORWARD is in the turtle package, so require turtle first.\n\nSee also: BACK, RIGHT, LEFT, PEN-UP, DRAW, TURTLE", (string)forward["help"]!);

        var xemit = Record(await Run(workspace, ["--json", "--help", "XEMIT"], cancellation));
        var jsonNull = Record(await Run(workspace, ["--json", "--help", "JSON-NULL"], cancellation));

        Assert.Equal(("standard", "Output"), ((string)xemit["origin"]!, (string)xemit["set"]!));
        Assert.Equal("ians-forth", (string)Record(await Run(workspace, ["--json", "--help", "FIND-NAME"], cancellation))["origin"]!);
        Assert.Equal(("json", "standard-library"), ((string)jsonNull["wordList"]!, (string)jsonNull["layer"]!));
    }

    [Fact(Timeout = 30_000)]
    public async Task SaysHowEachWordCompilesWaitsAndLeavesThings() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(SaysHowEachWordCompilesWaitsAndLeavesThings));
        var condition = Record(await Run(workspace, ["--json", "--help", "IF"], cancellation));
        var allocate = Record(await Run(workspace, ["--json", "--help", "ALLOCATE"], cancellation));
        var key = Record(await Run(workspace, ["--json", "--help", "KEY"], cancellation));
        var forward = Record(await Run(workspace, ["--json", "--help", "FORWARD"], cancellation));

        Assert.Equal((true, true, false), ((bool)condition["immediate"]!, (bool)condition["compileOnly"]!, (bool)condition["waits"]!));
        Assert.Null(condition["lifetime"]);
        Assert.Equal("""{"kind":"caller","release":"free"}""", allocate["lifetime"]!.ToJsonString());
        Assert.Equal((false, false, true), ((bool)key["immediate"]!, (bool)key["compileOnly"]!, (bool)key["waits"]!));
        Assert.All(["immediate", "compileOnly", "lifetime", "waits"], name => Assert.Null(forward[name]));

        (string Name, string Kind)[] others = [("$@", "owner"), (">HEX", "short-lived"), ("S\"", "literal"), ("/STRING", "view"), ("ALLOCATE-EXECUTE", "lent"), ("FREE-LATER", "registered"), ("ARG", "permanent")];

        foreach (var (name, kind) in others) {
            Assert.Equal($$"""{"kind":"{{kind}}","release":null}""", Record(await Run(workspace, ["--json", "--help", name], cancellation))["lifetime"]!.ToJsonString());
        }
    }

    [Fact(Timeout = 120_000)]
    public async Task SaysWhereEveryEntryComesFrom() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(SaysWhereEveryEntryComesFrom));
        var sets = JsonNode.Parse((await Run(workspace, ["--json", "--words"], cancellation)).Output)!["sets"]!.AsArray();
        Dictionary<string, string> origins = [];

        foreach (var set in sets) {
            var (status, page, errors) = await Run(workspace, ["--words", (string)set!["name"]!, "--markdown"], cancellation);

            Assert.Equal((0, ""), (status, errors));

            foreach (Match entry in Origin().Matches(page)) {
                origins[entry.Groups["name"].Value] = entry.Groups["from"].Value;
            }
        }

        Assert.Equal(sets.Sum(set => (int)set!["count"]!), origins.Count);
        Assert.All(origins.Values, from => Assert.Matches(@"^From (?:the [\w -]+ word set of the Forth 2012 standard|Ian's Forth|the \w+ package, so `require \w+`(?: and `also \w+`)? first)\.$", from));
        Assert.Equal(
            [
                "From the Core word set of the Forth 2012 standard.",
                "From the Core word set of the Forth 2012 standard.",
                "From the Core extensions word set of the Forth 2012 standard.",
                "From the File-Access word set of the Forth 2012 standard.",
                "From Ian's Forth.",
                "From Ian's Forth.",
                "From the net package, so `require net` and `also net` first.",
                "From the turtle package, so `require turtle` first.",
            ],
            ((string[])["dup", "s\"", "nip", "read-line", "each-line", "find-name", "HTTP-GET", "FORWARD"]).Select(name => origins[name])
        );
    }

    [Theory(Timeout = 30_000)]
    [InlineData(0, "--json", "--version")]
    [InlineData(0, "--version", "--json")]
    [InlineData(0, "--json", "--help")]
    [InlineData(0, "--json", "--help", "S\"")]
    [InlineData(1, "--json", "--help", "NUMBER")]
    [InlineData(0, "--json", "--search", "read", "a", "line")]
    [InlineData(1, "--json", "--search", "qqzzx")]
    [InlineData(2, "--json", "--search")]
    [InlineData(0, "--json", "--words")]
    [InlineData(0, "--words", "file systems", "--json")]
    [InlineData(1, "--json", "--words", "nothing")]
    [InlineData(2, "--json")]
    [InlineData(1, "--json", "--test", "weather.fth")]
    [InlineData(2, "--json", "--test")]
    [InlineData(0, "--json", "-e", "1 .")]
    [InlineData(1, "--json", "-e", "1 0 /")]
    [InlineData(2, "--json", "-e")]
    [InlineData(2, "--json", "--verison")]
    [InlineData(2, "--json", "--debug", "weather.fth")]
    [InlineData(1, "--check", "weather.fth", "--json")]
    [InlineData(2, "--json", "--portability")]
    [InlineData(1, "--portability", "weather.fth", "--json")]
    [InlineData(2, "--check", "--json")]
    public async Task PrintsOneDocument(int status, params string[] arguments) {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(PrintsOneDocument));
        var (exit, output, errors) = await Run(workspace, arguments, cancellation);
        var document = JsonNode.Parse(output)!.AsObject();
        var version = (await Run(workspace, ["--version"], cancellation)).Output.Trim();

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
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(SuggestsNamesForAnUnknownOne));
        var number = JsonNode.Parse((await Run(workspace, ["--json", "--help", "NUMBER"], cancellation)).Output)!;
        var search = JsonNode.Parse((await Run(workspace, ["--json", "--search", "NEEDS"], cancellation)).Output)!;
        var set = JsonNode.Parse((await Run(workspace, ["--json", "--words", "randm numbers"], cancellation)).Output)!;

        Assert.Empty(number["words"]!.AsArray());
        Assert.Equal([">number"], number["suggestions"]!.AsArray().Select(word => (string)word!["name"]!));
        Assert.Equal("""[{"code":-13,"severity":"error","file":null,"line":null,"column":null,"message":"Unable to recognize NUMBER.","trace":[]}]""", number["diagnostics"]!.ToJsonString());

        Assert.Equal(("NEEDS", "require"), ((string)search["query"]!, (string)search["words"]![0]!["name"]!));
        Assert.True((int)search["total"]! > search["words"]!.AsArray().Count);
        Assert.Equal(20, search["words"]!.AsArray().Count);

        Assert.Null(set["set"]);
        Assert.Equal(["Random numbers"], set["suggestions"]!.AsArray().Select(found => (string)found!["name"]!));
        Assert.Equal("Unable to recognize the word set randm numbers.", (string)set["diagnostics"]![0]!["message"]!);
    }

    [Fact(Timeout = 30_000)]
    public async Task ListsTheSetsInTheirLayers() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ListsTheSetsInTheirLayers));
        var sets = JsonNode.Parse((await Run(workspace, ["--json", "--words"], cancellation)).Output)!["sets"]!.AsArray();
        var (status, text, errors) = await Run(workspace, ["--words"], cancellation);
        var design = await File.ReadAllTextAsync(Path.Combine(Suite.Root, "Docs/Design.md"), cancellation);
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

            Assert.True(MyRegex.IsMatch(rest), $"Design.md's Layers section lists more in {layer}: {rest}");
        }

        Lists("**core language**", ": ", "core-language");
        Lists("Its sets are ", "Its sets are ", "standard-library");
        Lists("**official packages**", "such as ", "official-package");

        Assert.Equal((0, ""), (status, errors));
        Assert.Equal(["Core language", "Standard library", "Packages that come with Ian's Forth, which need require"], text.Split('\n').Where(line => line.Length > 0 && !line.StartsWith(' ')));

        foreach (var set in sets) {
            var label = (string?)set!["package"] is { } package ? $"{set["name"]} ({package})" : (string)set["name"]!;

            Assert.Matches($@"^    {Regex.Escape(label)}  +{(int)set["count"]!} words$", text.Split('\n').Single(line => line.StartsWith($"    {label}  ", StringComparison.Ordinal)));
        }

        var random = JsonNode.Parse((await Run(workspace, ["--json", "--words", "RANDOM NUMBERS"], cancellation)).Output)!;

        Assert.Equal(
            random["words"]!.AsArray().Select(word => $"{word!["name"]} {word["effect"]}"),
            (await Run(workspace, ["--words", "random-numbers"], cancellation)).Output.TrimEnd('\n').Split('\n')
        );
    }

    [Fact(Timeout = 30_000)]
    public async Task UsageListsTheOptionsItsDocumentDoes() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(UsageListsTheOptionsItsDocumentDoes));
        var options = JsonNode.Parse((await Run(workspace, ["--json", "--help"], cancellation)).Output)!["options"]!.AsArray();
        var usage = (await Run(workspace, ["--help"], cancellation)).Output.TrimEnd('\n').Split('\n');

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

            : STEADY ( n -- )  DUP ;
            : SETTLED ( x*i i -- )  0 ?DO  DROP  LOOP ;
            : CALM  0 ;

            """,
            cancellation
        );
        Git(repository, "init", "-q");
        Git(repository, "add", "-A");
        Git(repository, "commit", "-q", "-m", "v1.0.0");
        Git(repository, "tag", "v1.0.0");

        const string Unread = "project.fth asks for gauges v1.0.0 from ../repos/gauges, but project.lock doesn't have it, so run ians-forth --get.";
        var unfetched = await Run(station, ["--words"], cancellation);

        Assert.Equal((0, ""), (unfetched.Status, unfetched.Errors));
        Assert.Matches($@"\nPackages in this project\n    gauges +{Regex.Escape(Unread)}\n$", unfetched.Output);
        Assert.Equal((1, "", $"Warning: the gauges package's words weren't read, since {Unread[0..1].ToLowerInvariant()}{Unread[1..]}\nUnable to recognize RAINFALL.\nTry ians-forth --search 'RAINFALL', which looks through the help as well as the names.\n"), await Run(station, ["--help", "RAINFALL"], cancellation));
        Assert.Equal((1, "", $"{Unread}\n"), await Run(station, ["--words", "gauges"], cancellation));

        Assert.Equal(0, (await Run(station, ["--get"], cancellation)).Status);

        var rainfall = Record(await Run(station, ["--json", "--help", "rainfall"], cancellation));
        var readings = Record(await Run(station, ["--json", "--help", "READINGS"], cancellation));

        Assert.Equal((0, "RAINFALL ( mm -- in )\n\nTurns millimetres of rain into inches.\n\nRAINFALL is in the gauges package, so require gauges first.\n", ""), await Run(station, ["--help", "RAINFALL"], cancellation));
        Assert.Equal(("gauges", "package", "package", "agreed", "packages/gauges/gauges.fth", 1), ((string)rainfall["wordList"]!, (string)rainfall["layer"]!, (string)rainfall["origin"]!, (string)rainfall["checked"]!, (string)rainfall["file"]!, (int)rainfall["line"]!));
        Assert.Null(rainfall["reference"]);
        Assert.Equal((null, "skipped", 6), ((string?)readings["effect"], (string)readings["checked"]!, (int)readings["line"]!));
        Assert.Equal((0, "RAINFALL ( mm -- in )\nGUST ( n1 n2 -- n3 )\nREADINGS\nSTEADY ( n -- )\nSETTLED ( x*i i -- )\nCALM\n", ""), await Run(station, ["--words", "gauges"], cancellation));
        Assert.Equal(
            [("RAINFALL", "agreed"), ("GUST", "agreed"), ("READINGS", "skipped"), ("STEADY", "disagreed"), ("SETTLED", "unchecked"), ("CALM", "uncommented")],
            JsonNode.Parse((await Run(station, ["--json", "--words", "gauges"], cancellation)).Output)!["words"]!.AsArray().Select(word => ((string)word!["name"]!, (string)word["checked"]!))
        );
        Assert.StartsWith("RAINFALL ( mm -- in )  Turns millimetres of rain into inches. (in the gauges package)\n", (await Run(station, ["--search", "rain"], cancellation)).Output);
        Assert.Equal((1, "", "Unable to recognize GUSTS.\nDid you mean GUST (in the gauges package)?\n"), await Run(station, ["--help", "GUSTS"], cancellation));
        Assert.Equal((1, "", "Unable to recognize RAINFALL.\nTry ians-forth --search 'RAINFALL', which looks through the help as well as the names.\n"), await Run(workspace, ["--help", "RAINFALL"], cancellation));
    }

    [Fact(Timeout = 60_000)]
    public async Task ReadsAProjectsPackagesWithoutRunningThem() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ReadsAProjectsPackagesWithoutRunningThem));
        var station = Path.Combine(workspace, "station");
        var repository = Path.Combine(workspace, "repos", "gauges");
        string[] marks = [Path.Combine(station, "ran.txt"), Path.Combine(station, "packages", "gauges", "ran.txt")];

        Directory.CreateDirectory(station);
        Directory.CreateDirectory(repository);
        await File.WriteAllTextAsync(Path.Combine(station, "project.fth"), "DEPENDS gauges ../repos/gauges v1.0.0\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(station, "uses.fth"), "REQUIRE gauges\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(repository, "project.fth"), "", cancellation);
        await File.WriteAllTextAsync(
            Path.Combine(repository, "gauges.fth"),
            """
            : MARK-RAN ( -- )  S" ran.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW ;
            MARK-RAN
            S" echo ran > ran.txt" SYSTEM

            : RAINFALL ( mm -- in )  10 * 254 / ;
            \G Turns millimetres of rain into inches.

            """,
            cancellation
        );
        Git(repository, "init", "-q");
        Git(repository, "add", "-A");
        Git(repository, "commit", "-q", "-m", "v1.0.0");
        Git(repository, "tag", "v1.0.0");

        Assert.Equal(0, (await Run(station, ["--get"], cancellation)).Status);
        Assert.Equal((0, "RAINFALL ( mm -- in )\n\nTurns millimetres of rain into inches.\n\nRAINFALL is in the gauges package, so require gauges first.\n", ""), await Run(station, ["--help", "RAINFALL"], cancellation));
        Assert.Equal((0, "MARK-RAN ( -- )\nRAINFALL ( mm -- in )\n", ""), await Run(station, ["--words", "gauges"], cancellation));
        Assert.StartsWith("RAINFALL ( mm -- in )  Turns millimetres of rain into inches. (in the gauges package)\n", (await Run(station, ["--search", "rain"], cancellation)).Output);
        Assert.Equal(5, (int)Record(await Run(station, ["--json", "--help", "RAINFALL"], cancellation))["line"]!);
        Assert.All(marks, mark => Assert.False(File.Exists(mark), mark));

        Assert.Equal(0, (await Run(station, ["uses.fth"], cancellation)).Status);
        Assert.True(File.Exists(marks[0]));
    }

    [Fact(Timeout = 60_000)]
    public async Task WritesAPackagesReferenceAsMarkdown() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(WritesAPackagesReferenceAsMarkdown));
        var station = Path.Combine(workspace, "station");
        var repository = Path.Combine(workspace, "repos", "tides");

        Directory.CreateDirectory(station);
        Directory.CreateDirectory(repository);
        await File.WriteAllTextAsync(Path.Combine(station, "project.fth"), "DEPENDS tides ../repos/tides v1.0.0\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(repository, "project.fth"), "MAIN tides.fth\n", cancellation);
        await File.WriteAllTextAsync(
            Path.Combine(repository, "tides.fth"),
            """
            \ Tides: high and low water in a harbour.
            \ Exports: LUNAR-DAY TIDES-A-DAY HIGH-WATER TIDAL-RANGE NEXT-HIGH

            PACKAGE TIDES-HELPERS

            : HALF-DAY ( -- minutes )  745 ;

            PUBLIC

            VARIABLE LUNAR-DAY

            2 CONSTANT TIDES-A-DAY ( -- n )
            \G The number of high tides in a lunar day.

            VARIABLE HIGH-WATER ( -- a-addr )
            \G Holds the height of the last high water, in centimetres.

            : TIDAL-RANGE ( high low -- cm )  - ;
            \G Leaves the range of a tide in centimetres, the height of high water less the height of low water.
            \G
            \G     420 60 TIDAL-RANGE .  \ 360
            \G
            \G See also: NEXT-HIGH, HALF-DAY, ABS

            : NEXT-HIGH ( minutes1 -- minutes2 )  HALF-DAY + ;
            \G Leaves the time of the next high water, in minutes after midnight, from the time of the last one.
            \G A time of 1440 or more is on the next day.
            \G
            \G See also: TIDAL-RANGE, FORWARD

            END-PACKAGE

            """,
            cancellation
        );
        Git(repository, "init", "-q");
        Git(repository, "add", "-A");
        Git(repository, "commit", "-q", "-m", "v1.0.0");
        Git(repository, "tag", "v1.0.0");

        const string Page = """
            # tides

            These are the words in the tides package for Ian's Forth, with the help that `ians-forth --help` prints for each one.

            A program whose project.fth depends on the package types `require tides` before using them.

            ## `LUNAR-DAY`

            From the tides package, so `require tides` first.

            ## `TIDES-A-DAY ( -- n )`

            From the tides package, so `require tides` first.

            The number of high tides in a lunar day.

            ## `HIGH-WATER ( -- a-addr )`

            From the tides package, so `require tides` first.

            Holds the height of the last high water, in centimetres.

            ## `TIDAL-RANGE ( high low -- cm )`

            From the tides package, so `require tides` first.

            Leaves the range of a tide in centimetres, the height of high water less the height of low water.

            ```forth
            420 60 TIDAL-RANGE .  \ 360
            ```

            See also: `NEXT-HIGH`, `HALF-DAY`, [`ABS`](https://ian.wold.guru/Forth/reference.html#abs)

            ## `NEXT-HIGH ( minutes1 -- minutes2 )`

            From the tides package, so `require tides` first.

            Leaves the time of the next high water, in minutes after midnight, from the time of the last one.
            A time of 1440 or more is on the next day.

            See also: `TIDAL-RANGE`, [`FORWARD`](https://ian.wold.guru/Forth/reference.html#FORWARD)

            """;

        Assert.Equal((0, Page, ""), await Run(repository, ["--words", "tides", "--markdown"], cancellation));
        Assert.Equal((0, "LUNAR-DAY\nTIDES-A-DAY ( -- n )\nHIGH-WATER ( -- a-addr )\nTIDAL-RANGE ( high low -- cm )\nNEXT-HIGH ( minutes1 -- minutes2 )\n", ""), await Run(repository, ["--words", "TIDES"], cancellation));
        Assert.DoesNotContain("tides", (await Run(repository, ["--words"], cancellation)).Output, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, (await Run(repository, ["--help", "TIDAL-RANGE"], cancellation)).Status);

        var entry = Page[Page.IndexOf("## `TIDAL-RANGE", StringComparison.Ordinal)..Page.IndexOf("See also: `NEXT-HIGH`", StringComparison.Ordinal)];

        Assert.Equal(0, (await Run(station, ["--get"], cancellation)).Status);
        Assert.Equal((0, Page, ""), await Run(station, ["--markdown", "--words", "tides"], cancellation));
        Assert.Equal(
            (0, $"{entry}See also: `NEXT-HIGH`, `HALF-DAY`, [`ABS`](https://ian.wold.guru/Forth/reference.html#abs)\n", ""),
            await Run(station, ["--help", "TIDAL-RANGE", "--markdown"], cancellation)
        );

        Assert.Equal((1, "", "Unable to recognize the word set lunar.\nians-forth --words lists the word sets.\n"), await Run(repository, ["--words", "lunar", "--markdown"], cancellation));
        Assert.Equal((2, "", "--markdown works with --help WORD and --words SET.\n"), await Run(repository, ["--search", "tide", "--markdown"], cancellation));
        Assert.Equal((2, "", "--markdown works with --help WORD and --words SET.\n"), await Run(repository, ["--words", "--markdown"], cancellation));
        Assert.Equal((2, "", "Use --json or --markdown, not both.\n"), await Run(repository, ["--json", "--words", "tides", "--markdown"], cancellation));
    }

    [Fact(Timeout = 120_000)]
    public async Task WritesTheSitesReferencePagesAsMarkdown() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(WritesTheSitesReferencePagesAsMarkdown));
        var builder = await File.ReadAllTextAsync(Path.Combine(Suite.Root, "BuildWebsite.cs"), cancellation);
        const string Project = "#:project ./Forth/Forth.csproj";

        Assert.Contains(Project, builder, StringComparison.Ordinal);

        foreach (var file in Directory.GetFiles(Path.Combine(Suite.Root, "Docs"), "*", SearchOption.AllDirectories)) {
            var copy = Path.Combine(workspace, Path.GetRelativePath(Suite.Root, file));

            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        Directory.CreateDirectory(Path.Combine(workspace, "Forth"));
        File.Copy(Path.Combine(Suite.Root, "Forth", "icon.ico"), Path.Combine(workspace, "Forth", "icon.ico"));
        await File.WriteAllTextAsync(Path.Combine(workspace, "BuildWebsite.cs"), builder.Replace(Project, $"#:project {Path.Combine(Suite.Root, "Forth", "Forth.csproj")}"), cancellation);

        var start = new ProcessStartInfo("dotnet", ["run", "BuildWebsite.cs"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.Environment["DOTNET_NOLOGO"] = "1";

        using var site = Process.Start(start)!;
        var built = site.StandardOutput.ReadToEndAsync(cancellation);
        var failed = site.StandardError.ReadToEndAsync(cancellation);

        await site.WaitForExitAsync(cancellation);
        Assert.True(site.ExitCode == 0, await built + await failed);

        var pages = Directory.GetFiles(Path.Combine(workspace, "WebsiteOutput"), "reference-*.md");
        var sets = JsonNode.Parse((await Run(workspace, ["--json", "--words"], cancellation)).Output)!["sets"]!.AsArray();

        Assert.Equal(sets.Count, pages.Length);

        foreach (var page in pages) {
            var text = await File.ReadAllTextAsync(page, cancellation);
            var linked = SiteLink().Replace(text, link => $"[`{link.Groups["name"].Value}`](https://ian.wold.guru/Forth/reference.html#{Uri.EscapeDataString(Words.TryGetBuiltIn(link.Groups["name"].Value, out var word, out _) ? word.Name : link.Groups["name"].Value)})");

            Assert.Equal((0, linked, ""), await Run(workspace, ["--words", text.Split('\n', 2)[0]["# ".Length..], "--markdown"], cancellation));
        }
    }

    private static JsonNode Record((int Status, string Output, string Errors) run) {
        Assert.Equal((0, ""), (run.Status, run.Errors));

        return JsonNode.Parse(run.Output)!["words"]!.AsArray().Single()!;
    }

    private static async Task<(int Status, string Output, string Errors)> Run(string folder, string[] arguments, CancellationToken cancellation) {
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

    [GeneratedRegex(@"^(, | and )*\.$")]
    private static partial Regex MyRegex { get; }
}
