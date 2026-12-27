using System.Diagnostics;
using System.IO.Compression;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;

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
    public Task Application(string name) =>
        Run(Path.Combine(Folder, name), TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Applications))]
    public Task FormattedApplication(string name) =>
        Run(Formatted.Copy(Path.Combine(Folder, name)), TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Applications))]
    public async Task ChecksWithoutWarnings(string name) {
        var cancellation = TestContext.Current.CancellationToken;
        var folder = Path.Combine(Folder, name);
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.ArgumentList.Add("--check");

        foreach (var file in Directory.GetFiles(folder, "*.fth").Select(Path.GetFileName).Where(file => file != "project.fth").Order()) {
            start.ArgumentList.Add(file!);
        }

        using var forth = Process.Start(start)!;

        try {
            forth.StandardInput.Close();

            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await forth.WaitForExitAsync(cancellation);

            Assert.Equal((0, "", ""), (forth.ExitCode, await output, await errors));
        }
        finally {
            forth.Kill();
        }
    }

    private static async Task Run(string folder, CancellationToken cancellation) {
        var name = Path.GetFileName(folder);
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
    public async Task WeatherStationStopsInOrderOnSigterm() {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Uses pseudo-terminals.");

        var cancellation = TestContext.Current.CancellationToken;
        using var pair = new SerialPair();
        var board = new Interpreter(new Output(new StringWriter()), new Input(TextReader.Null));

        await Board($"""
            REQUIRE serial
            S" {pair.Second}" 9600 OPEN-SERIAL VALUE WIRES
            : ASKED ( -- )  PAD 80 WIRES READ-LINE THROW 2DROP ;
            : ANSWER ( -- )  ASKED  S" 71" WIRES WRITE-LINE THROW ;
            """
        );

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(ExampleTests), nameof(WeatherStationStopsInOrderOnSigterm)));
        var data = Path.Combine(workspace, "readings");

        var start = new ProcessStartInfo(
            Path.Combine(AppContext.BaseDirectory, "ians-forth"),
            ["weather.fth", "--stations", $"garden={pair.First}", "--every", "1s", "--port", "0", "--data", data]
        ) {
            WorkingDirectory = Path.Combine(Folder, "weather"),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.Environment["XDG_CONFIG_HOME"] = Path.Combine(workspace, ".config");

        using var forth = Process.Start(start)!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var serving = await forth.StandardError.ReadLineAsync(cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(10), cancellation) ?? "";
            var errors = forth.StandardError.ReadToEndAsync(cancellation);
            var port = Regex.Match(serving, @" INFO Serving port=(\d+)$").Groups[1].Value;

            Assert.NotEqual("", port);

            await Board("ANSWER ANSWER ASKED");

            using var http = new HttpClient();
            using var stations = JsonDocument.Parse(await http.GetStringAsync($"http://localhost:{port}/readings.json", cancellation));
            var page = await http.GetStringAsync($"http://localhost:{port}/", cancellation);

            using (var kill = Process.Start("kill", ["-TERM", forth.Id.ToString()])!) {
                await kill.WaitForExitAsync(cancellation);
            }

            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            var saved = Directory.GetFiles(data, "*.csv.gz").Single();
            var garden = stations.RootElement.GetProperty("stations").EnumerateArray().Single();

            Assert.Equal((0, ""), (forth.ExitCode, await output));
            Assert.Equal(
                [
                    $"INFO Serving port={port}",
                    "INFO Reading station=garden humidity=71",
                    "INFO Reading station=garden humidity=71",
                    "INFO Answered task=DASHBOARD method=GET path=/readings.json status=200",
                    "INFO Answered task=DASHBOARD method=GET path=/ status=200",
                    $"INFO Saved readings=2 file={saved}",
                    "INFO Stopped readings=2 reason=signal signal=15",
                ],
                (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Prepend(serving).Select(line => line[(line.IndexOf(' ') + 1)..])
            );
            Assert.Equal("garden", garden.GetProperty("name").GetString());
            Assert.Equal(71, garden.GetProperty("latest").GetProperty("humidity").GetInt32());
            Assert.Equal([71, 71], garden.GetProperty("recent").EnumerateArray().Select(reading => reading.GetProperty("humidity").GetInt32()));
            Assert.Contains("<h2>garden</h2>", page, StringComparison.Ordinal);
            Assert.Contains("<p>71% at ", page, StringComparison.Ordinal);

            using var gunzip = new StreamReader(new GZipStream(File.OpenRead(saved), CompressionMode.Decompress));
            var rows = (await gunzip.ReadToEndAsync(cancellation)).Split('\n', StringSplitOptions.RemoveEmptyEntries);

            Assert.Equal("time,station,humidity", rows[0]);
            Assert.Equal(["garden,71", "garden,71"], rows[1..].Select(row => row[(row.IndexOf(',') + 1)..]));
        }
        finally {
            forth.Kill();
        }

        async Task Board(string code) =>
            Assert.IsType<Ok>((await Task.Run(() => board.Interpret(code), cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation)).Value);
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
