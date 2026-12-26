namespace Forth;

internal class Coverage {
    private class Watched(Instruction action) {
        public Instruction Action { get; } = action;
        public Instruction? Wrapper { get; set; }
        public bool Ran { get; set; }
    }
    
    private readonly Dictionary<Word, int> watched = [with(ReferenceEqualityComparer.Instance)];
    private readonly List<Watched> entries = [];
    private readonly HashSet<string> tests = [];
    private readonly int depth;

    public Coverage(State state) {
        depth = state.Sources.Count;

        foreach (var source in state.Sources) {
            if (source is FileSource file) {
                tests.Add(file.FullPath);
            }
        }

        foreach (var word in state.Definitions()) {
            Watch(word);
        }
    }

    public void Define(State state, Word word) {
        Watch(word);

        for (var i = depth; i < state.Sources.Count; i++) {
            if (state.Sources[i] is FileSource file) {
                tests.Add(file.FullPath);
                break;
            }
        }
    }

    public void Stop() {
        foreach (var (word, index) in watched) {
            if (ReferenceEquals(word.Action, entries[index].Wrapper)) {
                word.Action = entries[index].Action;
            }
        }
    }

    public List<Covered> Results(State state) {
        List<Covered> results = [];

        foreach (var word in state.Definitions()) {
            var owner = word.Body!.Owner;

            if (watched.TryGetValue(word, out var index) && owner.File is { } file && !tests.Contains(file) && !FirstParty.IsFile(file) && !state.PackageScopes.Keys.Any(root => file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))) {
                var text = owner.Source ?? "";
                var line = owner.Line + (!ReferenceEquals(word, owner) && word.Body.Positions is [var start, ..] && start >= 0 ? text.AsSpan(0, Math.Min(start, text.Length)).Count('\n') : 0);

                results.Add(new(file, line, word.Label, entries[index].Ran));
            }
        }

        return results;
    }

    public static List<string> Describe(List<Covered> results) {
        var missed = Missed(results);
        var count = results.Count;

        if (count == 0) {
            return ["There are no definitions to check."];
        }

        if (missed.Count == 0) {
            return [count == 1 ? "The one definition ran." : $"All {count} definitions ran."];
        }

        List<string> lines = [$"{count - missed.Count} of {count} {(count == 1 ? "definition" : "definitions")} ran. {(missed.Count == 1 ? "This one didn't" : "These didn't")}:"];

        foreach (var covered in missed) {
            lines.Add($"{Words.Shown(covered.File)}:{covered.Line}: {covered.Name}");
        }

        return lines;
    }

    public static OrderedDictionary<string, object?> Json(List<Covered> results) {
        var missed = Missed(results);

        return new() {
            ["definitions"] = JsonReport.Number(results.Count),
            ["ran"] = JsonReport.Number(results.Count - missed.Count),
            ["missed"] = missed.Select(covered => (object?)new OrderedDictionary<string, object?> {
                ["file"] = Words.Shown(covered.File),
                ["line"] = JsonReport.Number(covered.Line),
                ["name"] = covered.Name,
            }).ToList(),
        };
    }

    private static List<Covered> Missed(List<Covered> results) {
        List<Covered> missed = [.. results.Where(covered => !covered.Ran)];

        missed.Sort((a, b) =>
            string.CompareOrdinal(a.File, b.File) is not 0 and var byFile
                ? byFile
                : a.Line != b.Line
                    ? a.Line.CompareTo(b.Line)
                    : string.CompareOrdinal(a.Name, b.Name)
        );

        return missed;
    }

    private void Watch(Word word) {
        if (watched.ContainsKey(word)) {
            return;
        }

        var entry = new Watched(word.Action);
        watched[word] = entries.Count;
        
        entries.Add(entry);

        word.Action = entry.Wrapper = state => {
            entry.Ran = true;
            return entry.Action(state);
        };
    }
}
