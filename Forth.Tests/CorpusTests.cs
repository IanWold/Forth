using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class CorpusTests {
    [GeneratedRegex(@"^\\ Error: (?<text>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Error();

    [GeneratedRegex(@"^\\ Exit code: (?<code>-?\d+)\r?$", RegexOptions.Multiline)]
    private static partial Regex ExitCode();

    [GeneratedRegex(@"^\\ Check: (?<text>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Check();

    private static readonly string Folder = Path.Combine(Suite.Root, "Forth.Tests/Programs/corpus");

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task Corpus(string file) {
        var cancellation = TestContext.Current.CancellationToken;
        var path = Path.Combine(Folder, file);
        var text = await File.ReadAllTextAsync(path, cancellation);

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), [file]) {
            WorkingDirectory = Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            forth.StandardInput.Close();
            await forth.WaitForExitAsync(cancellation);

            Assert.Empty(Suite.FindFailures(path, Result.Ok, await output));
            Assert.Equal(
                Error().Matches(text).Select(line => line.Groups["text"].Value),
                (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r'))
            );
            Assert.Equal(ExitCode().Match(text) is { Success: true } code ? int.Parse(code.Groups["code"].Value) : 0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task Checked(string file) {
        var cancellation = TestContext.Current.CancellationToken;
        var text = await File.ReadAllTextAsync(Path.Combine(Folder, file), cancellation);

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--check", file]) {
            WorkingDirectory = Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            forth.StandardInput.Close();
            await forth.WaitForExitAsync(cancellation);

            var expected = Check().Matches(text).Select(line => line.Groups["text"].Value).ToList();

            Assert.Equal("", await output);
            Assert.Equal(expected, (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')));
            Assert.Equal(expected.Any(line => line.Contains(": error: ", StringComparison.Ordinal)) ? 1 : 0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }
}
