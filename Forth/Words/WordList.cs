using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Forth;

internal class WordList(long id, string? name, Dictionary<string, Word> builtins) {
    private readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> words =
        new Dictionary<string, Word>(builtins, StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
    private readonly List<Word> history = [];
    private Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> original;
    private Seal? seal;

    public long Id => id;
    public string Name => name ?? id.ToString();
    public WordList? Parent { get; set; }
    public IReadOnlyList<Word> History => history;
    public IEnumerable<Word> BuiltIns => builtins.Values;
    public int Hidden => seal?.At ?? 0;

    public Seal? Sealed {
        get => seal;
        set {
            if (value is not null) {
                original = builtins.GetAlternateLookup<ReadOnlySpan<char>>();
            }

            seal = value;
        }
    }

    public bool HasBuiltIn(string name) =>
        builtins.ContainsKey(name);

    public bool HasBuiltIn(Word word) =>
        builtins.TryGetValue(word.Name, out var builtIn) && ReferenceEquals(builtIn, word);

    public void Add(Word word) {
        history.Add(word);
        words.Dictionary[word.Name] = word;
        seal?.Remember(word);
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

        seal?.Truncate(history, count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGet(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        seal is null ? words.TryGetValue(name, out word) : TryGetSealed(name, out word);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool TryGetSealed(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        seal!.TryGet(name, out word) || original.TryGetValue(name, out word);
}
