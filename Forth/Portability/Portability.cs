namespace Forth;

internal static class Portability {
    private const string Outside = "isn't part of the Forth 2012 standard";

    private static readonly Dictionary<string, string> Platforms = Tied();

    public static List<Finding> Find(Analysis analysis, string? only = null) {
        Dictionary<string, string?> packages = [];
        HashSet<Word> tested = new(ReferenceEqualityComparer.Instance);
        List<Finding> found = [];

        foreach (var document in analysis.Documents.Values.Where(document => document.Package is null)) {
            foreach (var uses in document.Uses) {
                tested.UnionWith(uses.Where(use => use.Tested).Select(use => use.Word));
            }
        }

        foreach (var (path, document) in analysis.Documents) {
            if (document.Package is not null || only is not null && path != only) {
                continue;
            }

            foreach (var (line, start, end, package) in document.Requires) {
                var platform = Platform(analysis, package, packages);
                var name = document.Lines[line][start..end];

                found.Add(platform is null
                    ? new(name, Origin.Package, path, line, start, end, $"{name} loads the {package} package, which {Outside}.", package, Loads: true)
                    : new(name, Origin.Platform, path, line, start, end, $"{name} loads the {package} package, which is tied to the platform through {platform}.", package, platform, Loads: true)
                );
            }

            foreach (var uses in document.Uses) {
                foreach (var use in uses) {
                    if (Of(analysis, use, path, packages, tested) is { } finding) {
                        found.Add(finding);
                    }
                }
            }
        }

        foreach (var diagnostic in analysis.Diagnostics) {
            if (diagnostic.Code == "-13" && (only is null || diagnostic.File == only) && analysis.Documents.TryGetValue(diagnostic.File, out var document) && document.Package is null) {
                found.Add(Unknown(document, diagnostic.File, diagnostic.Line, diagnostic.Start, diagnostic.End));
            }
        }

        foreach (var (path, document) in analysis.Documents) {
            if (document.Package is null && (only is null || path == only)) {
                found.AddRange(document.Elsewhere.Select(place => Unknown(document, path, place.Line, place.Start, place.End)));
            }
        }

        HashSet<string> places = [];

        return [.. found.Where(finding => places.Add($"{finding.File}:{finding.Line}:{finding.Start}"))];
    }

    private static Finding? Of(Analysis analysis, Use use, string path, Dictionary<string, string?> packages, HashSet<Word> tested) {
        var word = use.Word;

        if (use.Declares || use.Tested) {
            return null;
        }

        if (analysis.Defined.TryGetValue(word, out var symbol)) {
            if (!analysis.Documents.TryGetValue(symbol.File, out var home) || home.Package is not { } package) {
                return null;
            }

            var platform = Platform(analysis, package, packages);

            return tested.Contains(word) ? Tested(symbol.Name, path, use, null)
                : platform is null ? new(symbol.Name, Origin.Package, path, use.Line, use.Start, use.End, $"{symbol.Name} is in the {package} package, and {Outside}.", package)
                : new(symbol.Name, Origin.Platform, path, use.Line, use.Start, use.End, $"{symbol.Name} is tied to the platform through {platform}, in the {package} package, and {Outside}.", package, platform);
        }

        if (Highlighter.IsBuiltIn(word) && Standard.Contains(word.Name)) {
            return null;
        }

        var name = word.Name;

        if (!Words.Lists.Values.Any(list => list.TryGetValue(name, out var builtIn) && ReferenceEquals(builtIn, word))) {
            return new(name, Origin.Unknown, path, use.Line, use.Start, use.End, $"{name} isn't known without running the program.");
        }

        var gforth = Gforth(word);
        var (origin, note, message) = word.Description.Contains("is new in the next version of the Forth standard", StringComparison.Ordinal)
            ? (Origin.IansForth, "in the next standard", $"{name} {Outside}, but it's in the next one.")
            : word.Description.Contains("get it by loading ttester.fs", StringComparison.Ordinal)
                ? (Origin.IansForth, "ttester.fs", $"{name} {Outside}, but other Forths get it by loading ttester.fs.")
                : gforth is null
                    ? (Origin.IansForth, null, $"{name} is Ian's Forth's own, and {Outside}.")
                    : gforth.Length == 0
                        ? (Origin.Gforth, null, $"{name} is in Gforth, but {Outside}.")
                        : (Origin.Gforth, gforth, $"{name} is in Gforth's {gforth}, but {Outside}.");

        return tested.Contains(word)
            ? Tested(name, path, use, note)
            : Platforms.TryGetValue(name, out var reason)
                ? new(name, Origin.Platform, path, use.Line, use.Start, use.End, $"{name} is tied to the platform through {reason}, and {Outside}.", Platform: reason)
                : new(name, origin, path, use.Line, use.Start, use.End, message, Note: note);
    }

    private static string? Gforth(Word word) {
        var said = $"{word.Name} is in Gforth";
        var start = word.Description.IndexOf(said, StringComparison.OrdinalIgnoreCase);

        if (start < 0) {
            return null;
        }

        var rest = word.Description.AsSpan(start + said.Length);

        return rest.StartsWith("'s ", StringComparison.Ordinal) && rest.IndexOf(", but", StringComparison.Ordinal) is > 3 and var end
            ? rest[3..end].ToString()
            : "";
    }

    private static Finding Unknown(Document document, string path, int line, int start, int end) {
        var text = document.Lines[line];
        var name = text[start..Math.Min(end, text.Length)];

        return new(name, Origin.Unknown, path, line, start, end, $"{name} isn't known without running the program.");
    }

    private static Finding Tested(string name, string path, Use use, string? note) =>
        new(name, Origin.Tested, path, use.Line, use.Start, use.End, $"{name} {Outside}, and the program tests for it with [defined] or [undefined], so it may define it where it's missing.", Note: note);

    private static string? Platform(Analysis analysis, string package, Dictionary<string, string?> packages) {
        if (packages.TryGetValue(package, out var known)) {
            return known;
        }

        packages[package] = null;

        var documents = analysis.Documents.Values.Where(document => document.Package == package).ToList();
        var tied = documents.Any(document => document.Uses.Any(uses => uses.Any(use =>
            Highlighter.IsBuiltIn(use.Word) && Platforms.ContainsKey(use.Word.Name)
            || analysis.Defined.TryGetValue(use.Word, out var symbol) && analysis.Documents.TryGetValue(symbol.File, out var home) && home.Package is { } other && other != package && Platform(analysis, other, packages) is not null
        )));

        if (!tied) {
            return null;
        }

        var heading = documents is [{ Lines: [var first, ..] }, ..] && first.StartsWith("\\ ", StringComparison.Ordinal) && first.IndexOf(':') is > 2 and var colon ? first[2..colon] : null;

        return packages[package] = heading switch {
            [var initial, var next, ..] when char.IsUpper(initial) && char.IsLower(next) => $"{char.ToLowerInvariant(initial)}{heading[1..]}",
            { Length: > 0 } => heading,
            _ => $"the {package} package",
        };
    }

    private static Dictionary<string, string> Tied() {
        var platforms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            ["signals"] = "signals",
            ["signals-execute"] = "signals",
            ["system"] = "the shell",
            ["sh-get"] = "the shell",
            ["sh-quote"] = "the shell",
            ["open-pipe"] = "the shell",
            ["open-pipe-execute"] = "the shell",
        };

        foreach (var word in Words.BuiltInSets.Single(set => set.Heading == "C libraries").Words) {
            platforms[word.Name] = "the C interface";
        }

        return platforms;
    }
}
