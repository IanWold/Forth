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
    public Task Application(string name) =>
        Run(Path.Combine(Folder, name), TestContext.Current.CancellationToken);

    [Theory(Timeout = 120_000)]
    [MemberData(nameof(Applications))]
    public Task FormattedApplication(string name) =>
        Run(Formatted.Copy(Path.Combine(Folder, name)), TestContext.Current.CancellationToken);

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

        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth"), ["weather.fth", "--port", pair.First]) {
            WorkingDirectory = Path.Combine(Folder, "weather"),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var forth = Process.Start(start)!;

        try {
            var output = forth.StandardOutput.ReadToEndAsync(cancellation);
            var errors = forth.StandardError.ReadToEndAsync(cancellation);

            await Board("ANSWER ANSWER ASKED");

            using (var kill = Process.Start("kill", ["-TERM", forth.Id.ToString()])!) {
                await kill.WaitForExitAsync(cancellation);
            }

            await forth.WaitForExitAsync(cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            Assert.Equal((0, ""), (forth.ExitCode, await output));
            Assert.Equal(
                ["INFO Reading humidity=71", "INFO Reading humidity=71", "INFO Stopped readings=2 reason=signal signal=15"],
                (await errors).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line[(line.IndexOf(' ') + 1)..])
            );
        }
        finally {
            forth.Kill();
        }

        async Task Board(string code) =>
            Assert.IsType<Ok>((await Task.Run(() => board.Interpret(code), cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation)).Value);
    }
}
