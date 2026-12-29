using System.Globalization;

namespace Forth;

internal record WordRecord(Word Word, string Name, string WordList, string Set, string Layer, string Origin, string? Package, string? Effect, string? Checked, string Help, string Written, string? Reference, string? File, int? Line) {
    public const string NotStandard = "isn't part of the Forth 2012 standard";

    public string[] Examples => [.. Blocks().Where(block => block.StartsWith("    ", StringComparison.Ordinal) && block.Trim() != Word.Source?.Trim()).Select(block => string.Join('\n', block.Split('\n').Select(line => line.Length >= 4 ? line[4..] : line.TrimStart())))];

    public string[] SeeAlso => Blocks().LastOrDefault(block => block.StartsWith("See also: ", StringComparison.Ordinal)) is { } also ? also["See also: ".Length..].Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];

    public string About => Blocks().FirstOrDefault(block => !block.StartsWith("    ", StringComparison.Ordinal)) is { } first && !first.StartsWith("See also: ", StringComparison.Ordinal) ? first.Split('\n')[0].Trim() : "";

    public string Where => Package is not null ? $" (in the {Package} package)" : WordList.Equals("FORTH", StringComparison.OrdinalIgnoreCase) ? "" : $" (in the {WordList} word list)";

    public string Line1 => Effect is null ? Name : $"{Name} {Effect}";

    public string From =>
        Origin == "standard" && Standard.Set(Name) is { } set
            ? $"From the {set} word set of the Forth 2012 standard."
            : Package is not { } package
                ? "From Ian's Forth."
                : FirstParty.List(package) is { } list
                    ? $"From the {package} package, so `REQUIRE {package}` and `ALSO {list}` first."
                    : $"From the {package} package, so `REQUIRE {package}` first.";

    public IEnumerable<string> Blocks() =>
        (Written.Split('\n', 2) is [_, var body] ? body : "").Trim('\n').Split("\n\n").Where(block => block.Length > 0);

    public OrderedDictionary<string, object?> Json() => new() {
        ["name"] = Name,
        ["wordList"] = WordList,
        ["set"] = Set,
        ["layer"] = Layer,
        ["origin"] = Origin,
        ["package"] = Package,
        ["effect"] = Effect,
        ["checked"] = Checked,
        ["immediate"] = Package is null ? Word.Immediate : null,
        ["compileOnly"] = Package is null ? Word.CompileOnly : null,
        ["lifetime"] = Package is null && Word.Lifetime is { } lifetime
            ? new OrderedDictionary<string, object?> { ["kind"] = Kind(lifetime.Kind), ["release"] = lifetime.Release }
            : null,
        ["waits"] = Package is null ? Word.Waiting is not null : null,
        ["help"] = Help,
        ["examples"] = Examples.Cast<object?>().ToList(),
        ["seeAlso"] = SeeAlso.Cast<object?>().ToList(),
        ["reference"] = Reference,
        ["file"] = File,
        ["line"] = Line is { } line ? new JsonNumber(line.ToString(CultureInfo.InvariantCulture)) : null,
    };

    public static string Verdict(Word word) => word.Verdict?.Kind switch {
        VerdictKind.Agreed => "agreed",
        VerdictKind.Disagreed => "disagreed",
        VerdictKind.Unchecked => "unchecked",
        VerdictKind.Uncommented => "uncommented",
        _ => "skipped",
    };

    private static string Kind(LifetimeKind kind) => kind switch {
        LifetimeKind.Caller => "caller",
        LifetimeKind.Owner => "owner",
        LifetimeKind.ShortLived => "short-lived",
        LifetimeKind.Literal => "literal",
        LifetimeKind.View => "view",
        LifetimeKind.Lent => "lent",
        LifetimeKind.Registered => "registered",
        _ => "permanent",
    };
}
