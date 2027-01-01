using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class LanguageServerTests {
    [GeneratedRegex(@"^\\ Check: (?<text>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Check();

    private static readonly string Programs = Path.Combine(Suite.Root, "Forth.Tests/Programs");

    private static readonly string Folder = Path.Combine(Programs, "corpus");

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder, "*.fth").Select(path => Path.GetFileName(path)).Order()];

    public static TheoryData<string> Layouts =>
        [.. ((string[])["corpus", "prompt"]).SelectMany(folder => Directory.GetFiles(Path.Combine(Programs, folder), "*.fth")).Select(path => Path.GetRelativePath(Programs, path)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task ReportsWhatCheckReports(string file) {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var text = await File.ReadAllTextAsync(Path.Combine(Folder, file), TestContext.Current.CancellationToken);
        var diagnostics = await server.Open(file);

        Assert.Equal(
            Check().Matches(text).Select(line => line.Groups["text"].Value),
            diagnostics.Select(diagnostic => {
                var start = diagnostic!["range"]!["start"]!;
                var kind = (int)diagnostic["severity"]! switch {
                    1 => "error",
                    2 => "warning",
                    _ => "note",
                };

                return $"{file}:{(int)start["line"]! + 1}:{(int)start["character"]! + 1}: {kind}: {diagnostic["message"]} [{diagnostic["code"]}]";
            })
        );
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task FindsTheDefinitionsInAFile() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);

        await server.Open("defining-words.fth");

        var symbols = (await server.Ask("textDocument/documentSymbol", "defining-words.fth"))!.AsArray();

        Assert.Equal(
            [
                "SENSOR", "RECORD", "ENUM", "BUILT", "LIMITS", "ALIAS", "INLINE-CONSTANT", "FROZEN?",
                "READING", "READING>TIME", "READING>VALUE", "READING>FLAGS", "LATEST-READING",
                "CONVERT", "INTERVAL", "GAIN", "HISTORY", "MINUTES",
                "DESCRIBE", "SAMPLE", "INSTRUMENT", "ANEMOMETER", "DESCRIBE", "SAMPLE", "RAIN-GAUGE", "DESCRIBE", "SAMPLE", "SUMMARY",
            ],
            symbols.Select(symbol => (string)symbol!["name"]!)
        );
        Assert.Equal(23, (int)symbols[8]!["kind"]!);
        Assert.Equal(8, (int)symbols[9]!["kind"]!);
        Assert.Equal(11, (int)symbols[20]!["kind"]!);
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task HoversWithHelpAndStackComments() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);

        await server.Open("scratch.fth", """
            \ Turns millimetres of rain into inches,
            \ rounding down.
            : INCHES ( mm -- in )  10 * 254 / ;
            INCHES DUP

            """);

        var program = (string)(await server.Ask("textDocument/hover", "scratch.fth", 3, 2))!["contents"]!["value"]!;
        var builtIn = (string)(await server.Ask("textDocument/hover", "scratch.fth", 3, 8))!["contents"]!["value"]!;

        Assert.StartsWith("```forth\n: INCHES ( mm -- in )\n```\n\nTurns millimetres of rain into inches,\nrounding down.\n\nIts stack comment agrees with its code.\n", program);
        Assert.StartsWith("```forth\ndup ( x -- x x )\n```\n\nCopies the top item on the stack.\n", builtIn);
        Assert.Contains("(https://ian.wold.guru/Forth/reference.html#dup)", builtIn);
        Assert.Null(await server.Ask("textDocument/hover", "scratch.fth", 4, 0));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task ShowsEveryStackGroup() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);

        await server.Open("scratch.fth", """
            : SCALE ( n1 -- n2 ) ( F: r1 -- r2 )  2* FDUP F+ ;
            \G Doubles a reading and its float.
            : OFFSET ( F: r1 -- r2 ) ( n -- )  DROP 1E F+ ;
            : STASH ( n -- n ) ( R: -- )  DUP >R DROP R> ;
            3 2E SCALE OFFSET STASH
            SCA

            """);

        async Task<string> Hover(int character) =>
            (string)(await server.Ask("textDocument/hover", "scratch.fth", 4, character))!["contents"]!["value"]!;

        Assert.StartsWith("```forth\n: SCALE ( n1 -- n2 ) ( F: r1 -- r2 )\n```\n\nDoubles a reading and its float.\n\nIts stack comment agrees with its code.\n", await Hover(5));
        Assert.StartsWith("```forth\n: OFFSET ( F: r1 -- r2 ) ( n -- )\n```\n\nIts stack comment agrees with its code.\n", await Hover(11));
        Assert.StartsWith("```forth\n: STASH ( n -- n ) ( R: -- )\n```\n\nIts stack comment agrees with its code, but its R: group couldn't be checked.\n", await Hover(18));
        Assert.Contains(("SCALE", "( n1 -- n2 ) ( F: r1 -- r2 )"), await Labels(server, "scratch.fth", 5, 3));
        Assert.Equal(
            ["( n1 -- n2 ) ( F: r1 -- r2 )", "( F: r1 -- r2 ) ( n -- )", "( n -- n ) ( R: -- )"],
            (await server.Ask("textDocument/documentSymbol", "scratch.fth"))!.AsArray().Select(symbol => (string)symbol!["detail"]!)
        );
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task HoversOverAPackagesWordsWithTheirHelp() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);

        await server.Open("scratch.fth", PackageWords);

        async Task<string> Hover(int line, string word) =>
            (string)(await server.Ask("textDocument/hover", "scratch.fth", line, Column(PackageWords.Split('\n')[line], word)))!["contents"]!["value"]!;

        var forward = await Hover(2, "FORWARD");
        var serial = await Hover(3, "OPEN-SERIAL");

        Assert.StartsWith("```forth\n: FORWARD ( n -- )\n```\n\nMoves the turtle n steps the way it's facing, and draws a line along the way if its pen is down.\n\n    100 FORWARD  90 RIGHT  50 FORWARD\n", forward);
        Assert.EndsWith($"\n\nturtle/turtle.fth:{await Defined("turtle", "FORWARD") + 1}\n", forward);
        Assert.StartsWith("```forth\n: OPEN-SERIAL ( addr u n -- fileid )\n```\n\nOpens the serial port named in the string at a speed of n baud", serial);
        Assert.EndsWith($"\n\nserial/serial.fth:{await Defined("serial", "OPEN-SERIAL") + 1}\n", serial);
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task GoesToAPackagesWordsInTheSourceItServes() {
        var cancellation = TestContext.Current.CancellationToken;
        var reads = new JsonObject { ["workspace"] = new JsonObject { ["textDocumentContent"] = new JsonObject { ["dynamicRegistration"] = true } } };
        var lines = PackageWords.Split('\n');

        await using (var server = await LanguageClient.Start(Folder, cancellation, reads)) {
            await server.Open("scratch.fth", PackageWords);

            Assert.Equal(["ians-forth"], server.Capabilities!["workspace"]!["textDocumentContent"]!["schemes"]!.AsArray().Select(scheme => (string)scheme!));

            foreach (var (package, line, word) in new[] { ("turtle", 2, "FORWARD"), ("serial", 3, "OPEN-SERIAL") }) {
                var definition = (await server.Ask("textDocument/definition", "scratch.fth", line, Column(lines[line], word)))!;
                var uri = (string)definition["uri"]!;
                var served = await server.Request("workspace/textDocumentContent", new JsonObject { ["uri"] = uri });
                var source = await File.ReadAllTextAsync(Path.Combine(Suite.Root, $"Packages/{package}/{package}.fth"), cancellation);

                Assert.Equal($"ians-forth:/{package}/{package}.fth", uri);
                Assert.Equal(await Defined(package, word), (int)definition["range"]!["start"]!["line"]!);
                Assert.Equal(2, (int)definition["range"]!["start"]!["character"]!);
                Assert.Equal(source.ReplaceLineEndings("\n"), (string)served!["text"]!);
            }

            var uses = (await server.Ask("textDocument/references", "scratch.fth", 2, Column(lines[2], "FORWARD"), new JsonObject { ["context"] = new JsonObject { ["includeDeclaration"] = true } }))!.AsArray();

            Assert.Contains(server.Uri("scratch.fth"), uses.Select(use => (string)use!["uri"]!));
            Assert.Contains("ians-forth:/turtle/turtle.fth", uses.Select(use => (string)use!["uri"]!));
            await Assert.ThrowsAsync<InvalidOperationException>(() => server.Request("workspace/textDocumentContent", new JsonObject { ["uri"] = "ians-forth:/turtle/missing.fth" }));
            Assert.Equal(0, await server.Exit());
        }

        await using (var server = await LanguageClient.Start(Folder, cancellation)) {
            await server.Open("scratch.fth", PackageWords);

            Assert.Null(await server.Ask("textDocument/definition", "scratch.fth", 2, Column(lines[2], "FORWARD")));
            Assert.Null(await server.Ask("textDocument/definition", "scratch.fth", 3, Column(lines[3], "OPEN-SERIAL")));
            Assert.Equal([(2, Column(lines[2], "FORWARD"))], await References(server, "scratch.fth", 2, Column(lines[2], "FORWARD"), declarations: true));
            Assert.Equal(0, await server.Exit());
        }
    }

    private const string PackageWords = """
        REQUIRE turtle
        REQUIRE serial
        100 FORWARD
        S" /dev/ttyACM0" 9600 OPEN-SERIAL

        """;

    private static async Task<int> Defined(string package, string word) =>
        Array.FindIndex(await File.ReadAllLinesAsync(Path.Combine(Suite.Root, $"Packages/{package}/{package}.fth"), TestContext.Current.CancellationToken), text => text.StartsWith($": {word} "));

    [Fact(Timeout = 30_000)]
    public async Task MarksWordsOutsideTheStandardWhenAsked() {
        var cancellation = TestContext.Current.CancellationToken;
        string[] unknown = ["6:1 1 -13 NOON: Unable to recognize word."];
        string[] marked = [
            "0:1 3 non-standard REQUIRE turtle loads the turtle package, which isn't part of the Forth 2012 standard.",
            "1:1 3 non-standard REQUIRE serial loads the serial package, which is tied to the platform through serial ports.",
            "2:23 3 non-standard slurp-file is in Gforth, but isn't part of the Forth 2012 standard.",
            "3:5 3 non-standard FORWARD is in the turtle package, and isn't part of the Forth 2012 standard.",
            "4:23 3 non-standard OPEN-SERIAL is tied to the platform through serial ports, in the serial package, and isn't part of the Forth 2012 standard.",
            "5:7 3 non-standard upper is Ian's Forth's own, and isn't part of the Forth 2012 standard.",
        ];

        static IEnumerable<string> Shown(JsonArray diagnostics) =>
            diagnostics.Select(diagnostic => $"{(int)diagnostic!["range"]!["start"]!["line"]!}:{(int)diagnostic["range"]!["start"]!["character"]! + 1} {(int)diagnostic["severity"]!} {diagnostic["code"]} {diagnostic["message"]}").Order(StringComparer.Ordinal);

        static JsonObject Marking(bool on) =>
            new() { ["iansForth"] = new JsonObject { ["markNonStandardWords"] = on } };

        await using (var server = await LanguageClient.Start(Folder, cancellation)) {
            Assert.Equal(unknown, Shown(await server.Open("scratch.fth", Station)));

            await server.Notify("workspace/didChangeConfiguration", new JsonObject { ["settings"] = Marking(true) });

            Assert.Equal([.. marked, .. unknown], Shown(await server.Diagnostics("scratch.fth")));

            await server.Notify("workspace/didChangeConfiguration", new JsonObject { ["settings"] = Marking(false) });

            Assert.Equal(unknown, Shown(await server.Diagnostics("scratch.fth")));
            Assert.Equal(0, await server.Exit());
        }

        await using (var server = await LanguageClient.Start(Folder, cancellation, options: Marking(true))) {
            Assert.Equal([.. marked, .. unknown], Shown(await server.Open("scratch.fth", Station)));
            Assert.Equal(0, await server.Exit());
        }
    }

    private const string Station = """
        REQUIRE turtle
        REQUIRE serial
        : SHOW ( addr u -- )  SLURP-FILE TYPE ;
        100 FORWARD
        S" /dev/ttyACM0" 9600 OPEN-SERIAL DROP
        S" x" UPPER TYPE  [UNDEFINED] EACH-LINE [IF] [THEN]
        NOON

        """;

    [Fact(Timeout = 30_000)]
    public async Task AnswersAboutTheRestOfABrokenFile() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var lines = await Open(server, "broken-unknown-word.fth");
        var hover = (string)(await server.Ask("textDocument/hover", "broken-unknown-word.fth", 13, Column(lines[13], "THAW?")))!["contents"]!["value"]!;
        var symbols = (await server.Ask("textDocument/documentSymbol", "broken-unknown-word.fth"))!.AsArray();

        Assert.StartsWith("```forth\n: THAW? ( f -- flag )\n```\n\nIts stack comment couldn't be checked.\n", hover);
        Assert.Equal(["CELSIUS", "FROST?", "THAW?", "REPORT"], symbols.Select(symbol => (string)symbol!["name"]!));

        var control = await Open(server, "broken-control.fth");
        var definition = await server.Ask("textDocument/definition", "broken-control.fth", 11, Column(control[11], "CLASSIFY"));

        Assert.Equal(7, (int)definition!["range"]!["start"]!["line"]!);
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task CompletesTheWordsInScope() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var lines = await Open(server, "broken-unknown-word.fth");

        var celsius = await Labels(server, "broken-unknown-word.fth", 6, Column(lines[6], "CELSIUS") + 3);
        var then = await Labels(server, "broken-unknown-word.fth", 10, Column(lines[10], "THEN") + 2);
        var thaw = await Labels(server, "broken-unknown-word.fth", 13, Column(lines[13], "THAW?") + 3);

        Assert.Contains(("CELSIUS", "( f -- c )"), celsius);
        Assert.Contains(("cells", "( n1 -- n2 )"), celsius);
        Assert.Contains(("then", "( -- )"), then);
        Assert.DoesNotContain(then, item => item.Label == "THAW?");
        Assert.Contains(("THAW?", "( f -- flag )"), thaw);

        await server.Open("scratch.fth", ": rain ( -- mm )  3 ;\nrai\n");

        Assert.Contains(("rain", "( -- mm )"), await Labels(server, "scratch.fth", 1, 3));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task GoesToDefinitionsInOtherFilesAndWordLists() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var including = await Open(server, "including.fth");
        var units = await server.Ask("textDocument/definition", "including.fth", 4, Column(including[4], "KM>MI"));

        Assert.Equal(server.Uri("included/units.fth"), (string)units!["uri"]!);
        Assert.Equal(2, (int)units["range"]!["start"]!["line"]!);

        var lists = await Open(server, "word-lists.fth");
        var metric = await server.Ask("textDocument/definition", "word-lists.fth", 16, Column(lists[16], "SPEED"));
        var imperial = await server.Ask("textDocument/definition", "word-lists.fth", 19, Column(lists[19], "SPEED"));

        Assert.Equal(7, (int)metric!["range"]!["start"]!["line"]!);
        Assert.Equal(12, (int)imperial!["range"]!["start"]!["line"]!);
        Assert.Null(await server.Ask("textDocument/definition", "word-lists.fth", 16, Column(lists[16], " ;") + 1));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task FindsReferencesToEachDefinitionApart() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var lines = await Open(server, "defined-twice.fth");

        var first = await References(server, "defined-twice.fth", 4, 3, declarations: true);
        var second = await References(server, "defined-twice.fth", 6, 3, declarations: false);

        Assert.Equal([(4, 2), (5, Column(lines[5], "AVERAGE")), (6, Column(lines[6], "1+ AVERAGE") + 3)], first);
        Assert.Equal([(7, Column(lines[7], "AVERAGE"))], second);
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task ColorsLikeThePrompt() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var lines = await Open(server, "strings-and-comments.fth");
        var data = (await server.Ask("textDocument/semanticTokens/full", "strings-and-comments.fth"))!["data"]!.AsArray().Select(item => (int)item!).ToArray();
        List<(int Line, int Start, int Length, int Type, int Modifiers)> tokens = [];

        for (int i = 0, line = 0, start = 0; i < data.Length; i += 5) {
            start = data[i] == 0 ? start + data[i + 1] : data[i + 1];
            line += data[i];
            tokens.Add((line, start, data[i + 2], data[i + 3], data[i + 4]));
        }

        var motto = lines[52];
        var text = "Say \"dry\" ; then : stop'";

        Assert.Equal(
            [
                (52, 0, 1, 1, 2),
                (52, 2, 5, 2, 1),
                (52, Column(motto, "("), "( -- addr u )".Length, 5, 0),
                (52, Column(motto, "S'"), 2, 0, 0),
                (52, Column(motto, text), text.Length, 4, 0),
                (52, motto.Length - 1, 1, 0, 2),
            ],
            tokens.Where(token => token.Line == 52)
        );
        Assert.Equal([(53, 0, 3, 0, 0), (53, 4, lines[53].Length - 4, 4, 0)], tokens.Where(token => token.Line == 53));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task ReadsAFileAgainWhenItChanges() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var text = await File.ReadAllTextAsync(Path.Combine(Folder, "broken-unknown-word.fth"), TestContext.Current.CancellationToken);

        Assert.Single(await server.Open("broken-unknown-word.fth", text));
        Assert.Empty(await server.Change("broken-unknown-word.fth", text.Replace("CELCIUS", "CELSIUS")));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task ReportsTheVersionAProjectNeeds() {
        static string[] Needs(JsonArray diagnostics) =>
            [.. diagnostics.Where(diagnostic => diagnostic!["code"]!.ToString() == "-277").Select(diagnostic => $"{diagnostic!["range"]!["start"]!["line"]}:{diagnostic["range"]!["start"]!["character"]}-{diagnostic["range"]!["end"]!["character"]}: {diagnostic["severity"]}: {diagnostic["message"]}")];

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(LanguageServerTests), nameof(ReportsTheVersionAProjectNeeds)));

        await File.WriteAllTextAsync(Path.Combine(workspace, "project.fth"), "MAIN main.fth\nIANS-FORTH 1.0.0\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "main.fth"), "42 . CR\n", cancellation);
        await using var server = await LanguageClient.Start(workspace, cancellation, program: Suite.Versioned(workspace, "1.0.0"));

        Assert.Empty(Needs(await server.Open("project.fth")));
        Assert.Equal(
            ["2:2-12: 1: ians-forth: project.fth needs Ian's Forth 1.1.0 or newer, and this is 1.0.0."],
            Needs(await server.Change("project.fth", "MAIN main.fth\n\\ Needs the words that 1.1.0 adds\n  IANS-FORTH 1.1.0\n"))
        );
        Assert.Empty(await server.Open("main.fth"));
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task DropsAMessageTooBigToRead() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);

        await server.Write(Encoding.ASCII.GetBytes($"X-Padding: {new string('a', 1 << 20)}\r\nContent-Length: {70 << 20}\r\n\r\n"));
        await server.Write(new byte[70 << 20]);

        Assert.Single(await server.Open("broken-unknown-word.fth"));
        Assert.Equal(0, await server.Exit());
    }

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Layouts))]
    public async Task FormatsAsFormatWrites(string file) {
        await using var server = await LanguageClient.Start(Programs, TestContext.Current.CancellationToken);
        var text = await File.ReadAllTextAsync(Path.Combine(Programs, file), TestContext.Current.CancellationToken);

        await server.Open(file, text);

        Assert.Equal(
            await File.ReadAllTextAsync(Formatted.Copy(Path.Combine(Programs, file)), TestContext.Current.CancellationToken),
            Apply(text, await Format(server, file))
        );
        Assert.Equal(0, await server.Exit());
    }

    [Fact(Timeout = 30_000)]
    public async Task FormatsOnlyTheLinesInARange() {
        await using var server = await LanguageClient.Start(Folder, TestContext.Current.CancellationToken);
        var text = ": .LEVELS ( n -- )\n    0 ?DO\n    I 3 MOD 0= IF\n    .\" | \"\n    ELSE\n    .\" . \"\n    THEN\n    LOOP ;\n\n  ";

        await server.Open("levels.fth", text);

        var ranged = await Format(server, "levels.fth", (2, 4));

        Assert.All(ranged, edit => Assert.InRange((int)edit!["range"]!["start"]!["line"]!, 2, 3));
        Assert.Equal(": .LEVELS ( n -- )\n    0 ?DO\n        i 3 mod 0= if\n            .\" | \"\n    ELSE\n    .\" . \"\n    THEN\n    LOOP ;\n\n  ", Apply(text, ranged));
        Assert.Equal(": .levels ( n -- )\n    0 ?do\n        i 3 mod 0= if\n            .\" | \"\n        else\n            .\" . \"\n        then\n    loop ;\n\n", Apply(text, await Format(server, "levels.fth")));
        Assert.Equal(0, await server.Exit());
    }

    private static async Task<JsonArray> Format(LanguageClient server, string file, (int First, int End)? lines = null) {
        var parameters = new JsonObject {
            ["textDocument"] = new JsonObject { ["uri"] = server.Uri(file) },
            ["options"] = new JsonObject { ["tabSize"] = 4, ["insertSpaces"] = true },
        };

        if (lines is var (first, end)) {
            parameters["range"] = new JsonObject {
                ["start"] = new JsonObject { ["line"] = first, ["character"] = 0 },
                ["end"] = new JsonObject { ["line"] = end, ["character"] = 0 },
            };
        }

        return (await server.Request(lines is null ? "textDocument/formatting" : "textDocument/rangeFormatting", parameters))!.AsArray();
    }

    private static string Apply(string text, JsonArray edits) {
        var starts = text.Split('\n').Select(line => line.Length + 1).Prepend(0).ToArray();

        for (var i = 1; i < starts.Length; i++) {
            starts[i] += starts[i - 1];
        }

        int Offset(JsonNode position) =>
            starts[(int)position["line"]!] + (int)position["character"]!;

        foreach (var edit in edits.OrderByDescending(edit => Offset(edit!["range"]!["start"]!))) {
            var start = Offset(edit!["range"]!["start"]!);

            text = text[..start] + (string)edit["newText"]! + text[Offset(edit["range"]!["end"]!)..];
        }

        return text;
    }

    private static async Task<string[]> Open(LanguageClient server, string file) {
        var text = await File.ReadAllTextAsync(Path.Combine(Folder, file), TestContext.Current.CancellationToken);

        await server.Open(file, text);

        return text.Split('\n');
    }

    private static int Column(string line, string token) =>
        line.IndexOf(token, StringComparison.Ordinal);

    private static async Task<List<(string Label, string Detail)>> Labels(LanguageClient server, string file, int line, int character) =>
        [.. (await server.Ask("textDocument/completion", file, line, character))!["items"]!.AsArray().Select(item => ((string)item!["label"]!, (string)item["detail"]!))];

    private static async Task<List<(int Line, int Start)>> References(LanguageClient server, string file, int line, int character, bool declarations) =>
        [.. (await server.Ask("textDocument/references", file, line, character, new JsonObject { ["context"] = new JsonObject { ["includeDeclaration"] = declarations } }))!.AsArray()
            .Select(location => ((int)location!["range"]!["start"]!["line"]!, (int)location["range"]!["start"]!["character"]!))
            .OrderBy(location => location)];
}
