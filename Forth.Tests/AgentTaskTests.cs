using System.Diagnostics;

namespace Forth.Tests;

public class AgentTaskTests {
    private static readonly string Folder = Path.Combine(Suite.Root, "AgentTasks");

    public static TheoryData<string> Tasks =>
        [.. Directory.GetDirectories(Folder).Select(path => Path.GetFileName(path)).Order()];

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Tasks))]
    public async Task SolutionPasses(string task) {
        var (status, output, errors) = await Test(task, "solution", TestContext.Current.CancellationToken);

        Assert.True(status == 0, output + errors);
        Assert.Matches(@"(?m)^\d+ tests? passed\.$", output);
    }

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Tasks))]
    public async Task StartFails(string task) {
        var (status, output, errors) = await Test(task, "start", TestContext.Current.CancellationToken);

        Assert.True(status != 0, output + errors);
    }

    private static async Task<(int Status, string Output, string Errors)> Test(string task, string files, CancellationToken cancellation) {
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(AgentTaskTests), task, files));
        var tests = Path.Combine(Folder, task, "tests");

        Copy(Path.Combine(Folder, task, files), workspace);
        Copy(tests, Path.Combine(workspace, "tests"));

        foreach (var name in (string[])["ians-forth.dll", "ians-forth.runtimeconfig.json", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(workspace, name));
        }

        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = workspace,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.ArgumentList.Add("--test");

        foreach (var file in Directory.GetFiles(tests, "*.fth").Order()) {
            start.ArgumentList.Add($"tests/{Path.GetFileName(file)}");
        }

        start.Environment["PATH"] = $"{AppContext.BaseDirectory}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";
        start.Environment["XDG_DATA_HOME"] = Directory.CreateDirectory(Path.Combine(workspace, ".home")).FullName;

        using var forth = Process.Start(start)!;

        try {
            forth.StandardInput.Close();

            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            return (forth.ExitCode, await output, await errors);
        }
        finally {
            forth.Kill(entireProcessTree: true);
        }
    }

    private static void Copy(string from, string to) {
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }
}
