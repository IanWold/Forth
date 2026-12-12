using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class ScriptTests {
    [GeneratedRegex(@"^\\ Command line: ians-forth (?<arguments>.*)$", RegexOptions.Multiline)]
    private static partial Regex CommandLine();

    [GeneratedRegex(@"^\\ Input:(?: (?<text>.*?))?\r?$", RegexOptions.Multiline)]
    private static partial Regex Input();

    [GeneratedRegex(@"^\\ Error: (?<text>.*?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Error();

    [GeneratedRegex(@"^\\ Exit code: (?<code>-?\d+)\r?$", RegexOptions.Multiline)]
    private static partial Regex ExitCode();
    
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
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };

        foreach (var argument in CommandLine().Match(text) is { Success: true } line ? line.Groups["arguments"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries) : [file]) {
            start.ArgumentList.Add(argument);
        }

        using var forth = Process.Start(start)!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            foreach (Match line in Input().Matches(text)) {
                await forth.StandardInput.WriteLineAsync(line.Groups["text"].Value.AsMemory(), cancellation);
            }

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

    [Fact(Timeout = 30_000)]
    public async Task OpenFilesAreSaved() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(OpenFilesAreSaved));

        await File.WriteAllTextAsync(
            Path.Combine(workspace, "unclosed.fth"),
            """
            S" unclosed.txt" W/O CREATE-FILE THROW VALUE UNCLOSED
            S" Saved without CLOSE-FILE" UNCLOSED WRITE-LINE THROW
            """,
            cancellation
        );

        using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["unclosed.fth"]) {
            WorkingDirectory = workspace,
            RedirectStandardOutput = true,
        })!;

        await forth.WaitForExitAsync(cancellation);

        Assert.Equal(0, forth.ExitCode);
        Assert.Equal("Saved without CLOSE-FILE\n", await File.ReadAllTextAsync(Path.Combine(workspace, "unclosed.txt"), cancellation));
    }
}
