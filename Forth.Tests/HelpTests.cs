using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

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

    [Theory]
    [MemberData(nameof(Names))]
    public void Help(string name) {
        Assert.True(Words.TryGetBuiltIn(name, out var word, out var list));

        var description = word.Description.ReplaceLineEndings("\n");
        var printed = new StringWriter();
        var output = new Output(printed);
        var interpreter = new Interpreter(output, new Input(TextReader.Null), errors: printed);

        Assert.StartsWith("( ", description);

        if (list != "FORTH") {
            Assert.IsType<Ok>(interpreter.Interpret($"ALSO {list}").Value);
        }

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

        if (description.Split('\n')[^1] is var last && last.StartsWith(SeeAlso)) {
            Assert.All(last[SeeAlso.Length..].Split(", "), link => Assert.True(Words.TryGetBuiltIn(link, out _, out _), $"{link} isn't a word."));
        }
    }
}
