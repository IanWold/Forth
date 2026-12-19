using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public partial class BenchmarkTests {
    [GeneratedRegex(@"^\\ Sizes:(?<sizes>( \d+)+)\r?$", RegexOptions.Multiline)]
    private static partial Regex Sizes();

    [GeneratedRegex(@"^: SETUP\b", RegexOptions.Multiline)]
    private static partial Regex Setup();

    private static readonly string Folder = Path.Combine(Suite.Root, "Benchmarks");

    public static TheoryData<string> Files =>
        [.. Directory.GetFiles(Folder, "*.fth").Select(path => Path.GetFileName(path)).Order()];

    [Theory(Timeout = 30_000)]
    [MemberData(nameof(Files))]
    public async Task Benchmark(string file) {
        var cancellation = TestContext.Current.CancellationToken;
        var path = Path.Combine(Folder, file);
        var text = await File.ReadAllTextAsync(path, cancellation);
        var size = Sizes().Match(text).Groups["sizes"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(long.Parse).Min();
        var workspace = Suite.CreateWorkspace($"{nameof(Benchmark)}-{Path.GetFileNameWithoutExtension(file)}");

        if (Setup().IsMatch(text)) {
            Assert.Equal(("", "", 0), await Run($"{size} SETUP"));
        }

        Assert.Equal(("", "", 0), await Run($"{size} BENCHMARK"));

        async Task<(string Output, string Errors, int Status)> Run(string code) {
            using var forth = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), [path, "-e", code]) {
                WorkingDirectory = workspace,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;

            try {
                var output = forth.StandardOutput.ReadToEndAsync(cancellation);
                var errors = forth.StandardError.ReadToEndAsync(cancellation);

                await forth.WaitForExitAsync(cancellation);

                return (await output, await errors, forth.ExitCode);
            }
            finally {
                forth.Kill();
            }
        }
    }
}
