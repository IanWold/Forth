using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class ReferenceTests {
    [GeneratedRegex(@"^### (?<heading>-\d+ .*)$", RegexOptions.Multiline)]
    private static partial Regex CodeHeading();

    [GeneratedRegex(@"^### `(?<option>-[^`]*)`$", RegexOptions.Multiline)]
    private static partial Regex OptionHeading();

    private static readonly string Program = Path.Combine(AppContext.BaseDirectory, "ians-forth");

    private static readonly string Docs = Path.Combine(Suite.Root, "Docs");

    [Fact(Timeout = 60_000)]
    public async Task ErrorsPageHasEveryCode() {
        var workspace = Suite.CreateWorkspace(nameof(ErrorsPageHasEveryCode));
        var (status, output, errors) = await Run(workspace, "-e", ": CODES ( -- )  4096 1 DO  I NEGATE DUP . ERROR$ TYPE CR  LOOP ;  CODES");
        var page = await File.ReadAllTextAsync(Path.Combine(Docs, "Errors.md"), TestContext.Current.CancellationToken);

        Assert.Equal((0, ""), (status, errors));

        var codes = output
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => !line.Contains(" Uncaught exception ", StringComparison.Ordinal))
            .Select(line => line.TrimEnd('.'))
            .ToList();

        Assert.Contains("-13 Undefined word", codes);
        Assert.Equal(codes, CodeHeading().Matches(page).Select(match => match.Groups["heading"].Value.TrimEnd()));
    }

    [Fact(Timeout = 60_000)]
    public async Task CommandLinePageHasEveryOption() {
        var workspace = Suite.CreateWorkspace(nameof(CommandLinePageHasEveryOption));
        var (status, output, errors) = await Run(workspace, "--json", "--help");
        var page = await File.ReadAllTextAsync(Path.Combine(Docs, "CommandLine.md"), TestContext.Current.CancellationToken);

        Assert.Equal((0, ""), (status, errors));

        var options = JsonNode.Parse(output)!["options"]!.AsArray()
            .SelectMany(line => ((string)line!["usage"]!).Split(' '))
            .Where(word => word.StartsWith('-'))
            .Distinct()
            .ToList();

        Assert.Contains("--build", options);
        Assert.Equal(options, OptionHeading().Matches(page).Select(match => match.Groups["option"].Value));
    }

    private static async Task<(int Status, string Output, string Errors)> Run(string folder, params string[] arguments) {
        var cancellation = TestContext.Current.CancellationToken;
        var start = new ProcessStartInfo(Program) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments) {
            start.ArgumentList.Add(argument);
        }

        using var forth = Process.Start(start)!;
        forth.StandardInput.Close();

        var output = forth.StandardOutput.ReadToEndAsync(cancellation);
        var errors = forth.StandardError.ReadToEndAsync(cancellation);

        await forth.WaitForExitAsync(cancellation);

        return (forth.ExitCode, await output, await errors);
    }
}
