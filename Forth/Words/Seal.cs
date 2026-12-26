using System.Diagnostics.CodeAnalysis;

namespace Forth;

internal class Seal(int at) {
    private readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> recent =
        new Dictionary<string, Word>(StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
    private readonly List<Word> added = [];

    public int At { get; private set; } = at;

    public IReadOnlyList<Word> Added => added;

    public void Remember(Word word) {
        added.Add(word);
        recent.Dictionary[word.Name] = word;
    }

    public void Absorb(Seal inner) {
        foreach (var word in inner.added) {
            Remember(word);
        }
    }

    public bool TryGet(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        recent.TryGetValue(name, out word);

    public void Truncate(IReadOnlyList<Word> history, int count) {
        At = Math.Min(At, count);

        var kept = new HashSet<Word>(history.Skip(At), ReferenceEqualityComparer.Instance);

        added.RemoveAll(word => !kept.Contains(word));
        recent.Dictionary.Clear();

        foreach (var word in added) {
            recent.Dictionary[word.Name] = word;
        }
    }
}
