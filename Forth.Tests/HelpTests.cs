using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

[Collection(Suite.Shared)]
public partial class HelpTests : IDisposable {
    [GeneratedRegex(@"^    (?!\\ )(?<code>.*?)(  \\ (?<output>.*))?(\n    \\ (?<output>.*))*$", RegexOptions.Multiline)]
    internal static partial Regex Example();

    private const string SeeAlso = "See also: ";

    private static readonly string Workspace = Archives(Suite.CreateWorkspace(nameof(HelpTests)));

    private readonly string previous = Environment.CurrentDirectory;

    public HelpTests() {
        WebServer.Start();
        Environment.CurrentDirectory = Workspace;
    }

    public static TheoryData<string> Names =>
        [.. Words.Lists.Values.SelectMany(words => words.Keys)];

    public static TheoryData<string> PackageNames =>
        [.. FirstParty.Words.Select(word => word.Word.Name)];

    public void Dispose() {
        Environment.CurrentDirectory = previous;
        GC.SuppressFinalize(this);
    }

    private static string Archives(string workspace) {
        using (var zip = ZipFile.Open(Path.Combine(workspace, "site.zip"), ZipArchiveMode.Create)) {
            Add(zip.CreateEntry("index.html"), "<h1>Hello</h1>");
            zip.CreateEntry("css/");
            Add(zip.CreateEntry("css/style.css"), "body {}");
        }

        using (var tar = new TarWriter(new GZipStream(File.Create(Path.Combine(workspace, "site.tar.gz")), CompressionLevel.Optimal))) {
            tar.WriteEntry(new PaxTarEntry(TarEntryType.Directory, "site/"));
            Add(tar, "site/index.html", "<h1>Hello</h1>");
            tar.WriteEntry(new PaxTarEntry(TarEntryType.Directory, "site/css/"));
            Add(tar, "site/css/style.css", "body {}");
        }

        return workspace;
    }

    private static void Add(ZipArchiveEntry entry, string text) {
        using var writer = new StreamWriter(entry.Open());
        writer.Write(text);
    }

    private static void Add(TarWriter tar, string name, string text) =>
        tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream(Encoding.UTF8.GetBytes(text)) });

    [Fact]
    public void PackageHelp() {
        var package = Path.Combine(Suite.Root, "Forth.Tests/Programs/packages/roots/roots.fth");
        var printed = new StringWriter();
        var interpreter = new Interpreter(new Output(printed), new Input(TextReader.Null), errors: printed);
        var names = Documented().Matches(File.ReadAllText(package)).Select(match => match.Groups["name"].Value).ToList();

        Assert.IsType<Ok>(interpreter.Interpret($"INCLUDE {package}").Value);
        Assert.Equal(["SQUARE-ROOT", "CUBE-ROOT"], names);

        foreach (var name in names) {
            printed.GetStringBuilder().Clear();
            
            Assert.IsType<Ok>(interpreter.Interpret($"HELP {name}").Value);

            var help = printed.ToString().ReplaceLineEndings("\n");
            var examples = Example().Matches(help);

            Assert.StartsWith($"{name} ( F: r1 -- r2 )", help.Trim());
            Assert.NotEmpty(examples);

            foreach (Match example in examples) {
                printed.GetStringBuilder().Clear();

                if (interpreter.Interpret(example.Groups["code"].Value) is Error error) {
                    Assert.Fail($"{example.Value.Trim()}: {error.Message}");
                }

                Assert.Equal(
                    example.Groups["output"].Captures.Select(capture => capture.Value.Trim()),
                    printed.ToString().Trim().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                );
            }
        }
    }

    [GeneratedRegex(@"^: (?<name>\S+).*\n\\G", RegexOptions.Multiline)]
    private static partial Regex Documented();

    [GeneratedRegex(@"\((?<items>[^)]*)\)")]
    private static partial Regex Group();

    [GeneratedRegex("^(?<kind>.+?)(n|u|u-1)$")]
    private static partial Regex CountedItem();

    [GeneratedRegex("`(?<code>[^`\n]+)`")]
    private static partial Regex CodeSpan();

    private static void Contract(string line) {
        var counted = line.Contains(" ... ");
        var others = false;

        Assert.True(Forth.Contract.Parse(line) is not null, $"{line} isn't a stack effect.");

        foreach (Match group in Group().Matches(line)) {
            var items = group.Groups["items"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            Assert.True(items.Count(item => item is "--") == 1, $"{line} needs one -- in each group.");
            Assert.False(others && items[0] is not ("F:" or "B:" or "R:"), $"{line} needs the data stack's group first.");

            others = items[0] is "F:" or "B:" or "R:";

            for (var i = 0; i < items.Length; i++) {
                var item = items[i];
                var stack = i == 0 && others;
                var notation = item is "--" or "|" or "..." or "i*x" or "j*x" || item is ['"', .., '"'] || long.TryParse(item, out _);
                var kind = Kinds.All.Contains(item.TrimEnd("0123456789".ToCharArray()))
                    || counted && CountedItem().Match(item) is { Success: true } match && Kinds.All.Contains(match.Groups["kind"].Value);

                Assert.True(stack || notation || kind, $"{item} in {line} isn't a kind.");
            }
        }
    }

    [Fact]
    public void LanguageListsTheKinds() {
        var language = File.ReadAllText(Path.Combine(Suite.Root, "Docs/Language.md"));
        var start = language.IndexOf("## Stack effects");
        var section = language[start..language.IndexOf("\n## ", start)];
        var spans = CodeSpan().Matches(section).Select(span => span.Groups["code"].Value).ToHashSet();

        Assert.All(Kinds.All, kind => Assert.Contains(kind, spans));
        Assert.All(spans.Where(span => !span.Contains(' ') && !span.StartsWith('"')), span => Assert.True(span is "--" or "|" or "i*x" or "j*x" or "F:" or "B:" or "R:" || Kinds.Of(span) is not null || Words.TryGetBuiltIn(span, out _, out _), $"{span} isn't a kind or a word."));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Help(string name) {
        Assert.True(Words.TryGetBuiltIn(name, out var word, out var list));

        var description = word.Description.ReplaceLineEndings("\n");
        var printed = new StringWriter();
        var output = new Output(printed);
        var interpreter = new Interpreter(output, new Input(TextReader.Null), errors: printed);

        Assert.StartsWith("( ", description);
        Contract(description.Split('\n')[0]);

        if (list != "FORTH") {
            Assert.IsType<Ok>(interpreter.Interpret($"ALSO {list}").Value);
        }

        interpreter.Track();
        Run(interpreter, printed, description);

        if (word.Lifetime?.Release is { } release) {
            Assert.True(Words.TryGetBuiltIn(release, out _, out _), $"{release} isn't a word.");
        }

        var unsaid = interpreter.Makers()
            .Distinct()
            .Where(maker => Words.TryGetBuiltIn(maker.Word, out var made, out _) && made.Lifetime?.Kind != maker.Kind)
            .Select(maker => $"{maker.Word} leaves {(maker.Kind == LifetimeKind.ShortLived ? "a short-lived string" : "something to release")}, but its help doesn't say so.")
            .ToList();

        Assert.True(unsaid.Count == 0, string.Join('\n', unsaid));

        var silent = interpreter.Waiters()
            .Where(waiter => Words.TryGetBuiltIn(waiter, out var waits, out _) && waits.Waiting is null && !waits.Description.Split('\n')[0].Contains("xt"))
            .Select(waiter => $"{waiter} waits, but its help doesn't say so.")
            .ToList();

        Assert.True(silent.Count == 0, string.Join('\n', silent));

        if (description.Split('\n')[^1] is var last && last.StartsWith(SeeAlso)) {
            Assert.All(last[SeeAlso.Length..].Split(", "), link => Assert.True(Words.TryGetBuiltIn(link, out _, out _) || FirstParty.TryGetWord(link, out _, out _), $"{link} isn't a word."));
        }

        Suite.EndProgram(interpreter);
    }

    [Theory]
    [MemberData(nameof(PackageNames))]
    public void PackageWordHelp(string name) {
        Assert.True(FirstParty.TryGetWord(name, out var word, out var package));

        var description = word.Description.ReplaceLineEndings("\n");
        var printed = new StringWriter();
        var interpreter = new Interpreter(new Output(printed), new Input(TextReader.Null), errors: printed);

        Assert.StartsWith("( ", description);
        Contract(description.Split('\n')[0]);
        Assert.IsType<Ok>(interpreter.Interpret($"HELP {name}").Value);

        var list = FirstParty.List(package);
        var needed = list is null
            ? $"{name} is in the {package} package, so REQUIRE {package} first."
            : $"{name} is in the {package} package, so REQUIRE {package} and ALSO {list} first.";

        Assert.DoesNotContain(needed, word.Help);
        Assert.Equal(1, Regex.Count(printed.ToString(), Regex.Escape(needed)));

        interpreter.Track();
        printed.GetStringBuilder().Clear();
        Assert.IsType<Ok>(interpreter.Interpret(list is null ? $"REQUIRE {package} HELP {name}" : $"REQUIRE {package} ALSO {list} HELP {name}").Value);
        Assert.StartsWith(word.Help.Split("\nSee also:")[0].TrimEnd(), printed.ToString().ReplaceLineEndings("\n").Trim());

        Run(interpreter, printed, description);

        if (description.Split('\n')[^1] is var last && last.StartsWith(SeeAlso)) {
            Assert.All(last[SeeAlso.Length..].Split(", "), link => Assert.True(Words.TryGetBuiltIn(link, out _, out _) || FirstParty.TryGetWord(link, out _, out _), $"{link} isn't a word."));
        }

        Suite.EndProgram(interpreter);
    }

    [Fact]
    public void PackagesExportWhatTheyDocument() {
        foreach (var (_, package, list, words) in FirstParty.Sets()) {
            var printed = new StringWriter();
            var interpreter = new Interpreter(new Output(printed), new Input(TextReader.Null), errors: printed);
            var listed = list is null ? "GET-ORDER DROP DROP" : $"ALSO {list} GET-ORDER DROP NIP";
            var builtIn = Words.Lists.GetValueOrDefault(list ?? "", []);

            Assert.IsType<Ok>(interpreter.Interpret($"REQUIRE {package}  : SHOWN ( nt -- flag )  NAME>STRING TYPE SPACE TRUE ;  ' SHOWN {listed} TRAVERSE-WORDLIST").Value);
            Assert.Equal(
                words.Select(word => word.Name).Order(),
                printed.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(name => !name.EndsWith("-PARTS") && !builtIn.ContainsKey(name)).Order()
            );
        }
    }

    private static void Run(Interpreter interpreter, StringWriter printed, string description) {
        foreach (Match example in Example().Matches(description)) {
            printed.GetStringBuilder().Clear();

            if (interpreter.Interpret(example.Groups["code"].Value) is Error error) {
                Assert.Fail($"{example.Value.Trim()}: {error.Message}");
            }

            interpreter.ReportWarnings();

            Assert.Equal(
                example.Groups["output"].Captures.Select(capture => capture.Value.Trim()),
                Suite.ExampleTime(printed.ToString()).Trim().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            );
        }

        Assert.False(interpreter.IsDefining);
    }
}
