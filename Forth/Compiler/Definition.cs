using System.Text;

namespace Forth;

internal class Definition(Word word, bool named, List<Word> code, List<int> positions, StringBuilder text, Definition? enclosing = null) {
    private Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>>? locals;
    private Source? source;
    private int start;
    private int origin;
    private int first = Body.Unmapped;
    private int column;
    private Branch? exit;

    public Word Word { get; } = word;
    public bool Named { get; } = named;
    public Definition? Enclosing { get; } = enclosing;
    public List<Word> Code { get; } = code;
    public List<int> Positions { get; } = positions;
    public Word Owner => Enclosing?.Owner ?? Word;
    public Word[] Compiled { get; private set; } = [];
    public Branch Exit => exit ??= new(Jump.Always, "exit");
    public StringBuilder Text { get; } = text;
    public bool UsesLocals { get; private set; }
    public bool UsesLoops { get; set; }
    public bool Breaks { get; set; }
    public int LocalCount { get; private set; }
    public int CommentStart { get; set; } = -1;
    public int CommentEnd { get; set; }
    public int? Does { get; set; }
    public Effect Made { get; set; } = Effect.Unknown;
    public List<string> Pending { get; } = [];
    public Library? Library { get => Enclosing?.Library ?? field; init; }
    public int Here => Code.Count;
    public int Origin => Enclosing?.Origin ?? first;
    public int Column {
        get => Enclosing?.Column ?? column;
        set => column = value;
    }
    public IEnumerable<string> Locals => locals?.Dictionary.Keys ?? Enumerable.Empty<string>();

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
        var opening = this.source is null;

        this.source = source;
        start = Text.Length;
        origin = start - from;

        if (opening && source is FileSource) {
            first = origin;
        }

        Text.Append(line[Math.Min(from, line.Length)..]);
    }

    public void Continue(Source next) {
        if (Enclosing is { } enclosing) {
            enclosing.Continue(next);
            return;
        }

        Text.Append('\n');
        Record(next, next.Text, 0);
    }

    public int Locate(Source current, int position) => Enclosing switch {
        { } enclosing => enclosing.Locate(current, position),
        _ when ReferenceEquals(current, source) => origin + position,
        _ => -1,
    };

    public string Finish(Source current, int end) {
        Text.Length = ReferenceEquals(current, source) && origin + end >= start && origin + end <= Text.Length ? origin + end : start;
        return Text.ToString();
    }

    public Error Unclosed() {
        if (Enclosing is { } enclosing) {
            return enclosing.Unclosed();
        }

        var error = Errors.Mismatch($"Unclosed definition of {(Named ? Word.Name : ":NONAME")}.");

        return Word.File is { } file ? error.At($"{Words.Shown(file)}:{Word.Line}:{Column}", included: false) : error;
    }

    public Body Seal(int end, string? package) {
        exit?.Target = Code.Count;
        Compiled = [.. Code];
        return new Body(Compiled, [.. Positions], end, Owner, Origin) { Package = package, Library = Library };
    }
}
