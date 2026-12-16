using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Forth;

public class WordList(long id, string? name, Dictionary<string, Word> builtins) {
    private readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> words =
        new Dictionary<string, Word>(builtins, StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
    private readonly List<Word> history = [];

    public long Id => id;
    public string Name => name ?? id.ToString();
    public WordList? Parent { get; set; }
    public IReadOnlyList<Word> History => history;
    public IEnumerable<Word> BuiltIns => builtins.Values;

    public void Add(Word word) {
        history.Add(word);
        words.Dictionary[word.Name] = word;
    }

    public void Truncate(int count) {
        if (count >= history.Count) {
            return;
        }

        history.RemoveRange(count, history.Count - count);
        words.Dictionary.Clear();

        foreach (var word in builtins.Values.Concat(history)) {
            words.Dictionary[word.Name] = word;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGet(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        words.TryGetValue(name, out word);
}
