using System.Diagnostics;

namespace Forth.Tests;

public class ExtendedSuite : IAsyncLifetime {
    public const string Runner = "Forth.Tests/Programs/runtests.fth";

    private static readonly string[] Plain = ["testingtest.fth"];

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    private readonly Dictionary<string, string> failures = [];

    public async ValueTask InitializeAsync() {
        WebServer.Start();

        var folder = Path.GetDirectoryName(Path.Combine(Suite.Root, Runner))!;
        var workspace = Suite.CreateWorkspace(nameof(ExtendedSuite));
        using var turns = new SemaphoreSlim(Environment.ProcessorCount);

        foreach (var (file, failed) in await Task.WhenAll(Suite.Files(Runner).Select(file => Assess(folder, workspace, turns, file)))) {
            if (failed.Count > 0) {
                failures[file] = string.Join(Environment.NewLine, failed);
            }
        }
    }

    public ValueTask DisposeAsync() {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }

    public void Check(string file) {
        if (failures.TryGetValue(file, out var failure)) {
            Assert.Fail(failure);
        }
    }

    private static async Task<(string File, List<string> Failed)> Assess(string folder, string workspace, SemaphoreSlim turns, string file) {
        await turns.WaitAsync();

        try {
            var path = Path.Combine(folder, file);
            var place = Directory.CreateDirectory(Path.Combine(workspace, file)).FullName;
            using var pair = OperatingSystem.IsLinux() ? new SerialPair() : null;
            var status = await Run(place, Plain.Contains(file) ? [path] : ["--test", path], pair);
            var output = await File.ReadAllTextAsync(Path.Combine(place, "output.txt"));
            var failed = Suite.FindFailures(path, Result.Ok, output);

            if (status is null) {
                failed.Add($"Did not finish within {Limit.TotalSeconds} seconds.");
            }
            else if (status != 0) {
                failed.AddRange(output.Split('\n').Where(line => line.Contains(": error: ", StringComparison.Ordinal)).Take(20));
                failed.Add($"Ended with exit status {status}.");
            }

            return (file, failed);
        }
        finally {
            turns.Release();
        }
    }

    private static async Task<int?> Run(string folder, string[] arguments, SerialPair? pair) {
        var program = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "ians-forth.exe" : "ians-forth");
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe") { Arguments = $"/d /s /c \"{string.Join(' ', ((string[])[program, .. arguments]).Select(argument => $"\"{argument}\""))} > output.txt 2>&1\"" }
            : new ProcessStartInfo("/bin/sh", ["-c", "exec \"$@\" > output.txt 2>&1", "sh", program, .. arguments]);

        start.WorkingDirectory = folder;
        start.RedirectStandardInput = true;
        start.Environment["TEST_OUTPUT"] = Path.Combine(folder, "output.txt");
        start.Environment["TEST_SERVERS"] = $"{WebServer.Port} {SecureServer.EchoPort} {SecureServer.WebPort}";

        if (pair is not null) {
            start.Environment["TEST_SERIAL_A"] = pair.First;
            start.Environment["TEST_SERIAL_B"] = pair.Second;
        }

        using var forth = Process.Start(start)!;
        using var limit = new CancellationTokenSource(Limit);

        forth.StandardInput.Close();

        try {
            await forth.WaitForExitAsync(limit.Token);

            return forth.ExitCode;
        }
        catch (OperationCanceledException) {
            forth.Kill(entireProcessTree: true);
            await forth.WaitForExitAsync();

            return null;
        }
    }
}
