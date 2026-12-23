namespace Forth;

internal class Reader(Func<string, string[]?> open) {
    private readonly HashSet<string> reading = [];

    public Analysis Read(string path) {
        var full = Path.GetFullPath(path);
        var state = new State(new Output(TextWriter.Null), new Input(TextReader.Null), ["ians-forth", full], TextWriter.Null) { Main = full };
        var analysis = new Analysis(full, state);

        state.Warned = (message, name, file, line, column) => {
            var lines = analysis.Documents.TryGetValue(file, out var document) ? document.Lines : [];
            var start = Math.Max(0, column - 1);

            analysis.Diagnostics.Add(new(file, line - 1, start, End(lines, line - 1, start), Severity.Warning, message, name));
        };

        if (open(full) is { } text) {
            try {
                new Pass(this, analysis, full, text, false).Run();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException) {
                analysis.Diagnostics.Add(new(full, 0, 0, 0, Severity.Error, $"Internal error: {exception.Message}", Errors.Unsupported.ToString()));
            }
        }

        if (analysis.Guessing) {
            for (var i = 0; i < analysis.Diagnostics.Count; i++) {
                if (analysis.Diagnostics[i] is { Code: "-13" or "-14", Severity: Severity.Error } unknown) {
                    analysis.Diagnostics[i] = unknown with { Severity = Severity.Hint };
                }
            }
        }

        return analysis;
    }

    public string[]? Lines(string path) =>
        open(path);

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
}
