using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Forth.Tests;

[Collection(Suite.Shared)]
public partial class WeatherStationTests {
    [Fact(Timeout = 60_000)]
    public async Task WeatherStationStopsInOrderOnSigterm() {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Uses pseudo-terminals.");

        var cancellation = TestContext.Current.CancellationToken;
        using var pair = new SerialPair();
        var board = new Interpreter(new Output(new StringWriter()), new Input(TextReader.Null));

        async Task Board(string code) =>
            Assert.IsType<Ok>((await Task.Run(() => board.Interpret(code), cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation)).Value);

        await Board($"""
            REQUIRE serial
            S" {pair.Second}" 9600 OPEN-SERIAL VALUE WIRES
            : ASKED ( -- )  PAD 80 WIRES READ-LINE THROW 2DROP ;
            : ANSWER ( -- )  ASKED  S" 71" WIRES WRITE-LINE THROW ;
            """
        );

        var workspace = Suite.CreateWorkspace(Path.Combine(nameof(WeatherStationTests), nameof(WeatherStationStopsInOrderOnSigterm)));
        var data = Path.Combine(workspace, "readings");

        var start = new ProcessStartInfo(
            Path.Combine(AppContext.BaseDirectory, "ians-forth"),
            ["weather.fth", "--stations", $"garden={pair.First}", "--every", "1s", "--port", "0", "--data", data]
        ) {
            WorkingDirectory = Path.Combine(Suite.Root, "Examples/weather"),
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
            var port = MyRegex.Match(serving).Groups[1].Value;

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
    }

    [GeneratedRegex(@" INFO Serving port=(\d+)$")]
    private static partial Regex MyRegex { get; }
}
