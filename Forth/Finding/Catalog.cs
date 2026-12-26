namespace Forth;

internal static class Catalog {
    private static SetRecord[]? builtIn;
    private static SetRecord[]? official;
    private static Dictionary<Word, WordSet>? places;

    public static SetRecord[] BuiltIn => builtIn ??= [.. Words.BuiltInSets.Select(Describe)];

    public static SetRecord[] Official => official ??= [.. FirstPartyPackages.Packages.Select(package => new SetRecord(package.Heading, Layers.Official, package.List ?? package.Name, package.Name, [.. FirstParty.Words.Where(word => word.Package == package.Name).Select(word => Packaged(word.Word, package.Heading, package.Name))]))];

    public static WordRecord? Of(Word word) {
        if (Places.TryGetValue(word, out var set)) {
            return Record(word, set);
        }

        return FirstParty.TryGetWord(word.Name, out var indexed, out var package) && ReferenceEquals(indexed, word)
            ? Packaged(word, FirstPartyPackages.Packages.First(found => found.Name == package).Heading, package)
            : null;
    }

    public static WordRecord FromProject(Word word, string package, string list) {
        var plain = word with { Verdict = null };
        var effect = Highlighter.Effect(word);

        return new(
            word,
            word.Name,
            list,
            package,
            Layers.Package,
            "package",
            package,
            effect.Length > 0 ? effect : null,
            WordRecord.Verdict(word),
            FirstParty.Help(plain, package).ReplaceLineEndings("\n"),
            plain.Help.ReplaceLineEndings("\n"),
            null,
            word.File is { } file ? Words.Shown(file) : null,
            word.File is null ? null : word.Line
        );
    }

    private static Dictionary<Word, WordSet> Places {
        get {
            if (places is null) {
                places = new(ReferenceEqualityComparer.Instance);

                foreach (var set in Words.BuiltInSets) {
                    foreach (var word in set.Words) {
                        places.TryAdd(word, set);
                    }
                }

                foreach (var (alias, name) in Words.Aliases) {
                    places.TryAdd(Words.Dictionary[alias], places[Words.Dictionary[name]]);
                }
            }

            return places;
        }
    }

    private static SetRecord Describe(WordSet set) {
        List<WordRecord> records = [.. set.Words.Select(word => Record(word, set))];

        foreach (var (alias, name) in Words.Aliases) {
            if (set.Words.Any(word => word.Name == name)) {
                records.Add(Record(Words.Dictionary[alias], set));
            }
        }

        return new(set.Heading, Layers.Of(set), set.List ?? "FORTH", null, records);
    }

    private static WordRecord Record(Word word, WordSet set) {
        var help = word.Help.ReplaceLineEndings("\n");
        var list = set.List is { } named && !named.Equals(word.Name, StringComparison.OrdinalIgnoreCase) && !Words.Aliases.Any(alias => alias.Alias == word.Name) ? named : "FORTH";

        var standard = list == "FORTH" ? Standard.Contains(word.Name) : !help.Contains(WordRecord.NotStandard, StringComparison.Ordinal);

        return new(word, word.Name, list, set.Heading, Layers.Of(set), standard ? "standard" : "ians-forth", null, Highlighter.Effect(word), "contract", help, help, Words.Address(set.Heading, word.Name), null, null);
    }

    private static WordRecord Packaged(Word word, string heading, string package) =>
        new(word, word.Name, FirstParty.List(package) ?? package, heading, Layers.Official, "ians-forth", package, Highlighter.Effect(word), null, FirstParty.Help(word, package).ReplaceLineEndings("\n"), word.Help.ReplaceLineEndings("\n"), Words.Address(heading, word.Name), null, null);
}
