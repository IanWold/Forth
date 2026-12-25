namespace Forth;

internal class Reading(HashSet<string>? names = null) {
    private readonly List<HashSet<string>> locals = [[with(StringComparer.OrdinalIgnoreCase)]];

    public HashSet<string> Names { get; } = names ?? [with(StringComparer.OrdinalIgnoreCase)];
    public bool Lines { get; init; }
    public bool Learns { get; init; } = true;
    public Action<Mark>? Marked { get; init; }
    public Func<Word, string[]>? Parses { get; init; }
    public bool Compiling { get; set; }
    public int Radix { get; set; }
    public int Line { get; set; }
    public Opening? Open { get; set; }
    public long? Flag { get; set; }
    public bool? Skip { get; set; }

    public bool IsLocal(string name) =>
        locals[^1].Contains(name);

    public void AddLocal(string name) =>
        locals[^1].Add(name);

    public void Enter() =>
        locals.Add([with(StringComparer.OrdinalIgnoreCase)]);

    public void Leave() {
        if (locals.Count > 1) {
            locals.RemoveAt(locals.Count - 1);
        }
        else {
            locals[0].Clear();
        }
    }

    public void Forget() {
        locals.RemoveRange(1, locals.Count - 1);
        locals[0].Clear();
    }
}
