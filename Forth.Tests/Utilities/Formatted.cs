using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Forth.Tests;

public static partial class Formatted {
    private static readonly string[] Folders = ["forth-standard-test-suite/src", "Forth.Tests/Programs", "Forth.Tests/Supplemental"];

    private static readonly Lazy<string> Copies = new(Create);

    public static string Root => Copies.Value;

    public static string[] Arguments => [
        .. Folders,
        .. Directory.GetFiles(Path.Combine(Suite.Root, Folders[0]), "*", SearchOption.AllDirectories)
            .Where(path => Path.GetExtension(path) is ".fr" or ".fs")
            .Select(path => Path.GetRelativePath(Suite.Root, path))
            .Order(),
    ];

    public static string Copy(string original) =>
        Path.Combine(Root, Path.GetRelativePath(Suite.Root, original));

    public static string Relocate(string folder, string text) =>
        Location().Replace(text, match => {
            var original = Path.GetFullPath(match.Groups["file"].Value, folder);
            var copy = Copy(original);

            if (!File.Exists(original) || !File.Exists(copy)) {
                return match.Value;
            }

            var before = File.ReadAllLines(original);
            var after = File.ReadAllLines(copy);
            var line = int.Parse(match.Groups["line"].Value) - 1;
            var moved = 0;

            for (var row = 0; row < line && row < before.Length; row++) {
                if (moved < after.Length && Squeezed(before[row]).Equals(Squeezed(after[moved]), StringComparison.OrdinalIgnoreCase)) {
                    moved++;
                }
            }

            if (!match.Groups["column"].Success || line >= before.Length || moved >= after.Length) {
                return $"{match.Groups["file"].Value}:{moved + 1}{(match.Groups["column"].Success ? $":{match.Groups["column"].Value}" : "")}";
            }

            var position = int.Parse(match.Groups["column"].Value) - 1;
            var count = before[line].Take(position).Count(character => !char.IsWhiteSpace(character));
            var column = After(after[moved], count);

            if (position < before[line].Length && !char.IsWhiteSpace(before[line][position])) {
                while (column < after[moved].Length && char.IsWhiteSpace(after[moved][column])) {
                    column++;
                }
            }
            else {
                column += position - After(before[line], count);
            }

            return $"{match.Groups["file"].Value}:{moved + 1}:{column + 1}";
        });

    public static (int Status, string Output, string Errors) Run(string folder, string[] arguments, CancellationToken cancellation = default) {
        var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "ians-forth")) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments) {
            start.ArgumentList.Add(argument);
        }

        using var forth = Process.Start(start)!;
        using var stopping = cancellation.Register(() => forth.Kill());

        forth.StandardInput.Close();

        var output = forth.StandardOutput.ReadToEndAsync();
        var errors = forth.StandardError.ReadToEndAsync();

        forth.WaitForExit();

        return (forth.ExitCode, output.Result, errors.Result);
    }

    public static string WithoutCase(string errors) =>
        string.Join('\n', errors.Split('\n').Where(line => !line.EndsWith("[lowercase]", StringComparison.Ordinal)));

    public static (int Status, string Errors) WithoutCase((int Status, string Errors) run) {
        var kept = WithoutCase(run.Errors);
        var noted = kept.Split('\n').All(line => line.Length == 0 || line.Contains(": note: ", StringComparison.Ordinal));

        return (kept != run.Errors && noted ? 0 : run.Status, kept);
    }

    public static (int Status, string Output, string Errors) WithoutCase((int Status, string Output, string Errors) run) {
        var (status, errors) = WithoutCase((run.Status, run.Errors));

        return (status, run.Output, errors);
    }

    private static string Create() {
        var root = Suite.CreateWorkspace(nameof(Formatted));

        foreach (var folder in Folders) {
            Duplicate(Path.Combine(Suite.Root, folder), Path.Combine(root, folder));
        }

        var (code, _, errors) = Run(root, ["--format", .. Arguments]);

        return code == 0 ? root : throw new InvalidOperationException($"Formatting the copies failed: {errors}");
    }

    private static void Duplicate(string from, string to) {
        Directory.CreateDirectory(to);

        foreach (var file in Directory.GetFiles(from)) {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.GetDirectories(from).Where(folder => Path.GetFileName(folder) is not ("bin" or "obj"))) {
            Duplicate(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    private static string Squeezed(string line) =>
        string.Concat(line.Where(character => !char.IsWhiteSpace(character)));

    private static int After(string line, int count) {
        for (var position = 0; position < line.Length; position++) {
            if (count == 0) {
                return position;
            }

            if (!char.IsWhiteSpace(line[position])) {
                count--;
            }
        }

        return line.Length;
    }

    [GeneratedRegex(@"(?<file>[\w./-]*\.\w+):(?<line>\d+)(?::(?<column>\d+))?")]
    private static partial Regex Location();
}
