using System.Text;

namespace Forth;

internal static class FormatCommand {
    private static readonly string[] Extensions = [".fth", ".4th", ".forth"];
    private static readonly byte[] Mark = [0xEF, 0xBB, 0xBF];
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static int Run(string[] arguments) {
        var check = arguments is ["--check", ..];
        var paths = check ? arguments[1..] : arguments;
        var failed = false;
        var changed = false;

        if (paths.Length == 0) {
            if (Packages.FindProject(WorkingFolder.Current) is not { } project) {
                Fail($"There's no {Project.FileName} here or in a folder above, so use ians-forth --format FILE...");
                return 1;
            }

            paths = [project];
        }

        List<string> files = [];

        foreach (var path in paths) {
            if (!WorkingFolder.TryFull(path, out var full)) {
                Fail($"Unable to format {path}: {WorkingFolder.Deleted}");
                failed = true;
            }
            else if (File.Exists(full)) {
                files.Add(full);
            }
            else if (Directory.Exists(full)) {
                files.AddRange(Walk(full));
            }
            else {
                Fail($"File not found: {path}");
                failed = true;
            }
        }

        foreach (var file in files.Distinct()) {
            if (Read(file) is not var (lines, endings, marked)) {
                failed = true;
                continue;
            }

            var formatted = Format(file, lines);

            if (formatted is null) {
                Fail($"Unable to format {Words.Shown(file)}");
                failed = true;
                continue;
            }

            if (check) {
                Report(file, formatted);
                changed |= formatted.Changed;
                continue;
            }

            if (!formatted.Changed) {
                continue;
            }

            try {
                File.WriteAllBytes(file, Bytes(formatted.Lines, endings, marked));
                Console.Out.WriteLine(Words.Shown(file));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                Fail($"Unable to write {Words.Shown(file)}: {exception.Message}");
                failed = true;
            }
        }

        return failed || changed ? 1 : 0;
    }

    public static Formatted? Format(string file, string[] lines) {
        var full = Path.GetFullPath(file);
        var analysis = new Reader(path => path == full ? lines : LanguageServer.Disk(path)).Read(full);

        return analysis.Documents.TryGetValue(full, out var document) ? Formatter.Format(analysis, document) : null;
    }

    private static IEnumerable<string> Walk(string folder) {
        var project = File.Exists(Path.Combine(folder, Project.FileName));

        foreach (var file in Directory.EnumerateFiles(folder).Where(file => Extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase)).Order(StringComparer.Ordinal)) {
            yield return file;
        }

        foreach (var inner in Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal)) {
            var name = Path.GetFileName(inner);

            if (name.StartsWith('.') || project && name == Packages.Folder || new DirectoryInfo(inner).LinkTarget is not null) {
                continue;
            }

            foreach (var file in Walk(inner)) {
                yield return file;
            }
        }
    }

    private static (string[] Lines, string[] Endings, bool Marked)? Read(string file) {
        byte[] bytes;

        try {
            if (new FileInfo(file).Length > LanguageServer.Largest) {
                Fail($"Unable to format {Words.Shown(file)}, since it's larger than 64 MiB.");
                return null;
            }

            bytes = File.ReadAllBytes(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            Fail($"Unable to read {Words.Shown(file)}: {exception.Message}");
            return null;
        }

        var marked = bytes.AsSpan().StartsWith(Mark);
        string text;

        try {
            text = Strict.GetString(bytes, marked ? Mark.Length : 0, bytes.Length - (marked ? Mark.Length : 0));
        }
        catch (DecoderFallbackException) {
            Fail($"Unable to format {Words.Shown(file)}, since it isn't UTF-8 text.");
            return null;
        }

        var (lines, endings) = Split(text);

        return (lines, endings, marked);
    }

    public static (string[] Lines, string[] Endings) Split(string text) {
        List<string> lines = [];
        List<string> endings = [];
        var start = 0;

        for (var i = 0; i <= text.Length; i++) {
            if (i < text.Length && text[i] != '\n') {
                continue;
            }

            var end = i;
            var ending = i < text.Length ? "\n" : "";

            if (end > start && text[end - 1] == '\r') {
                end--;
                ending = "\r" + ending;
            }

            lines.Add(text[start..end]);
            endings.Add(ending);
            
            start = i + 1;
        }

        return ([.. lines], [.. endings]);
    }

    private static byte[] Bytes(string?[] lines, string[] endings, bool marked) {
        var builder = new StringBuilder();

        for (var i = 0; i < lines.Length; i++) {
            if (lines[i] is { } line) {
                builder.Append(line).Append(endings[i]);
            }
        }

        var bytes = Strict.GetBytes(builder.ToString());

        return marked ? [.. Mark, .. bytes] : bytes;
    }

    private static void Report(string file, Formatted formatted) {
        var shown = Words.Shown(file);
        var changes = formatted.Changes.Select(change => (change.Line, change.Column, Text: $"{shown}:{change.Line + 1}:{change.Column}: {Theme.Paint("warning:", Role.Warning, Theme.OnErrors)} {change.Message} [{change.Code}]"));
        var notes = formatted.Left.Select(left => (Line: left.First, Column: 1, Text: $"{shown}:{left.First + 1}:1: {Theme.Paint("note:", Role.Faint, Theme.OnErrors)} Left as written{(left.Last > left.First ? $" through line {left.Last + 1}" : "")}, since {left.Reason}. [format]"));

        foreach (var (_, _, text) in changes.Concat(notes).OrderBy(message => message.Line).ThenBy(message => message.Column)) {
            Console.Error.WriteLine(text);
        }
    }

    private static void Fail(string message) =>
        Console.Error.WriteLine(Theme.Paint(message, Role.Error, Theme.OnErrors));
}
