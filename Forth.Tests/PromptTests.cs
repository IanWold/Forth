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

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task Prompt(string file) {
        var cancellation = TestContext.Current.CancellationToken;
        var path = Path.Combine(Folder, file);
        var typed = await File.ReadAllTextAsync(path, cancellation);

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = Folder,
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

            if (Status().Matches(typed) is { Count: > 0 } statuses) {
                Assert.Equal(statuses.Select(match => match.Groups["status"].Value), Printed().Matches(printed).Select(match => match.Groups["status"].Value));
            }

            Assert.Equal(Expected().Matches(typed).Select(match => match.Groups["message"].Value), (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries));
            Assert.Equal(ExitCode().Match(typed) is { Success: true } code ? int.Parse(code.Groups["code"].Value) : 0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }
}
