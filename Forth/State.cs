using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Forth;

internal class State {
    public const int BufferSize = 256;
    public const int PadBuffer = 0;
    public const int ParseBuffer = PadBuffer + BufferSize;
    public const int HoldBuffer = ParseBuffer + BufferSize;
    public const int HoldEnd = HoldBuffer + BufferSize;
    public const int Base = HoldEnd;
    public const int Compiling = Base + 1;
    public const int In = Compiling + 1;
    public const int Blk = In + 1;
    public const int Scr = Blk + 1;
    public const int ArgumentCount = Scr + 1;
    public const int Seed = ArgumentCount + 1;
    public const int CsvSeparator = Seed + 1;
    public const int CsvQuote = CsvSeparator + 1;
    public const int Warnings = CsvQuote + 1;
    public const int TestErrors = Warnings + 1;
    public const int AssertLevel = TestErrors + 1;
    public const int RelativeNear = AssertLevel + 1;
    public const int AbsoluteNear = RelativeNear + 1;
    public const int HtmlEscape = AbsoluteNear + 1;
    public const int LogLevel = HtmlEscape + 1;
    public const int LogJson = LogLevel + 1;
    public const int LogFid = LogJson + 1;
    public const int RegexTimeout = LogFid + 1;
    public const int RequestLimit = RegexTimeout + 1;
    public const int UserArea = RequestLimit + 1;
    public const int UserSize = 256;
    public const int Reserved = UserArea + UserSize;
    public const int ShallowDepth = 1000;
    public const int StartPrecision = 15;
    public const int StandardInput = 1;
    public const int StandardOutput = 2;
    public const int StandardError = 3;

    private readonly List<Word> tokenWords = [];
    private readonly Dictionary<Word, int> wordTokens = [with(ReferenceEqualityComparer.Instance)];
    private readonly Dictionary<Word, long> names = [with(ReferenceEqualityComparer.Instance)];
    private readonly Dictionary<long, Fid> files = [];
    private readonly Dictionary<long, long> views = [];
    private readonly Dictionary<long, Queue<string>> folders = [];
    private readonly List<string> arguments;
    private readonly Dictionary<string, (long Address, long Length)> permanent = [];
    private char[] scratch = new char[256];
    private readonly List<string> warnings = [];
    private readonly HashSet<WordList> searched = [];
    private readonly TextWriter errors;
    private long nextFile = StandardError + 1;
    private long opened;
    private long registrations;
    private TextInterpreter text;
    private Seal[]? seals;
    private volatile bool interrupted;
    private volatile bool pressed;

    public State(Output output, Input input, IEnumerable<string> arguments, TextWriter errors) {
        Output = output;
        Input = input;
        this.arguments = [.. arguments];
        Memory[Base] = 10;
        Memory[ArgumentCount] = this.arguments.Count;
        Memory[Seed] = Random.Shared.NextInt64(long.MinValue, long.MaxValue);
        Memory[CsvSeparator] = ',';
        Memory[CsvQuote] = '"';
        Memory[RegexTimeout] = 5_000;
        Memory[RequestLimit] = 1 << 20;
        Memory[Warnings] = -1;
        Memory[AssertLevel] = 1;
        Memory[RelativeNear] = BitConverter.DoubleToInt64Bits(1e-12);
        Memory[LogLevel] = 1;
        Memory[LogFid] = StandardError;
        this.errors = errors;
        files[StandardInput] = new InputFid(input);
        files[StandardOutput] = new OutputFid(output);
        files[StandardError] = new OutputFid(output, errors);

        foreach (var builtIn in Interface.BuiltIns) {
            Memory.Attach(builtIn.Address, builtIn);
        }

        Disk = new DiskSystem(this);
        Memory.Attach(DiskSystem.Address, Disk);

        Blocks = new Blocks(Memory, WorkingFolder.Remember() is { } folder ? Path.Join(folder, "blocks.blk") : null);
        Forth = new WordList(1, "FORTH", Words.Dictionary);
        WordLists.Add(Forth);

        foreach (var (name, words) in Words.Lists) {
            if (words != Words.Dictionary) {
                WordLists.Add(new WordList(-1 - WordLists.Count, name, words));
            }
        }

        BuiltInLists = WordLists.Count;
        text = new TextInterpreter(Memory, new Compiler(Forth));
        SetOrder([Forth]);
        Scheduler = new Scheduler(this);
        Job = Scheduler.Operator;
        Job.Text = text;
        output.Job = Job;
        output.Lost = null;
        output.Losing = Wake;
    }

    public Stack<long> Stack { get; set; } = new();
    public Stack<long> ReturnStack { get; private set; } = new();
    public Stack<double> Floats { get; set; } = new();
    public Stack<BigInteger> Bigs { get; set; } = new();
    public Memory Memory { get; } = new(Reserved);
    public Tokenizer Tokens => text.Tokens;
    public Blocks Blocks { get; }
    public List<Source> Sources => text.Sources;
    public LoopStack Loops { get; private set; } = new();
    public long[] Locals { get; private set; } = new long[64];
    public int Depth { get; set; }
    public int CaughtDepth { get; private set; }
    public int LocalBase { get; set; }
    public int LocalTop { get; set; }
    public WordList Forth { get; }
    public List<WordList> WordLists { get; } = [];
    public IReadOnlyList<WordList> Order => text.Order;
    public Output Output { get; }
    public Input Input { get; }
    public int Precision { get; set; } = StartPrecision;
    public bool ExactFloats { get; set; } = true;
    public long UuidTime { get; set; }
    public int UuidCounter { get; set; }
    public int TokenStart {
        get => text.TokenStart;
        set => text.TokenStart = value;
    }
    public List<string> Exceptions { get; } = [];
    public List<Option> Options { get; } = [];
    public string SettingsFile { get; set; } = "";
    public string SettingsPrefix { get; set; } = "";
    public bool OptionsParsed { get; set; }
    public List<string> Included { get; } = [];
    public HashSet<string> Loaded { get; } = [];
    public DiskSystem Disk { get; }
    public FileSystem FileSystem =>
        Job.Mount is not { } mount
            ? Disk
            : TryGetSystem(mount.Address, out var system) && ReferenceEquals(system, mount.System)
                ? system
                : FreedSystem.Instance;

    public Bundle? Bundle {
        get => Disk.Bundle;
        set => Disk.Bundle = value;
    }
    public string? Main { get; set; }
    public Release? Version { get; init; } = Release.Current;
    public Project? Project { get; set; }
    public Dictionary<string, Scope> PackageScopes { get; } = [];
    public Home? PackageHome { get; set; }
    public Dictionary<string, WordList> PackageLists { get; } = [];
    public Dictionary<string, Word[]> PackageWords { get; } = [];
    public FirstPartySystem FirstParty => field ??= new(this);
    public Dictionary<string, Attempt> Loading { get; } = [];
    public int BuiltInLists { get; }
    public Dictionary<string, string> Replacements { get; } = [with(StringComparer.OrdinalIgnoreCase)];
    public Dictionary<string, object> Patterns { get; } = [with(StringComparer.Ordinal)];
    public Dictionary<string, object> AnchoredPatterns { get; } = [with(StringComparer.Ordinal)];
    public Scheduler Scheduler { get; }
    public Job Job { get; private set; }
    public Compiler Compiler => text.Compiler;
    public Dictionary<string, Effect>.AlternateLookup<ReadOnlySpan<char>> Declarations { get; } = new Dictionary<string, Effect>().GetAlternateLookup<ReadOnlySpan<char>>();
    public Testing Testing { get; } = new();
    public CInterface Native { get; } = new();
    public int UserUsed { get; set; } = 1;
    public List<int> CatchRestores { get; } = [];
    public List<int> UserStrings { get; } = [];
    public List<Interface> Interfaces { get; } = [];
    public List<Implementation> Implementations { get; } = [];
    public Dictionary<string, long> Drivers { get; } = [with(StringComparer.Ordinal)];
    public Action<string, string, string?, int, int>? Warned { get; set; }
    public IDebugger? Debugger { get; set; }
    public Profile? Profile { get; set; }
    public Word[]?[] LibraryTargets { get; set; } = [];

    public bool Inspecting {
        get;
        init {
            field = value;
            Blocks.ReadOnly = value;
        }
    }

    public Source Source => text.Source;

    public long Pad => Job.Pad ??= Buffer();

    public long Pictured => Job.Pictured ??= Buffer();

    public bool IsDecimal {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Memory.Cells[Base] == 10;
    }

    public int Radix {
        get {
            var value = Memory[Base];
            return value is >= 2 and <= 36 ? (int)value : 0;
        }
    }

    public bool Interrupted {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => interrupted;
    }

    public bool Pressed => pressed;

    public void Press() {
        pressed = true;
        interrupted = true;
    }

    public void Wake() =>
        interrupted = true;

    public void Settle(bool expired) {
        interrupted = false;
        
        Interlocked.MemoryBarrier();

        if (pressed || expired || Output.Lost is not null) {
            interrupted = true;
        }
    }

    public void Dismiss(bool expired) {
        pressed = false;
        Settle(expired);
    }

    public bool IsCompiling {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => text.Compiling;
        set {
            text.Compiling = value;
            Memory[Compiling] = value ? -1 : 0;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryFind(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) {
        if (text.SimpleOrder) {
            return Forth.TryGet(name, out word);
        }

        return TryFindOrdered(name, out word);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool TryFindOrdered(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) {
        foreach (var list in text.Order) {
            if (TryFind(list, name, out word)) {
                return true;
            }
        }

        word = null;
        return false;
    }

    public bool TryFind(WordList list, ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        list.TryGet(name, out word) && (Compiler.Library is null || IsLoaded(word));

    private bool IsLoaded(Word word) =>
        word is not LibraryWord { Library.Number: var number } || LibraryTargets.ElementAtOrDefault(number) is not null;

    public IEnumerable<Word> Contents(WordList list, bool hidden = false) {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = list.History.Count - 1; i >= list.Hidden; i--) {
            var word = list.History[i];
            if (hidden || seen.Add(word.Name)) {
                yield return word;
            }
        }

        foreach (var word in list.BuiltIns) {
            if (hidden || seen.Add(word.Name)) {
                yield return word;
            }
        }
    }

    public void SetOrder(IEnumerable<WordList> lists) =>
        SetOrder(text, lists);

    private void SetOrder(TextInterpreter text, IEnumerable<WordList> lists) {
        text.Order.Clear();
        text.Order.AddRange(lists);
        text.SimpleOrder = text.Compiler.Library is null && text.Order is [var only] && only == Forth;

        if (!text.SimpleOrder && text.Compiler.Library is null) {
            Searching(text.Order);
        }
    }

    private void Searching(List<WordList> order) {
        for (var i = 0; i < order.Count; i++) {
            if (!searched.Add(order[i]) || !Hides(order[i])) {
                continue;
            }

            foreach (var word in order[i].BuiltIns) {
                if (order.Skip(i + 1).FirstOrDefault(other => other.TryGet(word.Name, out var found) && !other.HasBuiltIn(found)) is { } below) {
                    Warn($"{word.Name} in {order[i].Name} hides {word.Name} in {below.Name}.", "hidden-word");
                }
            }
        }
    }

    private bool Hides(WordList list) =>
        list.Name != "PROJECT" && WordLists.IndexOf(list) is var index && index > 0 && index < BuiltInLists;

    public Result Interpret(TextInterpreter other, Func<Result> run) {
        var previous = text;
        var job = Job;
        var held = job.Text;

        previous.In = Memory[In];
        previous.Blk = Memory[Blk];
        text = other;
        job.Text = other;
        Memory[Compiling] = other.Compiling ? -1 : 0;
        Tokens.Reset(other.Source);

        try {
            return run();
        }
        finally {
            text = previous;
            job.Text = held;
            Memory[In] = previous.In;
            Memory[Blk] = previous.Blk;
            Memory[Compiling] = previous.Compiling ? -1 : 0;
        }
    }

    public TextInterpreter Inherit() {
        var source = new StringSource("", 0);
        var inherited = new TextInterpreter(Memory, new Compiler(Compiler.Current) { Latest = Compiler.Latest, Nameless = Compiler.Nameless }) { Source = source };

        inherited.Sources.Add(source);
        SetOrder(inherited, text.Order);

        return inherited;
    }

    public bool TryGetWordList(long id, [MaybeNullWhen(false)] out WordList list) {
        list = WordLists.Find(candidate => candidate.Id == id);
        return list is not null;
    }

    public WordList CreateWordList(string? name = null) {
        var id = Compiler.Library is null ? WordLists.Max(candidate => candidate.Id) + 1 : Math.Min(WordLists.Min(candidate => candidate.Id), 0) - 1;
        var list = new WordList(id, name, []);
        WordLists.Add(list);
        return list;
    }

    public bool NumberNames { get; private set; }

    public void Define(string name, Word word, int column = 0) {
        NumberNames |= Number.TryParse(name, 10, out _, out _) != NumberKind.None;
        word.Name = name;

        var list = Compiler.Implementing is { } implementing && implementing.Claim(word) ? implementing.List : Compiler.Current;

        word.Private = Job.Scope is { } scope && (!PackageLists.TryGetValue(scope.Root, out var own) || !ReferenceEquals(list, own));

        if (!ReferenceEquals(word.Body?.Owner, word)) {
            Place(word);
        }

        if (list == Compiler.Current && Memory[Warnings] != 0) {
            if (list.TryGet(name, out var replaced)) {
                Redefined(list, word, replaced, column);
            }

            if (Compiler.Library is null) {
                Hidden(list, word, column);
            }
        }

        list.Add(word);
        Compiler.Latest = word;
        Compiler.Nameless = false;
    }

    private void Redefined(WordList list, Word word, Word replaced, int column) {
        var builtIn = list.HasBuiltIn(word.Name);

        if (!builtIn && Memory[Warnings] > -2) {
            return;
        }

        var line = word.File is null ? 0 : word.Line;
        var message = list.HasBuiltIn(replaced)
            ? $"{word.Name} replaces a built-in word."
            : replaced.File is { } file
                ? $"{word.Name} replaces the definition at {Words.Shown(file)}:{replaced.Line}."
                : $"{word.Name} replaces an earlier definition.";

        Warn(message, "redefined", line, column);
    }

    private void Hidden(WordList list, Word word, int column) {
        for (var i = 1; i < BuiltInLists; i++) {
            if (WordLists[i] is { Name: not "PROJECT" } other && other != list && searched.Contains(other) && other.TryGet(word.Name, out _)) {
                Warn($"{word.Name} has the name of a word in the {other.Name} word list, so ALSO {other.Name} hides it.", "hidden-word", word.File is null ? 0 : word.Line, column);
            }
        }
    }

    public void Place(Word word) {
        for (var i = Sources.Count - 1; i >= 0; i--) {
            if (Sources[i] is FileSource file) {
                word.File = file.FullPath;
                word.Line = file.Line;
                
                return;
            }

            if (Sources[i] is not StringSource) {
                return;
            }
        }
    }

    public IEnumerable<Word> Definitions() {
        var named = new HashSet<Word>(ReferenceEqualityComparer.Instance);

        foreach (var list in WordLists) {
            foreach (var word in list.History) {
                if (word.Body is not null && named.Add(word)) {
                    yield return word;
                }
            }
        }

        foreach (var word in tokenWords) {
            if (word.Body is { Library: null, Owner: var owner } && (owner.Name.Length == 0 || named.Contains(owner)) && !named.Contains(word)) {
                yield return word;
            }
        }
    }

    public long ExecutionToken(Word word) {
        if (!wordTokens.TryGetValue(word, out var token)) {
            tokenWords.Add(word);
            wordTokens[word] = token = tokenWords.Count;
        }

        return token;
    }

    public bool TryGetWord(long token, [MaybeNullWhen(false)] out Word word) {
        var valid = token >= 1 && token <= tokenWords.Count;
        word = valid ? tokenWords[(int)token - 1] : null;
        return valid;
    }

    public long NameAddress(Word word) {
        if (!names.TryGetValue(word, out var address)) {
            address = Memory.Allocate(word.Name.Length);
            Memory.Store(address, word.Name);
            names[word] = address;
        }

        return address;
    }

    public Definition Begin(Word word, bool named) {
        Place(word);

        return Compiler.Begin(word, named);
    }

    public void Compile(Instruction instruction, Effect effect) =>
        Compile(new Word(instruction) { Effect = effect });

    public void Compile(Word word) {
        var definition = Compiler.Definition!;
        definition.Code.Add(word);
        definition.Positions.Add(definition.Locate(Source, TokenStart));
    }

    public void Warn(string message, string name, int line = 0, int column = 0) {
        if (Memory[Warnings] == 0) {
            return;
        }

        if (Warned is { } warned) {
            if (Reading() is ({ } file, var at)) {
                warned(message, name, file.FullPath, line > 0 ? line : file.Line, column > 0 ? column : at);
            }
            else {
                warned(message, name, null, line, column);
            }

            return;
        }

        if (Location(line, column) is not { } location) {
            warnings.Add(message);
            return;
        }

        Output.EndLineBefore(errors);
        errors.WriteLine(Reading() is null
            ? $"{Output.Margin}{location}: {Caution("Warning:")} {message}"
            : $"{Output.Margin}{location}: {Caution("warning:")} {message} [{name}]");
    }

    public string? Location(int line = 0, int column = 0) =>
        Location(Placing(), line, column);

    public string? Location(TextInterpreter text, int line = 0, int column = 0) {
        if (Reading(text) is { } reading) {
            return $"{Words.Shown(reading.File.FullPath)}:{(line > 0 ? line : reading.File.Line)}{(column < 0 ? "" : $":{(column > 0 ? column : reading.Column)}")}";
        }

        var sources = text.Sources;

        for (var i = sources.Count - 1; i >= 0; i--) {
            if (sources[i] is BlockSource block) {
                return $"Block {block.Block}";
            }

            if (sources[i] is not StringSource) {
                return null;
            }
        }

        return null;
    }

    public (FileSource File, int Column)? Reading() =>
        Reading(Placing());

    public static (FileSource File, int Column)? Reading(TextInterpreter text) {
        var sources = text.Sources;

        for (var i = sources.Count - 1; i >= 0; i--) {
            if (sources[i] is FileSource file) {
                return (file, (i == sources.Count - 1 ? text.TokenStart : file.TokenStart) + 1);
            }

            if (sources[i] is not StringSource) {
                return null;
            }
        }

        return null;
    }

    public TextInterpreter Placing() =>
        Job == Scheduler.Operator || Location(text) is not null ? text : Scheduler.Operator.Text!;

    private string Caution(string text) => Theme.Paint(text, Role.Warning, errors == Console.Error && Theme.OnErrors);

    public void WriteErrors(List<string> lines) {
        Output.EndLineBefore(errors);

        foreach (var line in lines) {
            errors.WriteLine(line);
        }
    }

    public IReadOnlyList<string> Unreported => warnings;

    public void ReportWarnings() {
        if (warnings.Count == 0) {
            return;
        }

        Output.EndLineBefore(errors);

        foreach (var warning in warnings) {
            errors.WriteLine($"{Output.Margin}{Caution("Warning:")} {warning}");
        }

        warnings.Clear();
    }

    public void Push(Source source) {
        if (Sources.Count > 0) {
            Source.Position = Memory[In];
            Source.TokenStart = TokenStart;
        }

        Sources.Add(source);
        text.Source = source;
        Tokens.Reset(source);
    }

    public void Pop() {
        var source = Sources[^1];
        Sources.RemoveAt(Sources.Count - 1);

        if (source.Buffer >= 0) {
            Memory.TryFree(source.Buffer);
            source.Buffer = -1;
        }

        if (Sources.Count > 0) {
            text.Source = Sources[^1];
            TokenStart = Source.TokenStart;
            Tokens.Reset(Source, Source.Position);
        }
    }

    public bool Refill() {
        if (!Source.Refill()) {
            return false;
        }

        Reload();
        return true;
    }

    public void Reload() {
        Forget(Depth);
        Tokens.Reset(Source);
        Compiler.Definition?.Continue(Source);
    }

    public Error? Rethrown(long code, bool left = true) {
        var caught = Job.Caught;

        for (var i = caught.Count - 1; i >= 0 && caught[i].Depth == Depth; i--) {
            if (caught[i].Error.Code == code && (left || !caught[i].Left)) {
                return caught[i].Error;
            }
        }

        return null;
    }

    public long Ior(Error error) {
        var caught = Job.Caught;

        for (var i = caught.Count - 1; i >= 0 && caught[i].Depth == Depth; i--) {
            if (caught[i] is { Left: true } entry && entry.Error.Code == error.Code) {
                caught.RemoveAt(i);
                break;
            }
        }

        caught.Add((error, Depth, true));
        CaughtDepth = Depth;

        return error.Code;
    }

    public long Ior(long code, string text) =>
        Ior(new Error(code, text));

    public void Given(Error error) {
        Job.Caught.Add((error, Depth + 1, true));
        CaughtDepth = Depth + 1;
    }

    public Error? Reason(long code) {
        var caught = Job.Caught;

        for (var i = caught.Count - 1; i >= 0 && caught[i].Depth == Depth; i--) {
            if (caught[i] is { Left: true } entry && entry.Error.Code == code) {
                return entry.Error;
            }
        }

        return null;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Returned(int depth) {
        var caught = Job.Caught;
        Error? kept = null;

        if (Stack.Count > 0 && Stack.Peek() is not 0 and var code) {
            for (var i = caught.Count - 1; i >= 0 && caught[i].Depth >= depth; i--) {
                if (caught[i] is { Left: true } entry && entry.Depth == depth && entry.Error.Code == code) {
                    kept = entry.Error;
                    break;
                }
            }
        }

        Forget(depth);

        if (kept is not null) {
            Ior(kept);
        }
    }

    public bool Closed(long id) =>
        id > StandardError && id < nextFile && !files.ContainsKey(id) && !folders.ContainsKey(id) || Memory.WasFreed(id);

    public Error Unopened(long code, long id) =>
        new(
            code,
            Closed(id)
            ? $"Requires an open file id, but {Errors.Fid(id)} is closed."
            : $"Requires an open file id, not {Errors.Fid(id)}."
        );

    public Error UnopenedFolder(long code, long id) =>
        new(
            code,
            Closed(id)
            ? $"Requires an open folder id, but folder id {id} is closed."
            : $"Requires an open folder id, not folder id {id}."
        );

    public void Caught(Error error, int depth) {
        Forget(depth);
        Job.Caught.Add((error, depth, false));
        CaughtDepth = depth;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Forget(int depth) {
        var caught = Job.Caught;
        var kept = caught.Count;

        while (kept > 0 && caught[kept - 1].Depth >= depth) {
            kept--;
        }

        caught.RemoveRange(kept, caught.Count - kept);
        CaughtDepth = kept > 0 ? caught[kept - 1].Depth : 0;
    }

    public long SourceAddress() {
        var source = Source;
        if (source is StringSource text) {
            return text.Address;
        }

        if (source.Block > 0 && Blocks.TryFind(source.Block, out var block)) {
            return block;
        }

        if (!source.Materialized) {
            if (source.Buffer < 0) {
                source.Buffer = Memory.Allocate(Math.Max(source.Text.Length, 80));
            }

            Memory.Store(source.Buffer, source.Text);
            source.Materialized = true;
        }

        return source.Buffer;
    }

    public bool Strict { get; set; }

    public long Registrations => registrations;

    public long Register() =>
        ++registrations;

    public Result Transient(ReadOnlySpan<char> text, out long address, out long length) =>
        Lend(text, false, out address, out length);

    public Result Literal(ReadOnlySpan<char> text, out long address, out long length) =>
        Lend(text, true, out address, out length);

    private Result Lend(ReadOnlySpan<char> text, bool literal, out long address, out long length) {
        address = length = 0;

        if (text.Length > Memory.Limit) {
            foreach (var _ in text.EnumerateRunes()) {
                length++;
            }

            if (length > Memory.Limit) {
                return Errors.TooLong();
            }
        }

        var size = Math.Min(text.Length, Memory.Limit);

        if (!(literal ? TryLendLiteral(size, out address) : TryLend(size, out address))) {
            return Errors.NoBlocks();
        }

        length = Memory.Store(address, text);

        if (Strict && !literal) {
            Retire(address);
        }

        return Result.Ok;
    }

    public Result Transient(ReadOnlySpan<long> codes, out long address) {
        address = 0;

        if (codes.Length > Memory.Limit) {
            return Errors.TooLong();
        }

        if (!TryLend(codes.Length, out address)) {
            return Errors.NoBlocks();
        }

        codes.CopyTo(Memory.Span(address, codes.Length));

        if (Strict) {
            Retire(address);
        }

        return Result.Ok;
    }

    public Result Transient(ReadOnlySpan<byte> bytes, out long address) {
        address = 0;

        if (bytes.Length > Memory.Limit) {
            return Errors.TooLong();
        }

        if (!TryLend(bytes.Length, out address)) {
            return Errors.NoBlocks();
        }

        var cells = Memory.Span(address, bytes.Length);

        for (var i = 0; i < bytes.Length; i++) {
            cells[i] = bytes[i];
        }

        if (Strict) {
            Retire(address);
        }

        return Result.Ok;
    }

    private bool TryLend(int length, out long address) {
        Memory.Leaks?.Lent();

        if (Strict) {
            return Memory.TryAllocate(Math.Max(length, 1), out address);
        }

        var job = Job;
        var slots = job.Transient ??= new long[8];
        var index = job.NextTransient;
        job.NextTransient = (index + 1) % slots.Length;

        return TryTake(ref slots[index], length, out address);
    }

    private bool TryLendLiteral(int length, out long address) {
        var job = Job;
        var slots = job.Literals ??= new long[8];
        var index = job.NextLiteral;
        job.NextLiteral = (index + 1) % slots.Length;

        if (Strict && slots[index] != 0) {
            Memory.TryFree(slots[index]);
            slots[index] = 0;
        }

        return TryTake(ref slots[index], length, out address);
    }

    private bool TryTake(ref long slot, int length, out long address) {
        if (slot == 0) {
            if (!Memory.TryAllocate(Math.Max(length, Job.TransientSize), out slot)) {
                slot = 0;
                address = 0;
                return false;
            }
        }
        else if (Memory.TryGetSize(slot, out var size)) {
            if (size < length) {
                Memory.TryResize(slot, Math.Max(length, Math.Min(size * 2, Memory.Limit)));
            }
            else if (size > Job.LargeTransient && length <= size / 4) {
                Memory.TryResize(slot, Math.Max(length, Job.TransientSize));
            }
        }

        address = slot;

        return true;
    }

    private void Retire(long address) {
        var lent = Job.Lent;

        foreach (var old in lent) {
            Memory.TryFree(old);
        }

        lent.Clear();
        lent.Add(address);
    }

    public long Permanent(string text, out long length) {
        if (!permanent.TryGetValue(text, out var placed)) {
            var address = Memory.Allocate(Math.Max(text.Length, 1));
            placed = permanent[text] = (address, Memory.Store(address, text));
        }

        length = placed.Length;
        return placed.Address;
    }

    public string? Argument(long index) =>
        (ulong)index < (ulong)arguments.Count ? arguments[(int)index] : null;

    public IReadOnlyList<string> Arguments => arguments;

    public void ReplaceArguments(List<string> rest) {
        if (arguments.Count == 0) {
            return;
        }

        arguments.RemoveRange(1, arguments.Count - 1);
        arguments.AddRange(rest);
        
        Memory[ArgumentCount] = arguments.Count;
    }

    public string? NextArgument() {
        if (arguments.Count < 2) {
            return null;
        }

        var argument = arguments[1];
        arguments.RemoveAt(1);
        Memory[ArgumentCount] = arguments.Count;

        return argument;
    }

    public Span<char> Scratch(int length) {
        if (scratch.Length < length) {
            scratch = new char[Math.Max(length, scratch.Length * 2)];
        }

        return scratch.AsSpan(0, length);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void ReserveLocals(int count) {
        if (count > Locals.Length) {
            var locals = Locals;
            Array.Resize(ref locals, Math.Max(count, Locals.Length * 2));
            Locals = locals;
        }

        LocalTop = Math.Max(LocalTop, count);
    }

    public long OpenFile(Fid file) {
        file.Opened = Opening();
        files[nextFile] = file;
        Memory.Leaks?.Opened(nextFile);
        return nextFile++;
    }

    public long Opening() =>
        opened++;

    public long View(long owner, Fid file) {
        foreach (var (view, of) in views) {
            if (of == owner) {
                return view;
            }
        }

        files[nextFile] = file;
        views[nextFile] = owner;

        return nextFile++;
    }

    public bool IsOpen(long id) =>
        files.ContainsKey(id);

    public bool TryGetFile(long id, [MaybeNullWhen(false)] out Fid file) =>
        files.TryGetValue(id, out file) || TryGetValue(id, out file);

    private bool TryGetValue(long id, [MaybeNullWhen(false)] out Fid file) {
        if (Memory.TryGetHandle<Instance>(id, out var instance)) {
            file = instance.File ??= new ForthFid(this, instance);
            return true;
        }

        file = null;
        return false;
    }

    public bool TryGetSystem(long value, [MaybeNullWhen(false)] out FileSystem system) {
        if (Memory.TryGetHandle(value, out system)) {
            return true;
        }

        if (Memory.TryGetHandle<Instance>(value, out var instance)) {
            system = instance.System ??= new ForthSystem(this, instance);
            return true;
        }

        return false;
    }

    public long OpenFolder(Queue<string> entries) {
        folders[nextFile] = entries;
        return nextFile++;
    }

    public bool TryGetFolder(long id, [MaybeNullWhen(false)] out Queue<string> entries) =>
        folders.TryGetValue(id, out entries);

    public bool CloseFolder(long id) =>
        folders.Remove(id);

    public bool CloseFile(long id) {
        if (id <= StandardError || views.ContainsKey(id)) {
            return files.ContainsKey(id);
        }

        if (files.Remove(id, out var file)) {
            Memory.Leaks?.Closed(id);

            foreach (var (view, of) in views) {
                if (of == id) {
                    views.Remove(view);
                    files.Remove(view);
                }
            }

            try {
                file.Close();
                return true;
            }
            catch (IOException exception) when (exception is not Interruption) {
                return false;
            }
        }

        if (TryGetFile(id, out file)) {
            var closer = file.CanClose;

            try {
                file.Close();
            }
            finally {
                if (closer) {
                    Memory.TryFreeHanded(id);
                }
            }

            return true;
        }

        return false;
    }

    public void FlushFiles() {
        var ids = files.Keys.ToArray();
        ids.AsSpan().Sort();

        for (var i = ids.Length - 1; i >= 0 && ids[i] > StandardError; i--) {
            try {
                if (files.TryGetValue(ids[i], out var file)) {
                    file.Flush();
                }
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException or ObjectDisposedException) {
            }
        }
    }

    public void CloseFiles(bool pipes = true) {
        Dictionary<long, long> open = [];

        foreach (var (id, file) in files) {
            if (id > StandardError && !views.ContainsKey(id)) {
                open[file.Opened] = id;
            }
        }

        foreach (var (address, instance) in Memory.Handles<Instance>()) {
            if (instance.Methods(Interface.Closer) is not null) {
                open[instance.Opened] = address;
            }
        }

        Dictionary<long, WritingSystem> writing = [];

        foreach (var (_, system) in Memory.Handles<WritingSystem>()) {
            writing[system.Opened] = system;
        }

        var order = open.Keys.Concat(writing.Keys).ToArray();
        order.AsSpan().Sort();

        for (var i = order.Length - 1; i >= 0; i--) {
            if (writing.TryGetValue(order[i], out var system)) {
                try {
                    system.Finish();
                }
                catch (Interruption) { }

                continue;
            }

            var id = open[order[i]];

            try {
                if (pipes || !files.TryGetValue(id, out var file) || file is not PipeFid) {
                    CloseFile(id);
                }
                else {
                    file.Flush();
                }
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException or ObjectDisposedException) { }
        }
    }

    public Snapshot Snapshot() => new(
        Memory.Here,
        Compiler.Latest,
        Compiler.Nameless,
        WordLists.Count,
        [.. WordLists.Select(list => list.History.Count)],
        [.. text.Order],
        Compiler.Current,
        Included.Count,
        Interfaces.Count,
        Implementations.Count,
        Native.Callbacks.Count,
        tokenWords.Count);

    public HashSet<Word> MadeSince(Snapshot snapshot) {
        var made = new HashSet<Word>(ReferenceEqualityComparer.Instance);

        for (var i = 0; i < WordLists.Count; i++) {
            var history = WordLists[i].History;

            for (var j = i < snapshot.WordListCount ? snapshot.Counts[i] : 0; j < history.Count; j++) {
                made.Add(history[j]);
            }
        }

        for (var i = snapshot.Tokens; i < tokenWords.Count; i++) {
            if (tokenWords[i] is { Name.Length: 0, Body.Library: null } word and not Forgotten) {
                made.Add(word);
            }
        }

        return made;
    }

    public void Forget(Snapshot snapshot, HashSet<Word> words, string marker) {
        foreach (var word in words) {
            word.Action = _ => Forgotten.Fail(word, marker, word);

            if (wordTokens.TryGetValue(word, out var token)) {
                var forgotten = new Forgotten(word, marker);

                tokenWords[token - 1] = forgotten;
                wordTokens[forgotten] = token;
            }
        }

        foreach (var callback in Native.Callbacks) {
            if (words.Contains(callback.Word)) {
                callback.Forgotten = true;
            }
        }

        foreach (var job in Scheduler.Jobs) {
            if (job.Text is { Compiler: { Latest: { } latest } compiler } && words.Contains(latest)) {
                compiler.Latest = snapshot.Latest;
                compiler.Nameless = snapshot.Nameless;
            }
        }
    }

    public void Save(Job job) {
        job.Stack = Stack;
        job.ReturnStack = ReturnStack;
        job.Floats = Floats;
        job.Bigs = Bigs;
        job.Loops = Loops;
        job.Locals = Locals;
        job.LocalBase = LocalBase;
        job.LocalTop = LocalTop;
        job.Depth = Depth;
        Memory[job.Address] = Memory[Base];
        text.In = Memory[In];
        text.Blk = Memory[Blk];
    }

    public void Load(Job job) {
        Stack = job.Stack;
        ReturnStack = job.ReturnStack;
        Floats = job.Floats;
        Bigs = job.Bigs;
        Loops = job.Loops;
        Locals = job.Locals;
        LocalBase = job.LocalBase;
        LocalTop = job.LocalTop;
        Depth = job.Depth;
        CaughtDepth = job.Caught is [.., var (_, depth, _)] ? depth : 0;
        Memory[Base] = Memory[job.Address];
        text = job.Text!;
        Memory[In] = text.In;
        Memory[Blk] = text.Blk;
        Memory[Compiling] = text.Compiling ? -1 : 0;

        if (job.Seals != seals) {
            Seal(job.Seals);
        }

        Job = Output.Job = job;
    }

    public void Seal(Seal[]? applied) {
        seals = applied;

        for (var i = 0; i < BuiltInLists; i++) {
            WordLists[i].Sealed = applied?[i];
        }
    }

    public void Restore(Snapshot snapshot) {
        Scheduler.Forget(snapshot.Here);
        Memory.Restore(snapshot.Here);
        Compiler.Latest = snapshot.Latest;
        Compiler.Nameless = snapshot.Nameless;
        WordLists.RemoveRange(snapshot.WordListCount, WordLists.Count - snapshot.WordListCount);

        for (var i = 0; i < WordLists.Count; i++) {
            WordLists[i].Truncate(snapshot.Counts[i]);
        }

        SetOrder(snapshot.Order.Where(WordLists.Contains));
        Compiler.Current = WordLists.Contains(snapshot.Current) ? snapshot.Current : Forth;
        Included.RemoveRange(snapshot.Included, Included.Count - snapshot.Included);
        Options.RemoveAll(option => option.Address >= snapshot.Here);

        for (var i = snapshot.Implementations; i < Implementations.Count; i++) {
            Implementations[i].Removed = true;
        }

        for (var i = snapshot.Interfaces; i < Interfaces.Count; i++) {
            Interfaces[i].Removed = true;
        }

        Implementations.RemoveRange(snapshot.Implementations, Implementations.Count - snapshot.Implementations);

        for (var i = snapshot.Callbacks; i < Native.Callbacks.Count; i++) {
            Native.Callbacks[i].Removed = true;
        }

        Native.Callbacks.RemoveRange(snapshot.Callbacks, Native.Callbacks.Count - snapshot.Callbacks);
        Interfaces.RemoveRange(snapshot.Interfaces, Interfaces.Count - snapshot.Interfaces);

        foreach (var remaining in Interfaces) {
            remaining.Implementations.RemoveAll(implementation => implementation.Removed);
        }

        foreach (var job in Scheduler.Jobs) {
            if (job.Seals is { } held && held != seals) {
                for (var i = 0; i < BuiltInLists; i++) {
                    held[i].Truncate(WordLists[i].History, WordLists[i].History.Count);
                }
            }

            if (job.Text is not { } other) {
                continue;
            }

            if (other != text) {
                SetOrder(other, [.. other.Order.Where(WordLists.Contains)]);

                if (!WordLists.Contains(other.Compiler.Current)) {
                    other.Compiler.Current = Forth;
                }
            }

            if (other.Compiler.Declaring is { Removed: true }) {
                other.Compiler.Declaring = null;
            }

            if (other.Compiler.Implementing is { Removed: true }) {
                other.Compiler.Implementing = null;
            }
        }
    }

    public void Reset(bool keepStacks) {
        if (!keepStacks) {
            Stack.Clear();
            Floats.Clear();
            Bigs.Clear();
        }

        ReturnStack.Clear();
        Loops.Count = 0;
        Depth = 0;
        Forget(0);
        LocalBase = LocalTop = 0;
        Job.LogFields = [];
        Compiler.Control.Clear();
        Compiler.Definition = null;
        IsCompiling = false;
    }

    public void SaveRestores(Span<long> values) {
        var restores = CatchRestores;

        for (var i = 0; i < values.Length; i++) {
            values[i] = Memory[Job.Address + restores[i]];
        }
    }

    public void PutBackRestores(ReadOnlySpan<long> values) {
        var restores = CatchRestores;

        for (var i = 0; i < values.Length; i++) {
            Memory[Job.Address + restores[i]] = values[i];
        }
    }

    private long Buffer() =>
        Memory.Allocate(BufferSize);
}
