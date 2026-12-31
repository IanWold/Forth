using System.Diagnostics;

namespace Forth.Tests;

public class ReleaseTests {
    private static readonly string Releases = Path.Combine(Suite.Root, "Forth.Tests", "Releases");

    private static readonly string Earlier = Path.Combine(Releases, "0.12.1.txt");

    private static readonly string Later = Path.Combine(Releases, "0.12.2.txt");

    [Fact(Timeout = 300_000)]
    public async Task RefusesWhat0122BrokeInAPatchRelease() {
        var cancellation = TestContext.Current.CancellationToken;
        var (status, report, errors) = await Script([Earlier, Later, "--release", "0.12.2"], cancellation);

        Assert.Equal((1, ""), (status, errors));
        Assert.EndsWith("\n0.12.2 is a patch release after 0.12.1, so it can only fix things. Call it 0.13.0.\n", report, StringComparison.Ordinal);
    }

    [Fact(Timeout = 300_000)]
    public async Task AllowsTheSameChangesInAMinorRelease() {
        var cancellation = TestContext.Current.CancellationToken;
        var (status, report, errors) = await Script([Earlier, Later, "--release", "0.13.0"], cancellation);

        Assert.Equal((0, ""), (status, errors));
        Assert.Contains("- `RANDOM` was `( -- u )` and is now `( u1 -- u2 )`, which Upgrading covers under Random numbers.\n", report, StringComparison.Ordinal);
        Assert.Contains("- `CHOOSE`, which Upgrading covers under Random numbers.\n", report, StringComparison.Ordinal);
        Assert.EndsWith("\n0.13.0 can carry these changes, since it's a minor release after 0.12.1.\n", report, StringComparison.Ordinal);
    }

    [Fact(Timeout = 300_000)]
    public async Task NeedsAnEntryInUpgradingForEachBreak() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(NeedsAnEntryInUpgradingForEachBreak));
        var guide = await File.ReadAllTextAsync(Path.Combine(Suite.Root, "Docs", "Upgrading.md"), cancellation);
        var start = guide.IndexOf("### Random numbers", StringComparison.Ordinal);
        var end = guide.IndexOf("\n### ", start, StringComparison.Ordinal) + 1;
        var upgrading = Path.Combine(workspace, "Upgrading.md");

        await File.WriteAllTextAsync(upgrading, guide.Remove(start, end - start), cancellation);

        var (status, report, errors) = await Script([Earlier, Later, "--release", "0.13.0", "--upgrading", upgrading], cancellation);

        Assert.Equal((1, ""), (status, errors));
        Assert.Contains("- `CHOOSE`, with no entry in Upgrading.\n", report, StringComparison.Ordinal);
        Assert.Contains("- `SEED`, with no entry in Upgrading.\n", report, StringComparison.Ordinal);
        Assert.Contains("- `ACOS`, which Upgrading covers under Floating point.\n", report, StringComparison.Ordinal);
        Assert.Contains("\n2 changes that break programs have no entry in Upgrading.md.", report, StringComparison.Ordinal);
    }

    [Fact(Timeout = 300_000)]
    public async Task LetsAPatchReleaseChangeOnlyHelp() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(LetsAPatchReleaseChangeOnlyHelp));
        var reworded = Path.Combine(workspace, "0.12.3.txt");
        var inventory = await File.ReadAllTextAsync(Later, cancellation);

        Assert.Contains("\tLeaves a random number from 0 up to u1, not including u1 itself.\n", inventory, StringComparison.Ordinal);

        await File.WriteAllTextAsync(
            reworded,
            inventory
                .Replace("inventory 1 0.12.2\n", "inventory 1 0.12.3\n", StringComparison.Ordinal)
                .Replace("\tLeaves a random number from 0 up to u1, not including u1 itself.\n", "\tLeaves a random number below u1.\n", StringComparison.Ordinal),
            cancellation
        );

        var expected = """
            ## Changes since 0.12.2

            Comparing 0.12.3 with 0.12.2.

            ### For a person to review

            - `RANDOM`'s help began "Leaves a random number from 0 up to u1, not including u1 itself." and now begins "Leaves a random number below u1."

            """;

        Assert.Equal((0, expected.ReplaceLineEndings("\n"), ""), await Script([Later, reworded, "--release", "0.12.3"], cancellation));
    }

    [Fact(Timeout = 300_000)]
    public async Task KeepsAdditionsOutOfAPatchRelease() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(KeepsAdditionsOutOfAPatchRelease));
        var extended = Path.Combine(workspace, "0.12.3.txt");
        var inventory = await File.ReadAllTextAsync(Later, cancellation);

        await File.WriteAllTextAsync(
            extended,
            inventory.Replace("inventory 1 0.12.2\n", "inventory 1 0.12.3\n", StringComparison.Ordinal) + "word\tFORTH HALVE\t( n1 -- n2 )\tplace=standard-library\t\tHalves n1.\n",
            cancellation
        );

        var expected = """
            ## Changes since 0.12.2

            Comparing 0.12.3 with 0.12.2.

            ### Added

            - 1 word: `HALVE`.

            0.12.3 is a patch release after 0.12.2, so it can only fix things. Call it 0.13.0.

            """;

        Assert.Equal((1, expected.ReplaceLineEndings("\n"), ""), await Script([Later, extended, "--release", "0.12.3"], cancellation));

        var (status, report, errors) = await Script([Later, extended, "--release", "0.13.0"], cancellation);

        Assert.Equal((0, ""), (status, errors));
        Assert.EndsWith("\n0.13.0 can carry these changes, since it's a minor release after 0.12.2.\n", report, StringComparison.Ordinal);
        Assert.EndsWith("\nThese changes make the next release 0.13.0 at least.\n", (await Script([Later, extended], cancellation)).Output, StringComparison.Ordinal);
    }

    [Fact(Timeout = 300_000)]
    public async Task ReadsWhatABuildPromises() {
        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(nameof(ReadsWhatABuildPromises));
        var (status, inventory, errors) = await Script(["--inventory", Path.Combine(AppContext.BaseDirectory, "ians-forth")], cancellation);
        var saved = Path.Combine(workspace, "build.txt");

        Assert.Equal(0, status);
        Assert.Contains("Reading ", errors, StringComparison.Ordinal);
        Assert.StartsWith("inventory 1 unreleased\n", inventory, StringComparison.Ordinal);
        Assert.Contains("\nword\tFORTH DUP\t( x -- x x )\tplace=core-language immediate=no compile-only=no waits=no lifetime=none\t\tCopies the top item on the stack.\n", inventory, StringComparison.Ordinal);
        Assert.Contains("\nword\tFORTH IF\t( flag -- )\tplace=core-language immediate=yes compile-only=yes waits=no lifetime=none\t\t", inventory, StringComparison.Ordinal);
        Assert.Contains("\nword\tFORTH ALLOCATE\t( u -- addr ior )\tplace=core-language immediate=no compile-only=no waits=no lifetime=caller:FREE\tthrows=-59\t", inventory, StringComparison.Ordinal);
        Assert.Contains("\nword\tturtle FORWARD\t( n -- )\tplace=package:turtle\t\t", inventory, StringComparison.Ordinal);
        Assert.Contains("\noption\tians-forth --test FILE:LINE\t\t\t\t", inventory, StringComparison.Ordinal);
        Assert.Contains("\nerror\t-13\t\t\t\tUndefined word.\n", inventory, StringComparison.Ordinal);
        Assert.Contains("\nexit\t--frobnicate\t2\t\t\t\n", inventory, StringComparison.Ordinal);
        Assert.Contains("\njson\t--test tests[].seed\tstring\t\t\t\n", inventory, StringComparison.Ordinal);
        Assert.Contains("\nmcp\tdescribe_word input name\tstring required\t\t\t\n", inventory, StringComparison.Ordinal);

        await File.WriteAllTextAsync(saved, inventory, cancellation);

        var (compared, report, problems) = await Script([Later, saved], cancellation);

        Assert.Equal((0, ""), (compared, problems));
        Assert.StartsWith("## Changes since 0.12.2\n\nComparing this build with 0.12.2.\n", report, StringComparison.Ordinal);
        Assert.Contains("\n- `words[].immediate` in `--help`'s document.\n", report, StringComparison.Ordinal);
        Assert.Contains("\n- `words[].lifetime.release` in `--help`'s document.\n", report, StringComparison.Ordinal);
    }

    private static async Task<(int Status, string Output, string Errors)> Script(string[] arguments, CancellationToken cancellation) {
        var start = new ProcessStartInfo("dotnet", ["run", "CompareReleases.cs", "--", .. arguments]) {
            WorkingDirectory = Suite.Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment.Remove("GITHUB_ACTIONS");
        start.Environment.Remove("GITHUB_STEP_SUMMARY");

        using var script = Process.Start(start)!;
        var output = script.StandardOutput.ReadToEndAsync(cancellation);
        var errors = script.StandardError.ReadToEndAsync(cancellation);

        await script.WaitForExitAsync(cancellation);

        return (script.ExitCode, await output, (await errors).Trim());
    }
}
