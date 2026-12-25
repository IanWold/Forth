namespace Forth;

internal static class Suggestions {
    public static int Limit(string typed) =>
        typed.Length <= 5 ? 1 : 2;

    public static int Distance(string typed, string name, int limit) =>
        Math.Abs(typed.Length - name.Length) > limit ? int.MaxValue : Words.EditDistance<char>(typed.ToUpperInvariant(), name.ToUpperInvariant());

    public static List<T> Near<T>(string typed, IEnumerable<T> candidates, Func<T, string> name) {
        if (typed.Length <= 2) {
            return [];
        }

        var limit = Limit(typed);
        List<T> close = [];

        foreach (var candidate in candidates) {
            var distance = Distance(typed, name(candidate), limit);

            if (distance < limit) {
                limit = distance;
                close.Clear();
            }

            if (distance == limit) {
                close.Add(candidate);
            }
        }

        return [.. close.DistinctBy(name, StringComparer.OrdinalIgnoreCase).OrderBy(name, StringComparer.OrdinalIgnoreCase).Take(3)];
    }

    public static string Cased(string typed, string name) =>
        typed.Any(char.IsLower) && !typed.Any(char.IsUpper) ? name.ToLowerInvariant() : name;

    public static string? Sentence(IEnumerable<string> near) => near.ToList() switch {
        [] => null,
        [var only] => $"Did you mean {only}?",
        [.. var first, var last] => $"Did you mean {string.Join(", ", first)} or {last}?",
    };
}
