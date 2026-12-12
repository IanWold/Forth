using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class ScriptTests {
    private static readonly string Folder = Path.Combine(Suite.Root, "Forth.Tests/Programs/scripts");

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder).Select(path => Path.GetFileName(path)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task Script(string file) {
        var cancellation = TestContext.Current.CancellationToken;
        var path = Path.Combine(Folder, file);
        var text = await File.ReadAllTextAsync(path, cancellation);
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in CommandLine().Match(text) is { Success: true } line ? line.Groups["arguments"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries) : [file]) {
            start.ArgumentList.Add(argument);
        }

        using var forth = Process.Start(start)!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            forth.StandardInput.Close();

            await forth.WaitForExitAsync(cancellation);

            Assert.Empty(Suite.FindFailures(path, Result.Ok, await output));
            Assert.Empty(await errors);
            Assert.Equal(0, forth.ExitCode);
        }
        finally {
            forth.Kill();
        }
    }

    [GeneratedRegex(@"^\\ Command line: ians-forth (?<arguments>.*)$", RegexOptions.Multiline)]
    private static partial Regex CommandLine();
}
