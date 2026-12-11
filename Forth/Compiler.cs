using System.Text;

namespace Forth;

public abstract record Control(string Opener);

public record Orig(string Opener, Branch Branch) : Control(Opener);

public record Dest(string Opener, int Target) : Control(Opener);

public record DoSys(int Body, List<Branch> Exits) : Control("DO");

public record CaseSys(List<Branch> Exits) : Control("CASE");

public record OfSys(Branch Branch) : Control("OF");

public record ColonSys(Definition Definition) : Control(":");

public class Definition(Word word, bool named, List<Word> code, StringBuilder text) {
    private Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>>? locals;
    private Source? source;
    private int start;
    private int origin;

    public Word Word { get; } = word;
    public bool Named { get; } = named;
    public List<Word> Code { get; } = code;
    public Word[] Compiled { get; private set; } = [];
    public Branch Exit { get; } = new(Jump.Always, "EXIT");
    public StringBuilder Text { get; } = text;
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

    public Word[] Seal() {
        Exit.Target = Code.Count;
        return Compiled = [.. Code];
    }
}
