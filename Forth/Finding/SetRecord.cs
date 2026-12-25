using System.Globalization;

namespace Forth;

internal record SetRecord(string Name, string Layer, string WordList, string? Package, List<WordRecord> Words, string? Problem = null, string? Code = null) {
    public string Label => Package is { } package && package != Name ? $"{Name} ({package})" : Name;

    public bool Named(string text) {
        var wanted = text.Trim();

        return Name.Equals(wanted, StringComparison.OrdinalIgnoreCase)
            || Name.Equals(wanted.Replace('-', ' '), StringComparison.OrdinalIgnoreCase)
            || Package is { } package && package.Equals(wanted, StringComparison.OrdinalIgnoreCase);
    }

    public OrderedDictionary<string, object?> Json() => new() {
        ["name"] = Name,
        ["layer"] = Layer,
        ["wordList"] = WordList.Length > 0 ? WordList : null,
        ["package"] = Package,
        ["count"] = Problem is null ? new JsonNumber(Words.Count.ToString(CultureInfo.InvariantCulture)) : null,
        ["problem"] = Problem,
    };
}
