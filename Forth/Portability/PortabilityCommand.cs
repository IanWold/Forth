using System.Globalization;

namespace Forth;

internal static class PortabilityCommand {
    private const string Differences = "https://ian.wold.guru/Forth/portability.html#differences-that-catch-code-out";

    public static int Run(string[] files, JsonReport? report = null) {
        if (files.Length == 0) {
            Fail("Usage: ians-forth --portability FILE...", report);
            return 2;
        }

        List<string> read = [];
        List<string> order = [];
        List<Finding> found = [];
        HashSet<string> places = [];
        var failed = false;
        var guessing = false;

        foreach (var file in files) {
            if (!WorkingFolder.TryFull(file, out var full)) {
                Fail($"Unable to read {file}: {WorkingFolder.Deleted}", report);
                failed = true;
                continue;
            }

            if (!File.Exists(full)) {
                Fail($"File not found: {file}", report);
                failed = true;
                continue;
            }

            var analysis = new Reader(LanguageServer.Disk).Read(full);

            if (!analysis.Documents.ContainsKey(Path.GetFullPath(full))) {
                Fail($"Unable to read {file}", report);
                failed = true;
                continue;
            }

            read.Add(file);

            guessing |= analysis.Guessing || !analysis.Complete;
            
            order.AddRange(analysis.Documents.Keys.Except(order));
            found.AddRange(Portability.Find(analysis).Where(finding => places.Add($"{finding.File}:{finding.Line}:{finding.Start}")));
        }

        found.Sort((one, other) => Compare(one, other, order));

        if (report is not null) {
            report["files"] = read.Cast<object?>().ToList();
            report["words"] = found.Select(finding => (object?)Json(finding)).ToList();
            report["complete"] = !guessing;
        }
        else if (read.Count > 0) {
            Report(read, found, guessing);
        }

        return failed || read.Count == 0 ? 1 : 0;
    }

    private static void Report(List<string> files, List<Finding> found, bool guessing) {
        var named = files switch {
            [var one] => one,
            [.. var others, var last] => $"{string.Join(", ", others)} and {last}",
            [] => "",
        };

        if (found.Count == 0) {
            Console.Out.WriteLine($"ians-forth found no words outside the Forth 2012 standard in {named}.");
        }
        else {
            Console.Out.WriteLine($"Words in {named} that aren't part of the Forth 2012 standard:");

            List<List<Finding>> group = [];

            foreach (var finding in found) {
                if (group is [[var first, ..], ..] && (first.Origin != finding.Origin || first.Package != finding.Package || first.Platform != finding.Platform)) {
                    Write(group);
                    group = [];
                }

                if (group is [.., [var word, ..] places] && word.Name.Equals(finding.Name, StringComparison.OrdinalIgnoreCase)) {
                    places.Add(finding);
                }
                else {
                    group.Add([finding]);
                }
            }

            Write(group);
        }

        Console.Out.WriteLine();

        if (guessing) {
            Console.Out.WriteLine("Some of the program can't be followed without running it, such as the words that its own defining words or EVALUATE make, so there may be more.");
        }

        Console.Out.WriteLine($"Behavior that the standard leaves to each system, such as the size of a cell, isn't in this report: {Differences}");
    }

    private static void Write(List<List<Finding>> words) {
        var first = words[0][0];
        var names = words.ConvertAll(places => places[0].Note is { } note ? $"{places[0].Name} ({note})" : places[0].Name);
        var width = names.Max(name => name.Length);

        Console.Out.WriteLine();
        Console.Out.WriteLine(first.Origin switch {
            Origin.IansForth => "Ian's Forth's own:",
            Origin.Gforth => "Gforth has them too:",
            Origin.Package => $"The {first.Package} package:",
            Origin.Platform when first.Package is not null => $"Tied to the platform through {first.Platform}, in the {first.Package} package:",
            Origin.Platform => $"Tied to the platform through {first.Platform}:",
            Origin.Tested => "Tested for with [DEFINED] or [UNDEFINED], so the program may define them where they're missing:",
            _ => "Not known without running the program:",
        });

        for (var i = 0; i < words.Count; i++) {
            Console.Out.WriteLine($"  {names[i].PadRight(width)}  {string.Join(", ", words[i].ConvertAll(finding => $"{Words.Shown(finding.File)}:{finding.Line + 1}:{finding.Start + 1}"))}");
        }
    }

    private static int Compare(Finding one, Finding other, List<string> order) {
        int[] differences = [
            one.Origin - other.Origin,
            string.CompareOrdinal(one.Package ?? one.Platform, other.Package ?? other.Platform),
            other.Loads.CompareTo(one.Loads),
            string.Compare(one.Name, other.Name, StringComparison.OrdinalIgnoreCase),
            order.IndexOf(one.File) - order.IndexOf(other.File),
            one.Line - other.Line,
            one.Start - other.Start,
        ];

        return differences.FirstOrDefault(difference => difference != 0);
    }

    private static OrderedDictionary<string, object?> Json(Finding finding) => new() {
        ["name"] = finding.Name,
        ["group"] = finding.Origin switch {
            Origin.IansForth => "ians-forth",
            Origin.Gforth => "gforth",
            Origin.Package => "package",
            Origin.Platform => "platform",
            Origin.Tested => "tested",
            _ => "unknown",
        },
        ["package"] = finding.Package,
        ["platform"] = finding.Platform,
        ["file"] = Words.Shown(finding.File),
        ["line"] = new JsonNumber((finding.Line + 1).ToString(CultureInfo.InvariantCulture)),
        ["column"] = new JsonNumber((finding.Start + 1).ToString(CultureInfo.InvariantCulture)),
        ["message"] = finding.Message,
    };

    private static void Fail(string message, JsonReport? report) {
        if (report is null) {
            Console.Error.WriteLine(Theme.Paint(message, Role.Error, Theme.OnErrors));
        }
        else {
            report.Error(message);
        }
    }
}
