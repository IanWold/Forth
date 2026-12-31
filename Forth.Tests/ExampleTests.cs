using System.Diagnostics;
using System.IO.Compression;
using System.Net.Sockets;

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

    [Fact(Timeout = 60_000)]
    public async Task ReadingsServiceAnswersAndStopsOnSigterm() {
        Assert.SkipUnless(OperatingSystem.IsLinux() || OperatingSystem.IsMacOS(), "Sends SIGTERM.");

        var cancellation = TestContext.Current.CancellationToken;
        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ExampleTests), nameof(ReadingsServiceAnswersAndStopsOnSigterm)));
        var data = Path.Combine(workspace, "readings");

        Directory.CreateDirectory(data);

        await using (var gzip = new StreamWriter(new GZipStream(File.Create(Path.Combine(data, "2026-12-14.csv.gz")), CompressionLevel.Optimal))) {
            await gzip.WriteAsync("time,station,humidity\n2026-12-14T09:30:00Z,garden,52\n2026-12-14T09:31:00Z,garden,59\n");
        }

        var start = new ProcessStartInfo(
            Path.Combine(AppContext.BaseDirectory, "ians-forth"),
            ["service.fth", "--port", "8793", "--data", data]
        ) {
            WorkingDirectory = Path.Combine(Folder, "service"),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.Environment["XDG_CONFIG_HOME"] = Path.Combine(workspace, ".config");

        using var forth = Process.Start(start)!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            using var client = new TcpClient();

            for (var tries = 0; !client.Connected; tries++) {
                try {
                    await client.ConnectAsync("localhost", 8793, cancellation);
                }
                catch (SocketException) when (tries < 100) {
                    await Task.Delay(50, cancellation);
                }
            }

            using var reader = new StreamReader(client.GetStream());
            await using var writer = new StreamWriter(client.GetStream()) { AutoFlush = true, NewLine = "\n" };

            await writer.WriteLineAsync("json latest");
            var answer = await reader.ReadLineAsync(cancellation);

            await writer.WriteLineAsync("quit");
            var rest = await reader.ReadToEndAsync(cancellation);

            using (var kill = Process.Start("kill", ["-TERM", forth.Id.ToString()])!) {
                await kill.WaitForExitAsync(cancellation);
            }

            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            Assert.Equal("""{"day":"2026-12-14","stations":[{"name":"garden","humidity":59,"time":"2026-12-14T09:31:00Z"}]}""", answer);
            Assert.Equal("", rest);
            Assert.Equal((0, ""), (forth.ExitCode, await output));
            Assert.Equal(
                [
                    "INFO Listening port=8793 connections=16",
                    "INFO Answered task=CONVERSE request=\"json latest\"",
                    "INFO Closed a connection task=CONVERSE reason=quit",
                    "INFO Stopped signal=15",
                ],
                (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line[(line.IndexOf(' ') + 1)..])
            );
        }
        finally {
            forth.Kill();
        }
    }
}
