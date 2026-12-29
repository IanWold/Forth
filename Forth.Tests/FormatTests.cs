using System.Text;

namespace Forth.Tests;

public class FormatTests {
    private static readonly string[] Ours = ["AgentTasks", "Benchmarks", "Editors/vscode/test/workspace", "Examples", "Forth/Library", "Forth.Tests/Programs", "Packages", "Templates"];

    private static readonly string[] Deliberate = ["Forth.Tests/Programs/corpus", "Forth.Tests/Programs/prompt"];

    [Fact(Timeout = 60_000)]
    public void FormattingTwiceChangesNothing() {
        var (status, output, errors) = Formatted.Run(Formatted.Root, ["--format", "--check", .. Formatted.Arguments], TestContext.Current.CancellationToken);

        Assert.DoesNotContain(": warning: ", errors, StringComparison.Ordinal);
        Assert.Equal((0, ""), (status, output));
    }

    [Fact(Timeout = 60_000)]
    public void FormattedCLibraryTestsPass() {
        var file = Path.Combine("Forth.Tests/Programs", FormattedRunner.Apart);
        var (status, output, errors) = Formatted.Run(Formatted.Root, ["--test", file], TestContext.Current.CancellationToken);

        Assert.True(status == 0, output + errors);
        Assert.Empty(Suite.FindFailures(Path.Combine(Formatted.Root, file), Result.Ok, output + errors));
    }

    [Fact(Timeout = 60_000)]
    public void RepositoryIsFormatted() {
        var files = Ours.SelectMany(folder => Forth(Path.Combine(Suite.Root, folder)))
            .Where(file => !Deliberate.Any(folder => file.StartsWith(Path.Combine(Suite.Root, folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            .Select(file => Path.GetRelativePath(Suite.Root, file))
            .ToArray();
        var (status, output, errors) = Formatted.Run(Suite.Root, ["--format", "--check", .. files], TestContext.Current.CancellationToken);

        Assert.DoesNotContain(": warning: ", errors, StringComparison.Ordinal);
        Assert.Equal((0, ""), (status, output));
    }

    [Fact(Timeout = 30_000)]
    public async Task KeepsLineEndingsAndMarks() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(KeepsLineEndingsAndMarks)));

        await File.WriteAllBytesAsync(Path.Combine(workspace, "humidity.fth"), [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(": HUMIDITY ( -- n )\r\n  42 ;\r\n\r\n\r\nHUMIDITY .\r\n")], cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "pressure.fth"), ": PRESSURE ( -- n )\n        1013 ;", cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "wind.fth"), ": WIND ( -- n )  12 ;\n", cancellation);

        Assert.Equal((0, "humidity.fth\npressure.fth\n", ""), Formatted.Run(workspace, ["--format", "humidity.fth", "pressure.fth", "wind.fth"], cancellation));
        Assert.Equal([0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(": HUMIDITY ( -- n )\r\n    42 ;\r\n\r\nHUMIDITY .\r\n")], await File.ReadAllBytesAsync(Path.Combine(workspace, "humidity.fth"), cancellation));
        Assert.Equal(": PRESSURE ( -- n )\n    1013 ;", await File.ReadAllTextAsync(Path.Combine(workspace, "pressure.fth"), cancellation));
        Assert.Equal((0, "", ""), Formatted.Run(workspace, ["--format", "--check", "humidity.fth", "pressure.fth", "wind.fth"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task RefusesTextThatIsNotUtf8() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(RefusesTextThatIsNotUtf8)));
        byte[] latin = [.. Encoding.ASCII.GetBytes(": CELSIUS ( -- )\n  .\" 20 "), 0xB0, .. Encoding.ASCII.GetBytes("C\" ;\n")];

        await File.WriteAllBytesAsync(Path.Combine(workspace, "degrees.fth"), latin, cancellation);

        Assert.Equal((1, "", "Unable to format degrees.fth, since it isn't UTF-8 text.\n"), Formatted.Run(workspace, ["--format", "degrees.fth"], cancellation));
        Assert.Equal((1, "", "Unable to format degrees.fth, since it isn't UTF-8 text.\n"), Formatted.Run(workspace, ["--format", "--check", "degrees.fth"], cancellation));
        Assert.Equal(latin, await File.ReadAllBytesAsync(Path.Combine(workspace, "degrees.fth"), cancellation));
        Assert.Equal((1, "", "File not found: missing.fth\n"), Formatted.Run(workspace, ["--format", "missing.fth"], cancellation));
    }

    [Fact(Timeout = 30_000)]
    public async Task FormatsFoldersAndTheProject() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(FormatTests), nameof(FormatsFoldersAndTheProject)));
        const string Unformatted = ": GUST ( -- n )\n  30 ;\n";
        const string Unchanged = "[DEFINED] SAMPLE [IF]\n  SAMPLE\n[THEN]\n";
        string[] walked = ["station/station.fth", "station/src/sampler.4th", "station/src/tests/sampler-test.forth"];
        string[] skipped = ["station/.cache/old.fth", "station/packages/gauge/gauge.fth", "station/notes.txt", "station/legacy.fr"];

        foreach (var file in (string[])[.. walked, .. skipped, "elsewhere/vane.fth"]) {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(workspace, file))!);
            await File.WriteAllTextAsync(Path.Combine(workspace, file), Unformatted, cancellation);
        }

        await File.WriteAllTextAsync(Path.Combine(workspace, "station/project.fth"), "\\ Samples a weather station\nMAIN station.fth\n", cancellation);
        await File.WriteAllTextAsync(Path.Combine(workspace, "station/src/sample.fth"), Unchanged, cancellation);
        Directory.CreateDirectory(Path.Combine(workspace, "station/src/empty"));

        Assert.Equal(
            (1, "", $"{Path.Combine(workspace, "station/station.fth")}:2:1: warning: Indented 2 spaces, not 4. [format]\nsample.fth:2:1: note: Left as written, since the [IF] on line 1 skips it. [format]\nsampler.4th:2:1: warning: Indented 2 spaces, not 4. [format]\ntests/sampler-test.forth:2:1: warning: Indented 2 spaces, not 4. [format]\n"),
            Formatted.Run(Path.Combine(workspace, "station/src"), ["--format", "--check"], cancellation)
        );
        Assert.Equal((0, $"{Path.Combine(workspace, "station/station.fth")}\nsampler.4th\ntests/sampler-test.forth\n", ""), Formatted.Run(Path.Combine(workspace, "station/src"), ["--format"], cancellation));
        Assert.Equal((0, "station/legacy.fr\n", ""), Formatted.Run(workspace, ["--format", "station", "station/legacy.fr"], cancellation));
        Assert.Equal((1, "", "There's no project.fth here or in a folder above, so use ians-forth --format FILE...\n"), Formatted.Run(Path.Combine(workspace, "elsewhere"), ["--format"], cancellation));

        foreach (var file in (string[])[.. walked, "station/legacy.fr"]) {
            Assert.Equal(": GUST ( -- n )\n    30 ;\n", await File.ReadAllTextAsync(Path.Combine(workspace, file), cancellation));
        }

        foreach (var file in (string[])[.. skipped[..^1], "elsewhere/vane.fth"]) {
            Assert.Equal(Unformatted, await File.ReadAllTextAsync(Path.Combine(workspace, file), cancellation));
        }

        Assert.Equal(Unchanged, await File.ReadAllTextAsync(Path.Combine(workspace, "station/src/sample.fth"), cancellation));
    }

    private static IEnumerable<string> Forth(string folder) =>
        Directory.GetFiles(folder)
            .Where(file => Path.GetExtension(file) is ".fth" or ".4th" or ".forth")
            .Concat(Directory.GetDirectories(folder).Where(inner => !Path.GetFileName(inner).StartsWith('.') && Path.GetFileName(inner) is not ("bin" or "obj")).SelectMany(Forth))
            .Order(StringComparer.Ordinal);
}
