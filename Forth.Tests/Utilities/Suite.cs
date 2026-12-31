using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Forth.Tests;

[CollectionDefinition(Suite.Alone, DisableParallelization = true)]
public class RunsAlone;

[CollectionDefinition(Suite.Sleeps, DisableParallelization = true)]
public class SleepsAlone;

public class StandardCoreSuite() : Suite(Runner) {
    public const string Runner = "forth-standard-test-suite/src/runtests.fth";
}

public class StandardFloatSuite() : Suite(Runner, null, Adapted) {
    public const string Runner = "forth-standard-test-suite/src/fp/runfptests.fth";

    public const string Adapted = "fpio-test.4th";
}

public class ExtendedSuite() : Suite(Runner) {
    public const string Runner = "Forth.Tests/Programs/runtests.fth";
}

public class SupplementalSuite() : Suite(Runner) {
    public const string Runner = "Forth.Tests/Supplemental/runtests.fth";
}

public class FormattedCoreSuite() : Suite(StandardCoreSuite.Runner, Formatted.Root);

public class FormattedFloatSuite() : Suite(StandardFloatSuite.Runner, Formatted.Root, StandardFloatSuite.Adapted);

public class FormattedSupplementalSuite() : Suite(SupplementalSuite.Runner, Formatted.Root);

public abstract partial class Suite {
    public const string Shared = "Shares the test process's working folder, standard error, callback pool and signal handlers";

    public const string Alone = "Sets environment variables that the programs other tests start would read";

    public const string Sleeps = "Sleeps in C, which the end of a program that another test started cuts short";

    public static readonly string Root = Path.GetFullPath("../../../..", AppContext.BaseDirectory);

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, string> failures;

    protected Suite(string runner, string? root = null, params string[] apart) {
        WebServer.Start();
        SerialPair.Share();
        failures = Assess(Path.Combine(root ?? Root, runner), GetType().Name, apart);
    }

    public static IEnumerable<string> Files(string runner) =>
        Included().Matches(File.ReadAllText(Path.Combine(Root, runner))).Select(match => match.Groups["file"].Value);

    public void Check(string file) {
        if (failures.TryGetValue(file, out var failure)) {
            Assert.Fail(failure);
        }
    }

    internal static Dictionary<string, string> Assess(string runner, string workspace, params string[] apart) {
        var previous = Environment.CurrentDirectory;

        Environment.CurrentDirectory = CreateWorkspace(workspace);

        try {
            return Run(runner, apart);
        }
        finally {
            Environment.CurrentDirectory = previous;
        }
    }

    internal static void EndProgram(Interpreter interpreter) =>
        interpreter.End(interpreter.AwaitTasks(Errors.Thrown(Errors.UserInterrupt)));

    internal static List<string> FindFailures(string path, Result result, string output) {
        var failed = Failed().Matches(output).Select(match => match.Value.Trim()).ToList();

        if (result is Error error) {
            failed.Add(error.Message);
        }
        else if (Ending().Match(File.ReadAllText(path)) is { Success: true } ending && !output.Contains(ending.Groups["message"].Value.Trim())) {
            failed.Add("Stopped before the end of the file.");
        }

        return failed;
    }

    public static string ExampleTime(string output) =>
        Time().Replace(output, time =>
            DateTime.TryParseExact(time.Value, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed) && Math.Abs((parsed - DateTime.UtcNow).TotalMinutes) < 10
            ? "2026-12-14T09:30:00Z"
            : time.Value
        );

    public static string CreateWorkspace(string name) {
        var workspace = Path.Combine(AppContext.BaseDirectory, "workspace", name);

        if (Directory.Exists(workspace)) {
            Directory.Delete(workspace, recursive: true);
        }

        return Directory.CreateDirectory(workspace).FullName;
    }

    public static string Versioned(string folder, string version) {
        var copy = Directory.CreateDirectory(Path.Combine(folder, $"ians-forth-{version}")).FullName;
        var host = OperatingSystem.IsWindows() ? "ians-forth.exe" : "ians-forth";
        var config = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ians-forth.runtimeconfig.json")))!;

        foreach (var name in (string[])[host, "ians-forth.dll", "ians-forth.deps.json"]) {
            File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(copy, name));
        }

        config["runtimeOptions"]!["configProperties"]!["IansForth.Release"] = version;
        File.WriteAllText(Path.Combine(copy, "ians-forth.runtimeconfig.json"), config.ToJsonString());

        return Path.Combine(copy, host);
    }

    private static Dictionary<string, string> Run(string runner, string[] apart) {
        var folder = Path.GetDirectoryName(runner)!;
        Dictionary<string, string> failures = [];
        
        using var writer = new StreamWriter("output.txt") { AutoFlush = true };
        using var reader = new StreamReader(File.Open("output.txt", FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
        
        var interpreter = new Interpreter(new Output(writer), new Input(new StringReader("Text for ACCEPT to read\n")), errors: writer);
        interpreter.CheckLifetimes();
        string? stuck = null;

        foreach (var file in Files(runner).Except(apart)) {
            if (stuck is not null) {
                failures[file] = $"Not run, because {stuck} did not finish.";
                continue;
            }

            var path = Path.Combine(folder, file);
            var included = Task.Run(() => interpreter.Include(path));

            if (!included.Wait(Limit)) {
                failures[file] = $"Did not finish within {Limit.TotalSeconds} seconds.";
                stuck = file;

                continue;
            }

            var failed = FindFailures(path, included.Result, reader.ReadToEnd());

            if (failed.Count > 0) {
                failures[file] = string.Join(Environment.NewLine, failed);
            }
        }

        if (stuck is null) {
            Task.Run(() => EndProgram(interpreter)).Wait(Limit);
        }

        return failures;
    }

    [GeneratedRegex("""^S" (?<file>[^"]+)"\s+INCLUDED""", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex Included();

    [GeneratedRegex(@"^(.*?: )?(INCORRECT .*RESULT|(WRONG )?NUMBER OF .*RESULTS|FOR-ALL FAILED|Error #|.*(FAILURE|DEFECT|FLAW)s +(encountered|discovered) = [1-9]).*", RegexOptions.Multiline)]
    private static partial Regex Failed();

    [GeneratedRegex(@"\.(MSG)?\( (?<message>[^)]*End of [^)]*)\)")]
    private static partial Regex Ending();

    [GeneratedRegex(@"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ")]
    private static partial Regex Time();
}
