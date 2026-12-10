using System.Text.RegularExpressions;

namespace Forth.Tests;

public class CoreSuite() : Suite("runtests.fth");

public class FloatSuite() : Suite("fp/runfptests.fth");

public abstract partial class Suite {
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "suite");
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, string> failures = [];

    protected Suite(string runner) {
        var previous = Environment.CurrentDirectory;
        Environment.CurrentDirectory = CreateWorkspace(runner);

        try {
            Run(runner);
        }
        finally {
            Environment.CurrentDirectory = previous;
        }
    }

    public static IEnumerable<string> Files(string runner) =>
        Included().Matches(File.ReadAllText(Path.Combine(Root, runner))).Select(match => match.Groups["file"].Value);

    public void Check(string file) {
        if (failures.TryGetValue(file, out var failure)) {
            Assert.Fail(failure);
        }
    }

    private static string CreateWorkspace(string runner) {
        var workspace = Path.Combine(AppContext.BaseDirectory, "workspace", Path.GetFileNameWithoutExtension(runner));
        
        if (Directory.Exists(workspace)) {
            Directory.Delete(workspace, recursive: true);
        }

        return Directory.CreateDirectory(workspace).FullName;
    }

    private void Run(string runner) {
        var folder = Path.GetDirectoryName(Path.Combine(Root, runner))!;
        var writer = new StringWriter();
        var interpreter = new Interpreter(new Output(writer), new Input(new StringReader("Text for ACCEPT to read\n")));
        string? stuck = null;

        foreach (var file in Files(runner)) {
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

            var failed = FindFailures(path, included.Result, writer.ToString());

            if (failed.Count > 0) {
                failures[file] = string.Join(Environment.NewLine, failed);
            }

            writer.GetStringBuilder().Clear();
        }
    }

    private static List<string> FindFailures(string path, Result result, string output) {
        var failed = Failed().Matches(output).Select(match => match.Value.Trim()).ToList();

        if (result is Error error) {
            failed.Add(error.Message);
        }
        else if (Ending().Match(File.ReadAllText(path)) is { Success: true } ending && !output.Contains(ending.Groups["message"].Value.Trim())) {
            failed.Add("Stopped before the end of the file.");
        }

        return failed;
    }

    [GeneratedRegex("""^S" (?<file>[^"]+)"\s+INCLUDED""", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex Included();

    [GeneratedRegex(@"^(INCORRECT .*RESULT|(WRONG )?NUMBER OF .*RESULTS|Error #|.*(FAILURE|DEFECT|FLAW)s +(encountered|discovered) = [1-9]).*", RegexOptions.Multiline)]
    private static partial Regex Failed();

    [GeneratedRegex(@"\.(MSG)?\( (?<message>[^)]*End of [^)]*)\)")]
    private static partial Regex Ending();
}
