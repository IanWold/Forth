namespace Forth;

internal class Table {
    private readonly Dictionary<string, int> slots;
    private readonly Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> lookup;
    private readonly List<string?> keys = [];
    private readonly List<long> values = [];

    public Table() {
        slots = [with(StringComparer.Ordinal)];
        lookup = slots.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    public int Count => slots.Count;

    public bool TryGetValue(ReadOnlySpan<char> key, out long value) {
        value = 0;

        if (!lookup.TryGetValue(key, out var slot)) {
            return false;
        }

        value = values[slot];

        return true;
    }

    public bool ContainsKey(ReadOnlySpan<char> key) =>
        lookup.ContainsKey(key);

    public void Set(ReadOnlySpan<char> key, long value) {
        if (lookup.TryGetValue(key, out var slot)) {
            values[slot] = value;
            return;
        }

        var text = key.ToString();
        
        slots.Add(text, keys.Count);
        keys.Add(text);
        values.Add(value);
    }

    public void Remove(ReadOnlySpan<char> key) {
        if (!lookup.Remove(key, out _, out var slot)) {
            return;
        }

        keys[slot] = null;

        if (slots.Count < keys.Count / 2) {
            Compact();
        }
    }

    public (string Key, long Value)[] ToArray() {
        var entries = new (string, long)[slots.Count];
        var count = 0;

        for (var slot = 0; slot < keys.Count; slot++) {
            if (keys[slot] is { } key) {
                entries[count++] = (key, values[slot]);
            }
        }

        return entries;
    }

    public void Reorder(string[] order) {
        var entries = new (string Key, long Value)[slots.Count];
        var count = 0;

        foreach (var key in order) {
            if (slots.TryGetValue(key, out var slot) && keys[slot] is not null) {
                entries[count++] = (key, values[slot]);
                keys[slot] = null;
            }
        }

        for (var slot = 0; slot < keys.Count; slot++) {
            if (keys[slot] is { } key) {
                entries[count++] = (key, values[slot]);
            }
        }

        slots.Clear();
        keys.Clear();
        values.Clear();

        foreach (var (key, value) in entries) {
            slots.Add(key, keys.Count);
            keys.Add(key);
            values.Add(value);
        }
    }

    private void Compact() {
        var kept = 0;

        for (var slot = 0; slot < keys.Count; slot++) {
            if (keys[slot] is { } key) {
                keys[kept] = key;
                values[kept] = values[slot];
                slots[key] = kept++;
            }
        }

        keys.RemoveRange(kept, keys.Count - kept);
        values.RemoveRange(kept, values.Count - kept);
    }
}
