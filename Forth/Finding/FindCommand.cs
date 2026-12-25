using static Forth.Interpreter;

namespace Forth;

internal static class FindCommand {
    public const int Shown = 20;

    private const string Json = "--json";
    private const string Markdown = "--markdown";

    public static string[]? Parse(string[] arguments, out bool json, out bool markdown) {
        var own = Own(arguments).Where(index => arguments[index] is Json or Markdown).ToHashSet();
        var rest = arguments.Where((_, index) => !own.Contains(index)).ToArray();

        json = own.Any(index => arguments[index] == Json);
        markdown = own.Any(index => arguments[index] == Markdown);

        return own.Count > 0 || rest is ["--version"] or ["--help", ..] or ["--search", ..] or ["--words", ..] ? rest : null;
    }

    public static int Run(string[] arguments, bool json, bool markdown, Output output) {
        if (markdown) {
            return arguments switch {
                _ when json => Fail("Use --json or --markdown, not both.", null, output),
                ["--help", var name] => Help(name, null, output, markdown: true),
                ["--words", .. var set] when string.Join(' ', set).Trim() is { Length: > 0 } name => Set(name, null, output, markdown: true),
                _ => Fail("--markdown works with --help WORD and --words SET.", null, output),
            };
        }

        var report = json ? new JsonReport() : null;
        var status = arguments switch {
            ["--version"] => Version(report, output),
            ["--help"] => Options(report, output),
            ["--help", var name] => Help(name, report, output),
            ["--help", ..] => Options(report, output),
            ["--search", .. var text] when string.Join(' ', text).Trim() is { Length: > 0 } query => Find(query, report, output),
            ["--search", ..] => Fail("Usage: ians-forth --search TEXT", report, output),
            ["--words", .. var set] when string.Join(' ', set).Trim() is { Length: > 0 } name => Set(name, report, output),
            ["--words", ..] => Sets(report, output),
            ["--portability", .. var files] => PortabilityCommand.Run(files, report),
            _ => Fail("--json works with --version, --help, --search, --words and --portability.", report, output),
        };

        report?.Write(output);
        return status;
    }

    private static IEnumerable<int> Own(string[] arguments) {
        if (arguments.Length == 0) {
            yield break;
        }

        var running = arguments[0] is "--debug" or "--profile" or "--watch" or "-e" or "-n" || !arguments[0].StartsWith('-');

        for (var i = 0; i < arguments.Length; i++) {
            if (running && !arguments[i].StartsWith('-')) {
                yield break;
            }

            if (running && arguments[i] is "-e" or "-n") {
                i++;
                continue;
            }

            yield return i;
        }
    }

    private static int Version(JsonReport? report, Output output) {
        if (report is null) {
            output.WriteLine(Release.Current is { } release ? $"Ian's Forth {release}" : "Ian's Forth, built without a version");
            return 0;
        }

        report["sets"] = Catalog.BuiltIn.Concat(Catalog.Official).Select(set => (object?)set.Json()).ToList();
        report["options"] = Usage.Json();
        
        return 0;
    }

    private static int Options(JsonReport? report, Output output) {
        if (report is null) {
            output.WriteLine(Usage.Text);
        }
        else {
            report["options"] = Usage.Json();
        }

        return 0;
    }

    private static int Help(string name, JsonReport? report, Output output, bool markdown = false) {
        var shelf = new Shelf();
        var record = shelf.Find(name);

        if (record is not null) {
            if (markdown) {
                IEnumerable<WordRecord> own = record.Layer == Layers.Package
                    ? shelf.Project.Where(set => set.Package == record.Package).SelectMany(set => set.Words)
                    : [];

                output.Write(ReferencePage.Entry(record, record.Help, Link(shelf, own)));
            }
            else if (report is null) {
                output.WriteWrapped(record.Help);
            }
            else {
                report["words"] = Records(shelf.Checked([record]));
                report["suggestions"] = new List<object?>();
                shelf.Warn(report);
            }

            return 0;
        }

        var near = Suggestions.Near(name, shelf.Names, candidate => candidate.Name).Select(shelf.Record).ToList();
        var unknown = Errors.Unknown(name);

        if (report is null) {
            shelf.Warn(output);
            ReportError(output, unknown.Message, suggestion: Suggestions.Sentence(near.Select(match => Suggestions.Cased(name, match.Name) + match.Where)) ?? (name.StartsWith("--", StringComparison.Ordinal) ? "ians-forth --help lists the command line's options." : $"Try ians-forth --search {Quoted(name)}, which looks through the help as well as the names."));
        }
        else {
            report["words"] = new List<object?>();
            report["suggestions"] = Records(shelf.Checked(near));
            shelf.Warn(report);
            report.Error(unknown.Message, unknown.Code.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return 1;
    }

    private static int Find(string text, JsonReport? report, Output output) {
        var shelf = new Shelf();
        var found = Search.Find(text, shelf.All);

        if (report is not null) {
            report["query"] = text;
            report["total"] = new JsonNumber(found.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            report["words"] = Records(shelf.Checked([.. found.Take(Shown)]));
            shelf.Warn(report);

            if (found.Count == 0) {
                report.Error($"No words match {text}.");
                return 1;
            }

            return 0;
        }

        shelf.Warn(output);

        if (found.Count == 0) {
            ReportError(output, $"No words match {text}.");
            return 1;
        }

        foreach (var record in found.Take(Shown)) {
            output.WriteLine($"{record.Line1}{(record.About.Length > 0 ? $"  {record.About}" : "")}{record.Where}");
        }

        if (found.Count > Shown) {
            output.WriteLine($"And {found.Count - Shown} more.");
        }

        return 0;
    }

    private static int Sets(JsonReport? report, Output output) {
        var shelf = new Shelf();
        var sets = shelf.Sets;

        if (report is not null) {
            report["sets"] = sets.Select(set => (object?)set.Json()).ToList();
            shelf.Warn(report);
            return 0;
        }

        var width = sets.Max(set => set.Label.Length) + 2;
        var first = true;

        foreach (var group in sets.GroupBy(set => set.Layer)) {
            if (!first) {
                output.WriteLine("");
            }

            first = false;
            output.WriteLine(Layers.Heading(group.Key));

            foreach (var set in group) {
                var count = set.Words.Count == 1 ? "1 word" : $"{set.Words.Count} words";

                output.WriteLine($"    {set.Label.PadRight(width)}{(set.Problem is null ? count : set.Problem)}".TrimEnd());
            }
        }

        return 0;
    }

    private static int Set(string name, JsonReport? report, Output output, bool markdown = false) {
        var shelf = new Shelf();
        var set = shelf.Sets.FirstOrDefault(set => set.Named(name)) ?? PackageReader.Own(name);

        if (set is null || set.Problem is not null) {
            var near = set is null ? Suggestions.Near(name, shelf.Sets, candidate => candidate.Name) : [];
            var message = set?.Problem ?? $"Unable to recognize the word set {name}.";

            if (report is null) {
                if (set is null) {
                    shelf.Warn(output);
                }

                ReportError(output, message, suggestion: Suggestions.Sentence(near.Select(match => Suggestions.Cased(name, match.Name))) ?? (set is null ? "ians-forth --words lists the word sets." : null));
            }
            else {
                report["set"] = set?.Json();
                report["words"] = new List<object?>();
                report["suggestions"] = near.Select(match => (object?)match.Json()).ToList();

                if (set is null) {
                    shelf.Warn(report);
                }

                report.Error(message, set?.Code);
            }

            return 1;
        }

        if (report is not null) {
            report["set"] = set.Json();
            report["words"] = Records(shelf.Checked(set.Words));
            report["suggestions"] = new List<object?>();
            shelf.Warn(report);
            return 0;
        }

        if (markdown) {
            output.Write(ReferencePage.Write(set, Link(shelf, set.Layer == Layers.Package ? set.Words : [])));
            return 0;
        }

        foreach (var record in set.Words) {
            output.WriteLine(record.Line1);
        }

        return 0;
    }

    private static Func<string, string?> Link(Shelf shelf, IEnumerable<WordRecord> own) {
        var names = own.Select(record => record.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return name => names.Contains(name) ? null : shelf.Find(name)?.Reference;
    }

    private static int Fail(string message, JsonReport? report, Output output) {
        if (report is null) {
            ReportError(output, message);
        }
        else {
            report.Error(message);
        }

        return 1;
    }

    private static List<object?> Records(IEnumerable<WordRecord> records) =>
        [.. records.Select(record => (object?)record.Json())];

    private static string Quoted(string text) =>
        $"'{text.Replace("'", "'\\''")}'";
}
