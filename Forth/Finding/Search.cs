namespace Forth;

internal static class Search {
    private const int Asked = 9;
    private const int AsName = 8;
    private const int InName = 7;
    private const int Mentioned = 6;
    private const int MentionedPart = 5;
    private const int InFirst = 3;
    private const int InRest = 1;

    private static readonly HashSet<string> Small = [
        "A", "AN", "THE", "OF", "TO", "IN", "ON", "IS", "IT", "ITS", "AND", "OR", "FOR", "FROM", "WITH", "BY", "AT", "AS", "BE", "THAT", "THIS", "HOW", "DO", "DOES", "WHAT",
    ];

    public static List<WordRecord> Find(string text, IEnumerable<WordRecord> records) {
        var query = text.Trim();
        var whole = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(term => term.ToUpperInvariant()).ToArray();
        var parts = whole.Select(term => Parts(term).Where(part => part.Length > 1).ToArray()).ToArray();
        var content = parts.SelectMany(part => part).Where(part => !Small.Contains(part)).ToArray();
        var asked = content.Length > 0 ? content : [.. parts.SelectMany(part => part)];
        var single = whole.Length == 1;
        var limit = Suggestions.Limit(query);
        List<Found> found = [];

        foreach (var record in records) {
            var name = record.Name;

            if (single) {
                var tier = name.Equals(query, StringComparison.OrdinalIgnoreCase) ? 0
                    : name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 1
                    : name.Contains(query, StringComparison.OrdinalIgnoreCase) ? 2
                    : -1;

                if (tier >= 0) {
                    found.Add(new(record, tier, 0, 0));
                    continue;
                }

                if (query.Length > 2 && Suggestions.Distance(query, name, limit) is var distance && distance <= limit) {
                    found.Add(new(record, 3, 0, -distance));
                    continue;
                }
            }

            var (matched, score) = Score(record, whole, parts, asked);

            if (matched > 0) {
                found.Add(new(record, 4, matched, score));
            }
        }

        return [.. found
            .OrderBy(match => match.Tier)
            .ThenByDescending(match => match.Matched)
            .ThenByDescending(match => match.Score)
            .ThenBy(match => match.Record.Name.Length)
            .ThenBy(match => match.Record.Name, StringComparer.Ordinal)
            .Select(match => match.Record)];
    }

    private static (int Matched, int Score) Score(WordRecord record, string[] whole, string[][] parts, string[] asked) {
        var names = Parts(record.Name.ToUpperInvariant()).ToArray();
        var prose = record.Blocks().Where(block => !block.StartsWith("    ", StringComparison.Ordinal)).ToArray();
        var first = prose.Length > 0 && !prose[0].StartsWith("See also: ", StringComparison.Ordinal) ? prose[0].Split('\n')[0] : "";
        var rest = string.Join('\n', prose).ToUpperInvariant();
        var opening = Parts(first.ToUpperInvariant()).ToArray();
        var others = Parts(rest).ToArray();
        var mentions = Mentions(prose).ToHashSet();
        var best = new Dictionary<string, int>();

        for (var i = 0; i < whole.Length; i++) {
            if (mentions.Contains(whole[i]) && (whole.Length == 1 || whole[i].Length > 1 && !Small.Contains(whole[i]))) {
                foreach (var part in parts[i].Length > 0 ? parts[i] : [whole[i]]) {
                    best[part] = Math.Max(best.GetValueOrDefault(part), whole.Length == 1 ? Asked : Mentioned);
                }
            }
        }

        foreach (var part in asked) {
            var place = names.Contains(part) ? AsName
                : names.Any(token => token.StartsWith(part, StringComparison.Ordinal)) ? InName
                : mentions.Contains(part) ? MentionedPart
                : opening.Any(token => Same(token, part)) ? InFirst
                : others.Any(token => Same(token, part)) ? InRest
                : 0;

            if (place > best.GetValueOrDefault(part)) {
                best[part] = place;
            }
        }

        return (best.Count(pair => pair.Value > 0), best.Values.Sum() * 10 + asked.Count(part => opening.Any(token => Same(token, part))));
    }

    private static bool Same(string token, string part) =>
        token.StartsWith(part, StringComparison.Ordinal) && token.Length - part.Length <= 3;

    private static IEnumerable<string> Mentions(IEnumerable<string> prose) {
        foreach (var block in prose) {
            foreach (var token in block.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) {
                var word = token.Length > 1 && token[^1] is ',' or '.' or ';' ? token[..^1] : token;

                if (word.Length > 0 && !word.Any(char.IsLower) && word.Any(char.IsLetterOrDigit)) {
                    yield return word;
                }
            }
        }
    }

    private static IEnumerable<string> Parts(string text) {
        var start = -1;

        for (var i = 0; i <= text.Length; i++) {
            var inside = i < text.Length && char.IsLetterOrDigit(text[i]);

            if (inside && start < 0) {
                start = i;
            }
            else if (!inside && start >= 0) {
                yield return text[start..i];
                start = -1;
            }
        }
    }
}
