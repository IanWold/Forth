using System.Text;

namespace Forth;

public abstract record Control(string Opener);

public sealed record Orig(string Opener, Branch Branch) : Control(Opener);

public sealed record Dest(string Opener, int Target) : Control(Opener);

public sealed record DoSys(int Body, List<Branch> Exits) : Control("DO");

public sealed record CaseSys(List<Branch> Exits) : Control("CASE");

public sealed record OfSys(Branch Branch) : Control("OF");

public sealed record ColonSys(Definition Definition) : Control(":");

public sealed class Definition(Word word, bool named) {
    private Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>>? locals;
    private Source? source;
    private int start;
    private int origin;

    public Word Word { get; } = word;
    public bool Named { get; } = named;
    public List<Instruction> Code { get; } = [];
    public Instruction[] Compiled { get; private set; } = [];
    public Branch Exit { get; } = new();
    public StringBuilder Text { get; } = new();
    public bool UsesLocals { get; private set; }
    public bool UsesLoops { get; set; }
    public int LocalCount { get; private set; }
    public List<string> Pending { get; } = [];
    public int Here => Code.Count;

    public bool TryGetLocal(ReadOnlySpan<char> name, out int index) {
        index = 0;
        return locals is { } names && names.TryGetValue(name, out index);
    }

    public int AddLocal(string name) {
        locals ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
        UsesLocals = true;
        locals.Value.Dictionary[name] = LocalCount;
        return LocalCount++;
    }

    public void ResetLocals() {
        locals?.Dictionary.Clear();
        LocalCount = 0;
    }

    public void Record(Source source, ReadOnlySpan<char> line, int from) {
        this.source = source;
        start = Text.Length;
        origin = start - from;
        Text.Append(line[Math.Min(from, line.Length)..]);
    }

    public void Continue(Source next) {
        Text.Append('\n');
        Record(next, next.Text, 0);
    }

    public string Finish(Source current, int end) {
        Text.Length = ReferenceEquals(current, source) && origin + end >= start && origin + end <= Text.Length ? origin + end : start;
        return Text.ToString();
    }

    public Instruction[] Seal() {
        Exit.Target = Code.Count;
        return Compiled = [.. Code];
    }
}
