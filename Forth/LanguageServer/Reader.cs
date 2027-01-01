using System.Text;

namespace Forth;

internal class Reader(Func<string, string[]?> open) {
    private const string Listed = "\\ Word list:";

    private readonly HashSet<string> reading = [];

    public Analysis Read(string path, CancellationToken cancellation = default, Scope? package = null) {
        var full = Path.GetFullPath(path);
        var state = new State(new Output(TextWriter.Null), new Input(TextReader.Null), ["ians-forth", full], TextWriter.Null) { Main = full, Inspecting = true };
        var folder = Path.GetDirectoryName(full) ?? full;
        var project = Packages.FindProject(folder);
        var packages = project is not null ? Path.Combine(project, Packages.Folder) : Packages.UserFolder is { } user ? Path.Combine(user, Packages.Folder) : null;
        var analysis = new Analysis(full, state) {
            Cancellation = cancellation,
            Roots = [.. new[] { project ?? folder, packages }.OfType<string>().Select(root => Real(root))],
            Area = project is null ? $"the folder of {Path.GetFileName(full)}" : "the project's folder",
        };

        state.Warned = (message, name, file, line, column) => {
            if (file is null) {
                return;
            }

            var lines = analysis.Documents.TryGetValue(file, out var document) ? document.Lines : [];
            var start = Math.Max(0, column - 1);

            analysis.Diagnostics.Add(new(file, line - 1, start, End(lines, line - 1, start), Severity.Warning, message, name));
        };

        if (package is null && project is not null && Refused(state, Path.Combine(project, Project.FileName)) is { } refused) {
            analysis.Diagnostics.Add(refused);
        }

        if (open(full) is { } text) {
            try {
                if (package is null && Manifest.Names(full)) {
                    new Manifest(analysis, full, text).Run();
                }
                else if (package is null) {
                    if (Extended(state, full, text) is { } list) {
                        state.SetOrder([list, .. state.Order]);
                    }

                    new Pass(this, analysis, full, text, null).Run();
                }
                else {
                    state.PackageScopes[package.Root] = package;

                    Packages.Load(state, new(full, false, package.Root), () => {
                        new Pass(this, analysis, full, text, package.Name).Run();
                        state.Stack.Clear();
                        return Result.Ok;
                    });
                }
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) {
            }
            catch (Exception exception) when (exception is not (OutOfMemoryException or OperationCanceledException)) {
                analysis.Complete = false;
                analysis.Diagnostics.Add(new(full, 0, 0, 0, Severity.Error, $"Internal error: {exception.Message}", Errors.Unsupported.ToString()));
            }
        }

        return analysis;
    }

    private static WordList? Extended(State state, string path, string[] lines) {
        var name = Path.GetFileNameWithoutExtension(path);
        var listed = lines.TakeWhile(line => line.StartsWith('\\')).FirstOrDefault(line => line.StartsWith(Listed, StringComparison.Ordinal))?[Listed.Length..].Trim();

        return Path.GetFileName(Path.GetDirectoryName(path)) == name && FirstParty.IsPackage(name) && FirstParty.List(name) is { } list && list.Equals(listed, StringComparison.OrdinalIgnoreCase)
            ? state.WordLists.First(candidate => candidate.Name == list)
            : null;
    }

    public string[]? Lines(string path) =>
        open(path);

    private Diagnostic? Refused(State state, string path) {
        if (open(path) is not { } lines) {
            return null;
        }

        var (manifest, _) = Project.Read(state, new MemoryStream(Encoding.UTF8.GetBytes(string.Join('\n', lines))), path, Path.GetDirectoryName(path)!, problem: _ => { });
        var (line, column) = (manifest.NeedsAt.Line - 1, manifest.NeedsAt.Column - 1);

        return Project.Refusal(Project.FileName, manifest.Needs, state.Version) is string refusal
            ? new(path, line, column, End(lines, line, column), Severity.Error, $"ians-forth: {refusal}", Errors.NewerVersion.ToString())
            : null;
    }

    public bool Enter(string path) =>
        reading.Add(path);

    public void Leave(string path) =>
        reading.Remove(path);

    public static int End(string[] lines, int line, int start) {
        if (line < 0 || line >= lines.Length) {
            return start;
        }

        var text = lines[line];
        var end = Math.Min(start, text.Length);

        while (end < text.Length && text[end] > ' ') {
            end++;
        }

        return end;
    }

    public static string[] Split(string text) =>
        text.Split('\n').Select(line => line.EndsWith('\r') ? line[..^1] : line).ToArray();

    public static string Real(string path) {
        try {
            return Real(Path.GetFullPath(path), 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
            return Path.GetFullPath(path);
        }
    }

    private static string Real(string full, int hops) {
        var root = Path.GetPathRoot(full) ?? "";
        var parts = full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        var real = root;

        for (var i = 0; i < parts.Length; i++) {
            var next = Path.Combine(real, parts[i]);

            if (hops < 40 && new FileInfo(next).LinkTarget is { } target) {
                return Real(Path.GetFullPath(Path.Combine([Path.GetFullPath(target, real), .. parts[(i + 1)..]])), hops + 1);
            }

            real = next;
        }

        return real;
    }
}
