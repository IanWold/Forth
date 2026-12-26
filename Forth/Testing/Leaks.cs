namespace Forth;

internal class Leaks(State state) {
    private readonly Dictionary<long, Leftover> blocks = [];
    private readonly Dictionary<long, Leftover> files = [];
    private readonly Dictionary<long, (Source Source, int Start, string Word)> made = [];
    private readonly Dictionary<long, (Source Source, int Start, string Word)> opened = [];
    private readonly HashSet<(string Word, LifetimeKind Kind)> makers = [];
    private readonly HashSet<string> waiters = [with(StringComparer.OrdinalIgnoreCase)];
    private long order;

    public void Made(long address) {
        if (state.Job.Scope is not null) {
            return;
        }

        blocks[address] = Place();
        Note(made, address);
    }

    public void Freed(long address) {
        blocks.Remove(address);
        Settle(made, address);
    }

    public void Opened(long id) {
        files[id] = Place();
        Note(opened, id);
    }

    public void Closed(long id) =>
        Settle(opened, id);

    public void Lent() {
        if (state.Depth == 0) {
            makers.Add((Word(), LifetimeKind.ShortLived));
        }
    }

    public void Waited() {
        if (state.Depth == 0) {
            waiters.Add(Word());
        }
    }

    public IEnumerable<string> Waiters() =>
        waiters;

    public IEnumerable<(string Word, LifetimeKind Kind)> Makers() =>
        makers.Concat(made.Values.Concat(opened.Values).Select(maker => (maker.Word, LifetimeKind.Caller)));

    public List<string> Describe(string name) {
        var (memory, open) = Remaining();

        if (memory.Count + open.Count == 0) {
            return [];
        }

        List<string> parts = [];

        if (memory.Count > 0) {
            parts.Add($"{memory.Count} {(memory.Count == 1 ? "block" : "blocks")} of memory allocated");
        }

        if (open.Count > 0) {
            parts.Add($"{open.Count} {(open.Count == 1 ? "file" : "files")} open");
        }

        return [$"{name} left {string.Join(" and ", parts)}:", .. memory.Concat(open).OrderBy(left => left.Order).Select(left => left.Text)];
    }

    public OrderedDictionary<string, object?>? Json(string name) {
        var (memory, open) = Remaining();

        if (memory.Count + open.Count == 0) {
            return null;
        }

        return new() {
            ["file"] = name,
            ["memory"] = JsonReport.Number(memory.Count),
            ["files"] = JsonReport.Number(open.Count),
            ["places"] = memory.Concat(open).OrderBy(left => left.Order).Select(left => (object?)left.Json()).ToList(),
        };
    }

    private (List<Leftover> Memory, List<Leftover> Open) Remaining() =>
        ([.. blocks.Where(block => state.Memory.IsHanded(block.Key)).Select(block => block.Value)], [.. files.Where(file => state.IsOpen(file.Key)).Select(file => file.Value)]);

    private void Note(Dictionary<long, (Source Source, int Start, string Word)> pending, long key) {
        if (state.Depth == 0) {
            pending[key] = (state.Source, state.TokenStart, Word());
        }
    }

    private void Settle(Dictionary<long, (Source Source, int Start, string Word)> pending, long key) {
        if (!pending.Remove(key, out var maker)) {
            return;
        }

        if (!ReferenceEquals(maker.Source, state.Source) || maker.Start != state.TokenStart) {
            makers.Add((maker.Word, LifetimeKind.Caller));
        }
    }

    private string Word() =>
        Token(state.Source.Text, state.TokenStart);

    private Leftover Place() {
        var text = state.Placing();
        var sources = text.Sources;
        var task = state.Job == state.Scheduler.Operator ? null : state.Job.Name;

        for (var i = sources.Count - 1; i >= 0; i--) {
            if (sources[i] is FileSource file) {
                return new(order++, Words.Shown(file.FullPath), file.Line, Token(file.Text, i == sources.Count - 1 ? text.TokenStart : file.TokenStart), task);
            }

            if (sources[i] is not StringSource) {
                break;
            }
        }

        return new(order++, null, 0, Token(text.Source.Text, text.TokenStart), task);
    }

    private static string Token(string text, int start) {
        if ((uint)start >= (uint)text.Length) {
            return "";
        }

        var end = start;

        while (end < text.Length && !char.IsWhiteSpace(text[end])) {
            end++;
        }

        return text[start..end];
    }
}
