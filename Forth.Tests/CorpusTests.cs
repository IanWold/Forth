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

    [GeneratedRegex(@"^\\ Format: (?<text>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Layout();

    private static readonly string Folder = Path.Combine(Suite.Root, "Forth.Tests/Programs/corpus");

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Order()];

    public static TheoryData<string> Reformatted =>
        [.. Directory.GetFiles(Folder)
            .Where(path => Layout().Matches(File.ReadAllText(path)).Any(line => line.Groups["text"].Value.Contains(": warning: ", StringComparison.Ordinal)))
            .Select(path => Path.GetFileName(path))
            .Order()
        ];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public Task Corpus(string file) =>
        Run(Folder, file, text => text, StringComparer.Ordinal, TestContext.Current.CancellationToken);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Reformatted))]
    public Task FormattedCorpus(string file) =>
        Run(Formatted.Copy(Folder), file, text => Formatted.Relocate(Folder, text), StringComparer.OrdinalIgnoreCase, TestContext.Current.CancellationToken);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public Task Checked(string file) =>
        Check(Folder, file, text => text, StringComparer.Ordinal, TestContext.Current.CancellationToken);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Reformatted))]
    public Task FormattedChecked(string file) =>
        Check(Formatted.Copy(Folder), file, text => Formatted.Relocate(Folder, text), StringComparer.OrdinalIgnoreCase, TestContext.Current.CancellationToken);

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task Format(string file) {
        var cancellation = TestContext.Current.CancellationToken;
        var text = await File.ReadAllTextAsync(Path.Combine(Folder, file), cancellation);
        var expected = Layout().Matches(text).Select(line => line.Groups["text"].Value).ToList();
        var (status, output, errors) = Formatted.WithoutCase(Formatted.Run(Folder, ["--format", "--check", file], cancellation));

        Assert.Equal("", output);
        Assert.Equal(expected, errors.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(expected.Any(line => line.Contains(": warning: ", StringComparison.Ordinal)) ? 1 : 0, status);
    }

    private static async Task Run(string folder, string file, Func<string, string> relocate, StringComparer compared, CancellationToken cancellation) {
        var path = Path.Combine(folder, file);
        var text = relocate(await File.ReadAllTextAsync(Path.Combine(Folder, file), cancellation));

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), [file]) {
            WorkingDirectory = folder,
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
                (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')),
                compared
            );
            Assert.Equal(ExitCode().Match(text) is { Success: true } code ? int.Parse(code.Groups["code"].Value) : 0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }

    private static async Task Check(string folder, string file, Func<string, string> relocate, StringComparer compared, CancellationToken cancellation) {
        var text = relocate(await File.ReadAllTextAsync(Path.Combine(Folder, file), cancellation));

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["--check", file]) {
            WorkingDirectory = folder,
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
            Assert.Equal(expected, (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')), compared);
            Assert.Equal(expected.Any(line => line.Contains(": error: ", StringComparison.Ordinal)) ? 1 : 0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }
}
