using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class HelpTests : IDisposable {
    [GeneratedRegex(@"^    (?!\\ )(?<code>.*?)(  \\ (?<output>.*))?(\n    \\ (?<output>.*))*$", RegexOptions.Multiline)]
    internal static partial Regex Example();

    private const string SeeAlso = "See also: ";

    private static readonly string Workspace = Suite.CreateWorkspace(nameof(HelpTests));

    private readonly string previous = Environment.CurrentDirectory;

    public HelpTests() =>
        Environment.CurrentDirectory = Workspace;

    public static TheoryData<string> Names =>
        [.. Words.Dictionary.Keys];

    public void Dispose() {
        Environment.CurrentDirectory = previous;
        GC.SuppressFinalize(this);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Help(string name) {
        var description = Words.Dictionary[name].Description.ReplaceLineEndings("\n");
        var printed = new StringWriter();
        var output = new Output(printed);
        var interpreter = new Interpreter(output, new Input(TextReader.Null), errors: printed);

        Assert.StartsWith("( ", description);

        foreach (Match example in Example().Matches(description)) {
            printed.GetStringBuilder().Clear();

            if (interpreter.Interpret(example.Groups["code"].Value) is Error error) {
                Assert.Fail($"{example.Value.Trim()}: {error.Message}");
            }

            Assert.Equal(
                example.Groups["output"].Captures.Select(capture => capture.Value.Trim()),
                printed.ToString().Trim().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            );
        }

        Assert.False(interpreter.IsDefining);

        if (description.Split('\n')[^1] is var last && last.StartsWith(SeeAlso)) {
            Assert.All(last[SeeAlso.Length..].Split(", "), link => Assert.Contains(link, Words.Dictionary.Keys));
        }
    }
}
