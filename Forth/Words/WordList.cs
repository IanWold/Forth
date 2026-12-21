using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Forth;

public class WordList(long id, string? name, Dictionary<string, Word> builtins) {
    private readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> words =
        new Dictionary<string, Word>(builtins, StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
    private readonly List<Word> history = [];
    private Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>>? recent;
    private Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> original;
    private int sealedAt = -1;

    public long Id => id;
    public string Name => name ?? id.ToString();
    public WordList? Parent { get; set; }
    public IReadOnlyList<Word> History => history;
    public IEnumerable<Word> BuiltIns => builtins.Values;
    public int Hidden => Math.Max(sealedAt, 0);

    public bool HasBuiltIn(string name) =>
        builtins.ContainsKey(name);

    public bool HasBuiltIn(Word word) =>
        builtins.TryGetValue(word.Name, out var builtIn) && ReferenceEquals(builtIn, word);

    public void Add(Word word) {
        history.Add(word);
        words.Dictionary[word.Name] = word;

        if (sealedAt >= 0) {
            Remember(word);
        }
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

        if (sealedAt >= 0) {
            Seal(Math.Min(sealedAt, count));
        }
    }

    public int Seal(int at) {
        var previous = sealedAt;

        sealedAt = at;
        recent = null;
        original = builtins.GetAlternateLookup<ReadOnlySpan<char>>();

        if (at >= 0) {
            foreach (var word in history.Skip(at)) {
                Remember(word);
            }
        }

        return previous;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGet(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        sealedAt < 0 ? words.TryGetValue(name, out word) : TryGetSealed(name, out word);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool TryGetSealed(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        recent is { } since && since.TryGetValue(name, out word) || original.TryGetValue(name, out word);

    private void Remember(Word word) {
        recent ??= new Dictionary<string, Word>(StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
        recent.Value.Dictionary[word.Name] = word;
    }
}
