using System.Diagnostics;

namespace Forth.Tests;

public class ExampleTests {
    private static readonly string Folder = Path.Combine(Suite.Root, "Examples");

    public static TheoryData<string> Applications =>
        [.. Directory.GetDirectories(Folder)
            .Where(folder => File.Exists(Path.Combine(folder, "project.fth")))
            .Select(folder => Path.GetFileName(folder))
            .Order()];

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Applications))]
    public async Task Application(string name) {
        var cancellation = TestContext.Current.CancellationToken;
        var folder = Path.Combine(Folder, name);
        var tests = Directory.Exists(Path.Combine(folder, "tests"))
            ? Directory.GetFiles(Path.Combine(folder, "tests"), "*.fth").Select(path => Path.GetRelativePath(folder, path)).Order().ToList()
            : [];

        Assert.True(tests.Count > 0, $"{name} has no tests in {Path.Combine(name, "tests")}.");

        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in (string[])["--test", .. tests]) {
            start.ArgumentList.Add(argument);
        }

        using var forth = Process.Start(start)!;

        try {
            forth.StandardInput.Close();

            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            Assert.True(forth.ExitCode == 0, $"{await output}{await errors}");
        }
        finally {
            forth.Kill();
        }
    }
}
