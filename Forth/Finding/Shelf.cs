namespace Forth;

internal class Shelf {
    private readonly List<SetRecord> unread = [];
    private List<SetRecord>? project;

    public List<SetRecord> Project => project ??= PackageReader.InProject();

    public IEnumerable<SetRecord> Sets => Catalog.BuiltIn.Concat(Catalog.Official).Concat(Project);

    public IEnumerable<WordRecord> All => Sets.SelectMany(set => set.Words);

    public IEnumerable<Word> Names => Words.Lists.Values.SelectMany(list => list.Values).Concat(FirstParty.Words.Select(word => word.Word)).Concat(Project.SelectMany(set => set.Words).Select(record => record.Word));

    public WordRecord Record(Word word) =>
        Catalog.Of(word) ?? Project.SelectMany(set => set.Words).First(record => ReferenceEquals(record.Word, word));

    public WordRecord? Find(string name) =>
        Words.TryGetBuiltIn(name, out var word, out _) || FirstParty.TryGetWord(name, out word, out _)
            ? Catalog.Of(word)
            : Project.SelectMany(set => set.Words).FirstOrDefault(record => record.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public List<WordRecord> Checked(IReadOnlyList<WordRecord> records) {
        var packages = records.Where(record => record.Checked is null && record.Layer == Layers.Official).Select(record => record.Package!).Distinct().ToList();

        if (packages.Count == 0) {
            return [.. records];
        }

        var read = PackageReader.Read(WorkingFolder.Current ?? Path.GetTempPath(), packages);
        var words = new Dictionary<string, WordRecord>(StringComparer.OrdinalIgnoreCase);

        unread.AddRange(read.Where(package => package.Problem is not null));

        foreach (var word in read.SelectMany(package => package.Words)) {
            words.TryAdd($"{word.Package} {word.Name}", word);
        }

        return [.. records.Select(record =>
            record.Checked is null && words.TryGetValue($"{record.Package} {record.Name}", out var word)
                ? record with { Checked = word.Checked, File = word.File, Line = word.Line }
                : record
        )];
    }

    public void Warn(Output output) {
        foreach (var set in Problems()) {
            Interpreter.ReportError(output, $"Warning: {Unread(set)}");
        }
    }

    public void Warn(JsonReport report) {
        foreach (var set in Problems()) {
            var unread = Unread(set);

            report.Warning(char.ToUpperInvariant(unread[0]) + unread[1..], set.Code);
        }
    }

    private static string Unread(SetRecord set) =>
        set.Package is null
            ? $"the packages that {set.Name} names weren't read, since it has an error: {set.Problem}"
            : $"the {set.Name} package's words weren't read, since {Lowered(set.Problem!)}";

    private IEnumerable<SetRecord> Problems() =>
        (project ?? []).Concat(unread).Where(set => set.Problem is not null);

    private static string Lowered(string problem) =>
        problem.Length > 1 && char.IsUpper(problem[0]) && !char.IsUpper(problem[1]) ? char.ToLowerInvariant(problem[0]) + problem[1..] : problem;
}
