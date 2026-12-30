using System.Globalization;
using System.Text;

namespace Forth;

internal class Manifest(Analysis analysis, string path, string[] lines) {
    private const string Missing = "missing-input";
    private const string Unlocked = "lockfile";

    private static readonly StringComparison Comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string folder = Path.GetDirectoryName(path)!;

    public static bool Names(string path) =>
        Path.GetFileName(path).Equals(Project.FileName, Comparison);

    public void Run() {
        var state = analysis.State;
        var document = new Document(path, lines, null);
        var words = state.CreateWordList();
        var reading = new Reading { Lines = true, Learns = false };

        foreach (var word in Project.Readable) {
            words.Add(word);
        }

        state.SetOrder([words]);
        analysis.Documents.TryAdd(path, document);

        for (var line = 0; line < lines.Length; line++) {
            document.Orders[line] = [words];
            document.Opens[line] = reading.Open;
            reading.Line = line;

            var marks = Highlighter.Scan(state, lines[line], reading);

            for (var i = 0; i < marks.Count; i++) {
                if (marks[i].Word is { } word) {
                    document.Uses[line].Add(new(line, marks[i].Start, marks[i].End, word));
                    marks[i] = marks[i] with { Word = null };
                }
            }

            document.Marks[line] = marks;
        }

        document.Opens[lines.Length] = reading.Open;

        var text = new MemoryStream(Encoding.UTF8.GetBytes(string.Join('\n', lines)));
        var (project, _) = Project.Read(state, text, path, folder, problem: error => Report(error.Opened!.Value.Line, error.Opened.Value.Column, Severity.Error, error.Message, error.Code.ToString(CultureInfo.InvariantCulture)));

        Inputs(project);
        Locks(project);
    }

    private void Inputs(Project project) {
        var main = project.Main is { } file ? Path.GetDirectoryName(Path.Combine(folder, file)) : null;

        foreach (var statement in project.Statements) {
            var (name, column) = (statement.Arguments[0], statement.Columns[0]);

            switch (statement.Directive) {
                case "MAIN" when !File.Exists(Path.Combine(folder, name)):
                    Report(statement.Line, column, Severity.Warning, $"MAIN: File not found: {name}", Missing);
                    break;

                case "EMBED" when !Matches(name, [main ?? folder, folder]):
                    Report(statement.Line, column, Severity.Warning, $"EMBED: No files match {name}.", Missing);
                    break;

                case "DEPENDS" when Packages.Absent(folder, new(name, statement.Arguments[1], statement.Arguments[2])):
                    Report(statement.Line, statement.Columns[1], Severity.Warning, $"DEPENDS: Folder not found: {statement.Arguments[1]}", Missing);
                    break;
            }
        }
    }

    private void Locks(Project project) {
        void Warn(Dependency dependency, string problem) {
            var statement = project.Statements.Find(statement => statement.Directive == "DEPENDS" && statement.Arguments[0] == dependency.Name)!;

            Report(statement.Line, statement.Columns[0], Severity.Warning, $"DEPENDS: {problem}", Unlocked);
        }

        if (project.Dependencies.Count == 0 || Installed()) {
            return;
        }

        try {
            Packages.Unready(folder, project.Dependencies, Warn);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            foreach (var dependency in project.Dependencies) {
                Warn(dependency, $"Unable to read {Packages.LockFile}: {exception.Message}");
            }
        }
    }

    private bool Installed() =>
        Packages.FindProject(Path.GetDirectoryName(folder)) is { } home
        && folder.StartsWith(Path.Combine(home, Packages.Folder) + Path.DirectorySeparatorChar, Comparison);

    private static bool Matches(string pattern, string[] roots) {
        try {
            foreach (var root in roots) {
                if (Directory.Exists(root) && Glob.Find(pattern, root, () => false).Count > 0) {
                    return true;
                }
            }

            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
            return true;
        }
    }

    private void Report(int line, int column, Severity severity, string message, string code) {
        var start = Math.Max(0, column - 1);

        analysis.Diagnostics.Add(new(path, line - 1, start, Reader.End(lines, line - 1, start), severity, message, code));
    }
}
