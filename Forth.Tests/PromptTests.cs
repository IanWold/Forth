using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class PromptTests {
    [GeneratedRegex(@"\\ Error: (?<message>.*)$", RegexOptions.Multiline)]
    private static partial Regex Expected();

    [GeneratedRegex(@"^\\ Exit code: (?<code>-?\d+)\r?$", RegexOptions.Multiline)]
    private static partial Regex ExitCode();

    [GeneratedRegex(@"\\ (?<status>(?:ok|compiled)\b.*?)[ \t\r]*$", RegexOptions.Multiline)]
    private static partial Regex Status();

    [GeneratedRegex(@" (?<status>(?:ok|compiled)\b.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Printed();
    
    private static readonly string Folder = Path.Combine(Suite.Root, "Forth.Tests/Programs/prompt");

    private const string BlankLinesAreKeys = "debugger.fth";

    private static readonly string[] ShowTheirNames = ["help.fth", "profile.fth"];

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Order()];

    public static TheoryData<string> Formattable =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Where(file => file != BlankLinesAreKeys && !ShowTheirNames.Contains(file)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public Task Prompt(string file) =>
        Run(Folder, file, text => text, StringComparer.Ordinal, TestContext.Current.CancellationToken);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Formattable))]
    public Task FormattedPrompt(string file) =>
        Run(Formatted.Copy(Folder), file, text => Formatted.Relocate(Folder, text), StringComparer.OrdinalIgnoreCase, TestContext.Current.CancellationToken);

    private static async Task Run(string folder, string file, Func<string, string> relocate, StringComparer compared, CancellationToken cancellation) {
        var path = Path.Combine(folder, file);
        var typed = await File.ReadAllTextAsync(path, cancellation);
        var expected = relocate(await File.ReadAllTextAsync(Path.Combine(Folder, file), cancellation));

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.StandardInput.WriteAsync(typed.AsMemory(), cancellation);
            forth.StandardInput.Close();

            await forth.WaitForExitAsync(cancellation);

            var printed = await output;

            Assert.Empty(Suite.FindFailures(path, Result.Ok, printed));

            if (Status().Matches(expected) is { Count: > 0 } statuses) {
                Assert.Equal(statuses.Select(match => match.Groups["status"].Value), Printed().Matches(printed).Select(match => match.Groups["status"].Value), compared);
            }

            Assert.Equal(Expected().Matches(expected).Select(match => match.Groups["message"].Value), (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries), compared);
            Assert.Equal(ExitCode().Match(expected) is { Success: true } code ? int.Parse(code.Groups["code"].Value) : 0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }
}
