namespace Forth;

internal class Pass {
    private static readonly HashSet<string> Declaratives = [
        with(StringComparer.OrdinalIgnoreCase),
        "variable", "2variable", "fvariable", "constant", "2constant", "fconstant", "value", "2value", "fvalue",
        "create", "buffer:", "defer", "marker", "vocabulary", "synonym",
        "begin-structure", "end-structure", "+field", "field:", "cfield:", "ffield:", "sffield:", "dffield:",
        "interface", "selector", "end-interface", "begin-implementation", "implementation", "end-implementation",
        "package", "private", "public", "end-package", "task", "+user", "$user",
        "c-library", "end-c-library", "c-handle", "c-function", "c-funptr", "c-value", "c-variable", "c-callback",
        "switch", "number-option", "duration-option", "text-option", "immediate", "\\g",
    ];

    private static readonly HashSet<string> Steady = [
        with(StringComparer.OrdinalIgnoreCase),
        "also", "only", "previous", "forth", "definitions", "wordlist", "forth-wordlist", "get-order", "set-order", "get-current", "set-current",
        "hex", "decimal", "dup", "drop", "swap", "over", "rot", "-rot", "nip", "tuck", "2dup", "2drop", "2swap", "2over",
        "+", "-", "*", "/", "mod", "1+", "1-", "2*", "2/", "negate", "abs", "min", "max", "and", "or", "xor", "invert", "lshift", "rshift",
        "CELL", "cells", "cell+", "chars", "char+", "floats", "float+", "aligned", "true", "false", "bl", "warnings", "base", "!",
        "=", "<>", "<", ">", "u<", "u>", "0=", "0<>", "0<", "0>", "within",
        "s\"", "s\\\"", "compare", "str=", "search", "string-prefix?", "string-suffix?",
    ];

    private static readonly Dictionary<Word, string> Trusted = Trust();

    private static readonly string Asked = "PLATFORM";

    private static readonly HashSet<string> Referrers = [
        with(StringComparer.OrdinalIgnoreCase),
        "'", "[']", "postpone", "[compile]", "to", "is", "action-of", "dbg", "help", "see", "locate", "edit", "where", "[defined]", "[undefined]",
    ];

    private static readonly HashSet<string> Evaluators = [
        with(StringComparer.OrdinalIgnoreCase),
        "evaluate", "included", "include-file", "required", "include", "require", "load", "thru",
    ];

    private static readonly HashSet<string> Readers = [
        with(StringComparer.OrdinalIgnoreCase),
        "'", "char", "word", "parse-name",
    ];

    private static readonly HashSet<string> Skippers = [
        with(StringComparer.OrdinalIgnoreCase),
        "parse", "source", ">in", "refill", "save-input", "restore-input",
    ];

    private readonly Reader reader;
    private readonly Analysis analysis;
    private readonly State state;
    private readonly Document document;
    private readonly string path;
    private readonly string[] lines;
    private readonly Reading reading;
    private readonly DocumentSource source;
    private int line;
    private Word? parser;
    private int parsed;
    private string? ran;
    private bool failed;
    private Word? made;
    private Meaning? described;
    private Draft? draft;
    private (int Line, int Start, int End)? trial;
    private string? text;
    private (long Value, Doubt Doubt)? assigned;
    private int floor;
    private readonly HashSet<long> settings = [];
    private readonly List<Choice> choices = [];

    public Pass(Reader reader, Analysis analysis, string path, string[] lines, string? package) {
        this.reader = reader;
        this.analysis = analysis;
        this.path = path;
        this.lines = lines;
        state = analysis.State;
        document = new Document(path, lines, package);
        reading = new Reading { Lines = true, Learns = false, Marked = Marked, Parses = Parses };
        source = new DocumentSource(path, lines, FirstParty.IsFile(path) ? state.FirstParty : null);
        floor = state.Stack.Count;
    }

    private static Dictionary<Word, string> Trust() {
        var trusted = new Dictionary<Word, string>(ReferenceEqualityComparer.Instance);

        foreach (var name in Declaratives.Concat(Steady).Concat(Words.Lists.Keys)) {
            if (Words.Dictionary.TryGetValue(name, out var word)) {
                trusted[word] = name.ToLowerInvariant();
            }
        }

        foreach (var word in Interface.BuiltIns) {
            trusted[word] = word.Name.ToLowerInvariant();
        }

        return trusted;
    }

    public void Run() {
        if (!reader.Enter(path)) {
            return;
        }

        analysis.Documents.TryAdd(path, document);

        try {
            for (line = 0; line < lines.Length; line++) {
                var current = lines[line];

                analysis.Spend(1);

                document.Orders[line] = [.. state.Order];
                document.Ticks[line] = analysis.Tick;
                reading.Line = line;

                if (line == 0 && current.StartsWith("#!", StringComparison.Ordinal)) {
                    document.Marks[0].Add(new(0, current.Length, Role.Comment));
                    continue;
                }

                document.Opens[line] = reading.Open;
                document.Marks[line] = Highlighter.Scan(state, current, reading);
            }

            document.Opens[lines.Length] = reading.Open;

            line = Math.Max(0, lines.Length - 1);
            Abandon();
            Finish();
        }
        catch (OperationCanceledException) when (!analysis.Cancellation.IsCancellationRequested) {
            analysis.Complete = false;
            Report(Math.Min(line, Math.Max(0, lines.Length - 1)), 0, 0, "Not checked from here on, since checking the program took too long.", Severity.Information, "stopped");
            throw;
        }
        finally {
            reader.Leave(path);
        }
    }

    private string[] Parses(Word word) {
        var items = Highlighter.Parsed(word);

        return items.Length > 0 || !analysis.Defined.TryGetValue(word, out var symbol) ? items
            : symbol.Skips ? ["ccc<eol>"]
            : symbol.Reads ? ["name"]
            : items;
    }

    private void Marked(Mark mark) {
        analysis.Spend(1);

        var token = lines[line][mark.Start..mark.End];
        var expects = draft is { Expects: true };

        draft?.Expects = false;

        if (mark.Word is { } word) {
            Use(mark, word, token);
            return;
        }

        switch (mark.Role) {
            case Role.Unknown:
                Unknown(mark, token);
                break;

            case Role.Number when mark.Item is null && !reading.Compiling:
                Literal(token);
                break;

            case Role.Comment when expects && token.StartsWith('('):
                draft!.Comment = draft.Comment is null ? token
                    : Contract.Parse(token) is null ? draft.Comment
                    : $"{draft.Comment} {token}";
                draft.Expects = true;
                break;

            case Role.Text when !reading.Compiling && parser is { Name: "s\"" or "s\\\"" } quote && Highlighter.IsBuiltIn(quote):
                text = token.EndsWith('"') ? token[..^1] : token;
                break;

            case Role.Name when mark.Item is not (null or "local"):
                Name(mark, token);
                break;
        }
    }

    private void Use(Mark mark, Word word, string token) {
        var builtIn = Highlighter.IsBuiltIn(word);
        var name = builtIn ? word.Name.ToLowerInvariant() : "";
        var quoted = text;

        document.Uses[line].Add(new(line, mark.Start, mark.End, word));

        parser = word;
        parsed = mark.Start;
        ran = null;
        failed = false;
        made = null;
        described = null;
        text = null;
        assigned = null;

        if (reading.Compiling) {
            Compiled(mark, word, name, builtIn);
            return;
        }

        if (builtIn && word.CompileOnly && (word.Immediate || draft is null)) {
            Report(line, mark.Start, mark.End, $"{token}: Only valid inside a definition.", Errors.CompileOnly);
            Clear();
            return;
        }

        switch (name) {
            case ":" or ":noname":
                draft = new Draft(name, line, mark.Start) { Expects = name == ":noname" };
                return;

            case "t{":
                if (trial is { } open) {
                    Report(open.Line, open.Start, open.End, $"{lines[open.Line][open.Start..open.End]}: Unclosed T{{.", Errors.ControlMismatch);
                }

                trial = (line, mark.Start, mark.End);
                Clear();
                return;

            case "}t":
                trial = null;
                Clear();
                return;

            case "included" or "required":
                if (quoted is not null) {
                    Follow(quoted, name == "required", token, mark.Start, mark.End);
                }
                else {
                    Guess();
                }

                Clear();
                return;

            case "evaluate" or "include-file" or "load" or "thru" or "parse" or "word" or ">in" or "source" or "refill" or "restore-input":
                Guess();
                Clear();
                return;

            case "[if]" when draft is null:
                Fork();
                return;

            case "[else]" when draft is null:
                Otherwise();
                return;

            case "[then]" when draft is null:
                Join();
                return;

            case "[defined]" or "[undefined]":
                return;

            case "to":
                Sync();
                assigned = state.Stack.Count > floor ? (state.Stack.Peek(), analysis.Doubts[^1]) : null;
                Clear();
                return;

            case "environment?":
                Environment(mark, word);
                return;
        }

        var target = Resolve(word);

        if (Trusted.TryGetValue(target, out var trusted)) {
            if (Ready(target, trusted)) {
                Execute(mark, target, trusted);
                return;
            }
        }
        else if (analysis.Defined.TryGetValue(target, out var meant) && meant.Meaning is { } meaning) {
            Apply(meaning);
            return;
        }

        if (!builtIn && analysis.Defined.TryGetValue(word, out var symbol)) {
            var items = Highlighter.Parsed(word);

            trial = symbol.Trials ? null : trial;

            if (symbol.Defines || symbol.Evaluates || symbol.Reads && items.Length == 0 || symbol.Skips && !items.Any(item => item.StartsWith("ccc", StringComparison.Ordinal))) {
                Guess();
            }
        }

        Clear();
    }

    private void Compiled(Mark mark, Word word, string name, bool builtIn) {
        if (draft is not { } definition) {
            return;
        }

        if (!builtIn) {
            if (word.Immediate) {
                definition.Safe = false;
            }
            else {
                Inherit(definition, word, name);
            }

            if (Highlighter.Ends(word)) {
                Close(mark);
            }

            return;
        }

        switch (name) {
            case ";":
                Close(mark);
                return;

            case "[":
                definition.Safe = false;
                return;
        }

        Inherit(definition, word, name);
    }

    private void Inherit(Draft definition, Word word, string name) {
        if (name.Length > 0) {
            definition.Defines |= name == ":" || Declaratives.Contains(name) && Highlighter.Parsed(word).Length > 0;
            definition.Evaluates |= Evaluators.Contains(name);
            definition.Reads |= Readers.Contains(name);
            definition.Skips |= Skippers.Contains(name);
            definition.Trials |= name == "}t";
            definition.Refills |= name is "refill" or "source-id";
        }
        else if (analysis.Defined.TryGetValue(word, out var symbol)) {
            definition.Defines |= symbol.Defines;
            definition.Evaluates |= symbol.Evaluates;
            definition.Reads |= symbol.Reads;
            definition.Skips |= symbol.Skips;
            definition.Trials |= symbol.Trials;
            definition.Refills |= symbol.Refills;
            definition.Parses |= symbol.Parses;
        }
    }

    private void Ticked(Word word) {
        var name = Highlighter.IsBuiltIn(word) ? word.Name.ToLowerInvariant() : "";

        if (reading.Compiling && draft is { } definition) {
            Inherit(definition, word, name);
            return;
        }

        var effects = new Draft("'", line, 0);

        Inherit(effects, word, name);

        if (effects.Dynamic) {
            Guess();
        }
    }

    private void Name(Mark mark, string token) {
        if (parser is not { } word) {
            return;
        }

        var builtIn = Highlighter.IsBuiltIn(word);
        var name = builtIn ? word.Name.ToLowerInvariant() : "";

        if (name == ":" && draft is { Symbol: null } definition && !reading.Compiling) {
            definition.Symbol = new Symbol(token, ":", path, line, mark.Start, mark.End, definition.Line == line ? definition.Start : mark.Start);
            definition.Expects = true;
            return;
        }

        if (name is "include" or "require" && !reading.Compiling) {
            Follow(token, name == "require", lines[line][parsed..(parsed + word.Name.Length)], parsed, mark.End);
            return;
        }

        if (Referrers.Contains(name)) {
            if (name is "postpone" or "[compile]" && reading.Compiling && draft is { } postponing && state.TryFind(token, out var postponed) && Highlighter.Parses(postponed)) {
                postponing.Parses = true;
            }

            if (name is "'" or "[']" && state.TryFind(token, out var ticked)) {
                Ticked(ticked);
            }

            if (!(name is "to" or "is" or "action-of" && reading.IsLocal(token))) {
                Reference(mark, token, report: name is not ("[defined]" or "[undefined]"), tested: name is "[defined]" or "[undefined]");

                if (name == "to") {
                    Assign(token);
                }
            }

            if (name is "[defined]" or "[undefined]" && !reading.Compiling && draft is null) {
                Push(state.TryFind(token, out _) == (name == "[defined]") ? -1 : 0, analysis.Conditional.GetValueOrDefault(token));
            }

            return;
        }

        if (ran is not null) {
            if (made is { } defined && token.Equals(defined.Name, StringComparison.OrdinalIgnoreCase)) {
                Declare(defined, word.Name, mark, described);
                made = null;
            }
            else if (failed) {
                var placeholder = new Word(_ => Result.Ok) { Effect = Effect.Unknown, Source = $"{word.Name} {token}" };

                At(line, parsed, () => {
                    state.Define(token, placeholder);
                    return Result.Ok;
                });
                Declare(placeholder, word.Name, mark);
                failed = false;
            }
            else if (ran == "synonym") {
                Reference(mark, token, report: true);
            }

            return;
        }

        if (!builtIn) {
            Reference(mark, token, report: false);
        }
    }

    private void Reference(Mark mark, string token, bool report, bool tested = false) {
        if (state.TryFind(token, out var word)) {
            document.Uses[line].Add(new(line, mark.Start, mark.End, word, Tested: tested));
        }
        else if (report) {
            Unknown(mark, token);
        }
    }

    private void Unknown(Mark mark, string token) {
        if (draft is { } definition && reading.Compiling) {
            definition.Safe = false;
        }

        if (analysis.Elsewhere > 0) {
            document.Elsewhere.Add((line, mark.Start, mark.End));
            return;
        }

        Report(line, mark.Start, mark.End, $"{token}: {Errors.Unrecognized("Unable to recognize word.", token)}", Errors.Undefined);
    }

    private void Declare(Word word, string definer, Mark mark, Meaning? meaning = null) {
        var symbol = new Symbol(word.Name, definer, path, line, mark.Start, mark.End, parsed) { Word = word, Tick = ++analysis.Tick, Meaning = meaning };

        Settle(symbol.Name);
        analysis.Symbols.Add(symbol);
        analysis.Defined[word] = symbol;
        document.Uses[line].Add(new(line, mark.Start, mark.End, word, Declares: true));
    }

    private void Close(Mark mark) {
        var definition = draft!;
        draft = null;

        var word = definition.Safe ? Compile(definition, mark) : null;

        if (definition.Symbol is not { } symbol) {
            if (definition.Dynamic) {
                Guess();
            }

            return;
        }

        symbol.LastLine = line;
        symbol.LastEnd = mark.End;
        symbol.Comment = definition.Comment;
        symbol.Defines = definition.Defines;
        symbol.Evaluates = definition.Evaluates;
        symbol.Reads = definition.Reads;
        symbol.Skips = definition.Skips;
        symbol.Trials = definition.Trials;
        symbol.Refills = definition.Refills;
        symbol.Parses = definition.Parses;
        word ??= Placeholder(definition, symbol);
        symbol.Word = word;
        symbol.Tick = ++analysis.Tick;
        Settle(symbol.Name);
        analysis.Symbols.Add(symbol);
        analysis.Defined[word] = symbol;
        document.Uses[symbol.Line].Add(new(symbol.Line, symbol.Start, symbol.End, word, Declares: true));
    }

    private Word? Compile(Draft definition, Mark close) {
        var before = state.Compiler.Latest;
        var closed = false;

        At(definition.Line, definition.Start, () => {
            var source = state.Source;

            while (true) {
                var token = state.Tokens.Next();

                if (token.IsEmpty) {
                    if (!state.Refill()) {
                        return Result.Ok;
                    }

                    continue;
                }

                analysis.Spend(1 + state.Compiler.Control.Count);

                var at = source.Line - 1;

                if (at > line || at == line && state.Tokens.Start >= close.End) {
                    return Result.Ok;
                }

                state.TokenStart = state.Tokens.Start;

                if (Interpreter.Execute(state, token) is Error error) {
                    var framed = error.Within(token);
                    var (row, column) = framed.Opened ?? (source.Line, state.TokenStart + 1);

                    if (analysis.Elsewhere == 0 || framed.Code != Errors.Undefined) {
                        Report(row - 1, column - 1, Reader.End(lines, row - 1, column - 1), framed.Headline, framed.Code);
                    }
                    else {
                        document.Elsewhere.Add((row - 1, column - 1, Reader.End(lines, row - 1, column - 1)));
                    }

                    return Result.Ok;
                }

                if (!state.IsCompiling && state.Compiler.Definition is null) {
                    closed = true;
                    return Result.Ok;
                }
            }
        });

        if (!closed) {
            state.Reset(keepStacks: true);
            return null;
        }

        if (definition.Opener == ":noname") {
            return null;
        }

        return ReferenceEquals(state.Compiler.Latest, before) ? null : state.Compiler.Latest;
    }

    private Word Placeholder(Draft definition, Symbol symbol) {
        var comment = definition.Comment;
        var word = new Word(_ => Result.Ok) {
            Effect = comment is null ? Effect.Unknown : Contract.Parse(comment) ?? Effect.Unknown,
            Verdict = comment is null ? Verdict.Uncommented : Verdict.Unchecked,
            Source = comment is null ? $": {symbol.Name}" : $": {symbol.Name} {comment}",
        };

        At(definition.Line, definition.Start, () => {
            state.Define(symbol.Name, word);
            return Result.Ok;
        });

        return word;
    }

    private void Execute(Mark mark, Word word, string name) {
        var effect = Checker.EffectOf(word);
        var system = name switch {
            "+field" or "field:" or "cfield:" or "ffield:" or "sffield:" or "dffield:" or "private" or "public" or "end-package" => 1,
            "end-structure" => 2,
            _ => 0,
        };
        var doubts = analysis.Doubts;
        var pending = new List<(long Value, Doubt Doubt)>();

        Sync();

        while (state.Stack.Count > floor) {
            pending.Add((state.Stack.Pop(), doubts[^1]));
            doubts.RemoveAt(doubts.Count - 1);
        }

        pending.Reverse();

        for (var i = state.Stack.Count; i < system; i++) {
            Push(0, Doubt.Unknown);
        }

        for (var i = pending.Count; i < effect.Takes - system; i++) {
            Push(0, Doubt.Unknown);
        }

        foreach (var (value, doubt) in pending) {
            Push(value, doubt);
        }

        var floats = state.Floats.Count >= effect.FloatsTaken;

        while (state.Floats.Count < effect.FloatsTaken) {
            state.Floats.Push(0);
        }

        var count = state.Stack.Count;
        var takes = effect.Known ? Math.Min(effect.Takes, count) : count;
        var doubtful = doubts.Skip(count - takes).Aggregate(Doubt.None, Max);

        if (doubtful == Doubt.Address && name is "compare" or "string-prefix?" or "string-suffix?") {
            doubtful = Doubt.None;
        }
        var top = count > 0 ? state.Stack.PeekAt(0) : 0;
        var second = count > 1 ? state.Stack.PeekAt(1) : 0;
        var known = count > 0 && doubts[^1] != Doubt.Unknown;
        var secondKnown = count > 1 && doubts[^2] != Doubt.Unknown;
        var topDoubt = count > 0 ? doubts[^1] : Doubt.Unknown;
        var secondDoubt = count > 1 ? doubts[^2] : Doubt.Unknown;
        var real = state.Floats.Count > 0 ? state.Floats.Peek() : 0;
        var lists = state.WordLists.Count;
        var snapshot = name == "marker" ? state.Snapshot() : null;
        var target = name == "synonym" ? Original(mark) : null;

        if (name == "buffer:" && count > 0) {
            state.Stack.Pop();
            state.Stack.Push(0);
        }

        var before = state.Compiler.Latest;
        var result = At(line, mark.Start, () => {
            state.Tokens.Next();
            state.TokenStart = state.Tokens.Start;

            var result = word.Action(state);
            return result is Error error ? error.In(word) : result;
        });

        ran = name;
        failed = result is not Ok;

        var kept = Math.Min(count - takes, state.Stack.Count);

        doubts.RemoveRange(kept, doubts.Count - kept);

        while (doubts.Count < state.Stack.Count) {
            doubts.Add(doubtful);
        }

        if (!failed && name is "s\"" or "s\\\"" && doubts.Count > 1) {
            doubts[^2] = Max(doubts[^2], Doubt.Address);
        }

        if (!failed && name is "warnings" or "base") {
            settings.Add(state.Stack.Peek());
        }

        reading.Radix = state.Radix is > 0 and var radix ? radix : 10;

        made = ReferenceEquals(state.Compiler.Latest, before) ? null : state.Compiler.Latest;
        floor = system > 0 || name is "begin-structure" or "package" ? state.Stack.Count : Math.Min(floor, state.Stack.Count);

        if (failed && state.Compiler.Definition is not null) {
            state.Reset(keepStacks: true);
        }

        if (failed) {
            return;
        }

        described = name switch {
            "constant" or "value" => new(name) { Cells = [top], Known = known, Doubt = topDoubt },
            "2constant" => new(name) { Cells = [second, top], Known = known && secondKnown, Doubt = Max(topDoubt, secondDoubt) },
            "fconstant" => new(name) { Floats = [real], Known = floats },
            "2value" or "fvalue" or "switch" or "number-option" or "duration-option" or "text-option" or "+user" or "$user" => new(name),
            "variable" or "2variable" or "fvariable" or "create" or "buffer:" or "task" when made is Data data => new(name) { Cells = [data.Address], Known = true },
            "end-interface" when made is Interface declared => new(name) { Cells = [declared.Address], Known = true },
            "begin-structure" when state.Stack.Count > 1 => new(name) { Cell = state.Stack.PeekAt(1) },
            "+field" => new(name) { Offset = second, Known = secondKnown },
            "field:" or "cfield:" or "ffield:" or "sffield:" or "dffield:" => new(name) { Offset = top, Known = known },
            "vocabulary" when state.WordLists.Count > lists => new(name) { List = state.WordLists[^1] },
            "package" when made is PackageWord package => new(name) { List = package.List },
            "marker" => new(name) { Marker = snapshot },
            "synonym" when target is not null => new(name) { Target = target },
            _ => null,
        };

        if (name == "end-structure" && analysis.Symbols.FindLast(symbol => symbol.Meaning is { Maker: "begin-structure" } begun && begun.Cell == second) is { Meaning: { } structure }) {
            structure.Cells = [top];
            structure.Known = known;
        }
    }

    private void Environment(Mark mark, Word word) {
        Sync();

        if (state.Stack.Count - floor < 2 || Doubted(2)) {
            Clear();
            return;
        }

        var kept = state.Stack.Count - 2;
        var doubt = Max(analysis.Doubts[^1], analysis.Doubts[^2]) is var asked and not Doubt.Address ? asked : Doubt.None;
        var platform = false;
        var result = At(line, mark.Start, () => {
            platform = state.Stack.PeekAt(0) == Asked.Length && Asks(state.Memory.Span(state.Stack.PeekAt(1), Asked.Length));
            
            state.Tokens.Next();
            state.TokenStart = state.Tokens.Start;

            return word.Action(state);
        });

        if (result is not Ok) {
            Clear();
            return;
        }

        analysis.Doubts.RemoveRange(kept, analysis.Doubts.Count - kept);

        for (var i = kept; i < state.Stack.Count; i++) {
            analysis.Doubts.Add(platform && i < state.Stack.Count - 1 ? Doubt.Platform : doubt);
        }

        static bool Asks(Span<long> codes) {
            for (var i = 0; i < codes.Length; i++) {
                if (codes[i] is not (>= 0 and <= char.MaxValue) || char.ToUpperInvariant((char)codes[i]) != Asked[i]) {
                    return false;
                }
            }

            return true;
        }
    }

    private void Assign(string token) {
        if (!state.TryFind(token, out var word) || !analysis.Defined.TryGetValue(word, out var symbol) || symbol.Meaning is not { Maker: "value" } value) {
            return;
        }

        if (!reading.Compiling && analysis.Branches == 0 && assigned is { Doubt: not Doubt.Unknown } known) {
            value.Cells = [known.Value];
            value.Known = true;
            value.Doubt = known.Doubt;
        }
        else {
            value.Known = false;
        }
    }

    private void Fork() {
        Sync();

        var (flag, doubt) = state.Stack.Count > floor ? (state.Stack.Pop(), analysis.Doubts[^1]) : (0, Doubt.Unknown);

        Sync();

        var choice = new Choice(doubt, doubt == Doubt.Unknown || flag != 0, Keep(), analysis.Symbols.Count);

        choices.Add(choice);
        reading.Skip = !choice.Read && !choice.Taken;

        if (choice.Read) {
            analysis.Branches++;
        }

        if (choice.Aside) {
            Aside(choice);
        }
    }

    private void Otherwise() {
        if (choices.Count == 0 || choices[^1].Else) {
            return;
        }

        var choice = choices[^1];

        if (!choice.Read) {
            reading.Skip = choice.Taken;
            choice.Else = true;
            return;
        }

        choice.First = Names(choice.Start);
        choice.Start = analysis.Symbols.Count;

        if (choice.Aside) {
            choice.Other = Keep();
            Back(choice);
            Put(choice.Entry);
            choice.Else = true;
        }
        else {
            choice.Kept = Keep();
            Put(choice.Entry);
            choice.Else = true;
            Aside(choice);
        }

        reading.Skip = false;
    }

    private void Join() {
        if (choices.Count == 0) {
            return;
        }

        var choice = choices[^1];

        choices.RemoveAt(choices.Count - 1);

        if (!choice.Read) {
            return;
        }

        var last = Names(choice.Start);
        var conditional = choice.Else ? choice.First! : last;
        Held other;

        conditional.SymmetricExceptWith(choice.Else ? last : []);

        if (choice.Aside) {
            other = Keep();
            Back(choice);
            Put(choice.Else ? choice.Kept! : choice.Entry);
        }
        else {
            other = choice.Else ? choice.Other! : choice.Entry;
        }

        Merge(other, choice.Doubt);
        analysis.Branches--;

        foreach (var name in conditional) {
            analysis.Conditional[name] = Max(analysis.Conditional.GetValueOrDefault(name), choice.Doubt);
        }
    }

    private void Abandon() {
        for (var i = choices.Count - 1; i >= 0; i--) {
            if (choices[i].Aside) {
                Back(choices[i]);
            }

            if (choices[i].Read) {
                analysis.Branches--;
            }

            analysis.Unsure |= (choices[i].Kept ?? choices[i].Other)?.Unsure is true;
        }

        choices.Clear();
    }

    private void Aside(Choice choice) {
        choice.Snapshot = state.Snapshot();

        if (choice.Doubt == Doubt.Platform) {
            analysis.Elsewhere++;
        }
    }

    private void Back(Choice choice) {
        if (choice.Doubt == Doubt.Platform) {
            analysis.Elsewhere--;
        }

        state.Restore(choice.Snapshot!);
    }

    private HashSet<string> Names(int start) =>
        new(analysis.Symbols.Skip(start).Select(symbol => symbol.Name), StringComparer.OrdinalIgnoreCase);

    private void Settle(string name) {
        if (analysis.Branches == 0) {
            analysis.Conditional.Remove(name);
        }
    }

    private Held Keep() {
        Sync();

        var count = state.Stack.Count;
        var cells = new long[count];
        var reals = new double[state.Floats.Count];

        for (var i = 0; i < count; i++) {
            cells[i] = state.Stack.PeekAt(count - 1 - i);
        }

        for (var i = 0; i < reals.Length; i++) {
            reals[i] = state.Floats.PeekAt(reals.Length - 1 - i);
        }

        return new(cells, [.. analysis.Doubts], reals, floor, analysis.Unsure);
    }

    private void Put(Held held) {
        state.Stack.Clear();
        state.Floats.Clear();
        analysis.Doubts.Clear();

        foreach (var cell in held.Cells) {
            state.Stack.Push(cell);
        }

        foreach (var real in held.Floats) {
            state.Floats.Push(real);
        }

        analysis.Doubts.AddRange(held.Doubts);
        floor = held.Floor;
        analysis.Unsure = held.Unsure;
    }

    private void Merge(Held other, Doubt doubt) {
        Sync();

        var doubts = analysis.Doubts;
        var count = state.Stack.Count;
        var same = other.Cells.Length == count;

        for (var i = floor; i < count; i++) {
            var differs = !same || other.Cells[i] != state.Stack.PeekAt(count - 1 - i);

            doubts[i] = Max(Max(doubts[i], same ? other.Doubts[i] : Doubt.None), differs ? doubt : Doubt.None);
        }

        analysis.Unsure |= other.Unsure;
    }

    private static Doubt Max(Doubt first, Doubt second) =>
        first > second ? first : second;

    private Word? Original(Mark mark) {
        var index = mark.End;
        var current = lines[line];

        return Highlighter.Next(current, ref index) is not null && Highlighter.Next(current, ref index) is var (start, end) && state.TryFind(current.AsSpan(start, end - start), out var found) ? found : null;
    }

    private Word Resolve(Word word) {
        for (var i = 0; i < 64 && analysis.Defined.TryGetValue(word, out var symbol) && symbol.Meaning?.Target is { } target; i++) {
            word = target;
        }

        return word;
    }

    private void Apply(Meaning meaning) {
        if (meaning.List is { } list) {
            if (state.WordLists.Contains(list) && state.Order.Count > 0) {
                state.SetOrder([list, .. state.Order.Skip(1)]);
            }

            return;
        }

        if (meaning.Marker is { } snapshot) {
            state.Restore(snapshot);
            Clear();
            return;
        }

        if (!meaning.Known) {
            Clear();
            return;
        }

        if (meaning.Offset is { } offset) {
            Sync();

            if (state.Stack.Count <= floor) {
                Clear();
                return;
            }

            var doubt = analysis.Doubts[^1];

            analysis.Doubts.RemoveAt(analysis.Doubts.Count - 1);
            Push(state.Stack.Pop() + offset, Max(doubt, meaning.Doubt));
            return;
        }

        foreach (var cell in meaning.Cells) {
            Push(cell, meaning.Doubt);
        }

        foreach (var value in meaning.Floats) {
            state.Floats.Push(value);
        }
    }

    private bool Ready(Word word, string name) {
        if (!Steady.Contains(name) && !Words.Lists.ContainsKey(name)) {
            return true;
        }

        Sync();

        var pending = state.Stack.Count - floor;
        var ready = name switch {
            "set-order" => pending > 0 && !Doubted(1) && state.Stack.Peek() is var count && count >= -1 && count < pending && !Doubted((int)count + 1),
            "set-current" => pending > 0 && !Doubted(1),
            "previous" => state.Order.Count > 1,
            "!" => pending >= 2 && !Doubted(2) && settings.Contains(state.Stack.Peek()),
            _ => pending >= Checker.EffectOf(word).Takes,
        };

        if (!ready && name is "set-order" or "set-current" or "previous") {
            Guess();
        }

        return ready;
    }

    private bool Doubted(int depth) =>
        analysis.Doubts.Skip(analysis.Doubts.Count - depth).Any(doubt => doubt == Doubt.Unknown);

    private void Follow(string name, bool require, string word, int start, int end) {
        Location? found = null;
        var problem = At(line, start, () => {
            found = Interpreter.Resolve(state, name, require);
            return Result.Ok;
        });

        if (problem is Error error) {
            var reason = error.Place is { } place ? $"{place}: {error.Headline}" : error.Text;

            analysis.Complete = false;
            Report(line, start, end, $"{word}: {reason}", error.Code, reason);
            return;
        }

        if (found is not { } location) {
            analysis.Complete = false;
            Report(line, start, end, $"{word}: {(require && Packages.IsPackage(name) ? "Package" : "File")} not found: {name}", Errors.MissingFile, $"Package {document.Package} could not load {name}.");
            return;
        }

        var owner = location.Package is { } root ? state.PackageScopes.TryGetValue(root, out var scope) && scope.Name is { } title ? title : Path.GetFileName(root) : null;
        var embedded = location.FileSystem is FirstPartySystem;

        if (owner is not null) {
            document.Requires.Add((line, start, end, owner));
        }

        if (location.Bundled || location.FileSystem is not null && !embedded) {
            return;
        }

        if (!embedded && !analysis.Reads(location.Path)) {
            analysis.Complete = false;
            Report(line, start, end, $"{word}: Not read, since {name} is outside {analysis.Area}.", Severity.Warning, "outside-folder");
            Guess();
            return;
        }

        if (analysis.Depth >= Analysis.Deepest) {
            analysis.Complete = false;
            Report(line, start, end, $"{word}: Not read, since files include each other more than {Analysis.Deepest} deep.", Severity.Warning, "too-deep");
            Guess();
            return;
        }

        var key = Interpreter.Key(location.Path, false, location.FileSystem);

        if (require && state.Included.Contains(key)) {
            return;
        }

        if (!state.Included.Contains(key)) {
            state.Included.Add(key);
        }

        var file = embedded ? location.Path : key;

        if ((embedded ? FirstParty.Text(location.Path)?.ReplaceLineEndings("\n").Split('\n') : reader.Lines(key)) is not { } text) {
            analysis.Complete = false;
            Report(line, start, end, $"{word}: Unable to read {name}", Errors.FileError, $"Package {document.Package} could not read {name}.");
            return;
        }

        var saved = floor;
        var package = owner ?? document.Package;
        var doubts = analysis.Doubts.ToArray();
        var failures = analysis.Failures.Count;
        var unsure = analysis.Unsure;

        analysis.Depth++;

        try {
            if (location.Package is null) {
                new Pass(reader, analysis, file, text, package).Run();
            }
            else {
                analysis.Unsure = false;

                var loaded = At(line, start, () => Packages.Load(state, location, () => {
                    new Pass(reader, analysis, file, text, package).Run();
                    state.Stack.Clear();
                    return Result.Ok;
                }));

                if (loaded is Error failure) {
                    var reason = $"Package {owner}: {(failure.Place is { } place ? $"{place}: {failure.Headline}" : failure.Text)}";

                    analysis.Complete = false;
                    Report(line, start, end, $"{word}: {reason}", failure.Code, reason);
                }

                analysis.Unsure |= unsure;
                analysis.Doubts.Clear();
                analysis.Doubts.AddRange(doubts);

                if (embedded && state.PackageLists.TryGetValue(location.Package, out var list) && list.TryGet(list.Name, out var named) && analysis.Defined.TryGetValue(named, out var symbol)) {
                    symbol.Meaning = new("package") { List = list };
                }
            }
        }
        finally {
            analysis.Depth--;
        }

        if (owner is not null && document.Package is null) {
            Unloaded(failures, word, start, end);
        }

        floor = Math.Min(saved, state.Stack.Count);
        Sync();
    }

    private void Unloaded(int from, string word, int start, int end) {
        HashSet<string> packages = [];
        HashSet<string> skipped = [];
        HashSet<string> reasons = [];

        foreach (var failure in analysis.Failures[from..]) {
            var error = failure.Severity == Severity.Error;

            if ((error ? packages : skipped).Add(failure.Unloaded!) && reasons.Add(failure.Message)) {
                (error ? analysis.Diagnostics : analysis.Unread).Add(failure with { File = path, Line = line, Start = start, End = Math.Max(start, end), Message = $"{word}: {failure.Message}" });
            }
        }
    }

    private void Finish() {
        if (reading.Open is { } open) {
            var at = open.Column - 1;

            if (open.Skipping) {
                Report(open.Line, at, Reader.End(lines, open.Line, at), $"{open.Opener}: Unclosed {open.Opener}.", Errors.Conditional);
            }
            else if (open.Opener == "(") {
                Report(open.Line, at, at + 1, "(: Unclosed comment.", Errors.EndOfFile);
            }
        }

        if (draft is { } definition) {
            draft = null;
            Report(definition.Line, definition.Start, Reader.End(lines, definition.Line, definition.Start), $"Unclosed definition of {definition.Symbol?.Name ?? ":NONAME"}.", Errors.ControlMismatch);

            if (definition.Symbol is { } symbol) {
                symbol.LastLine = line;
                symbol.LastEnd = lines.Length > 0 ? lines[line].Length : 0;
                symbol.Comment = definition.Comment;
                symbol.Word = Placeholder(definition, symbol);
                symbol.Tick = ++analysis.Tick;
                analysis.Symbols.Add(symbol);
                analysis.Defined[symbol.Word] = symbol;
                document.Uses[symbol.Line].Add(new(symbol.Line, symbol.Start, symbol.End, symbol.Word, Declares: true));
            }

            state.Reset(keepStacks: true);
        }

        if (trial is { } unclosed) {
            Report(unclosed.Line, unclosed.Start, unclosed.End, "Unclosed t{.", Errors.ControlMismatch);
        }
    }

    private void Guess() {
        analysis.Guessing = true;
        analysis.Unsure = true;
    }

    private void Report(int row, int start, int end, string message, long code, string? reason = null) {
        var severity = analysis.Unsure && code is Errors.Undefined or Errors.CompileOnly ? Severity.Hint : Severity.Error;

        Report(row, start, end, message, severity, code.ToString(System.Globalization.CultureInfo.InvariantCulture), reason);
    }

    private void Report(int row, int start, int end, string message, Severity severity, string code, string? reason = null) {
        if (document.Package is { } package && (severity == Severity.Error || code is "outside-folder" or "too-deep")) {
            var said = reason ?? (
                severity == Severity.Error
                    ? $"Package {package} could not load: {Words.Shown(path)}:{row + 1}:{start + 1}: {message}"
                    : $"Package {package}: {message}"
            );

            analysis.Failures.Add(new(path, row, start, Math.Max(start, end), severity, said, code, package));
        }

        analysis.Diagnostics.Add(new(path, row, start, Math.Max(start, end), severity, message, code));
    }

    private void Literal(string token) {
        switch (Number.TryParse(token, state.Radix, out var integer, out var real)) {
            case NumberKind.Cell:
                Push((long)integer, Doubt.None);
                break;

            case NumberKind.DoubleCell:
                Push((long)integer, Doubt.None);
                Push((long)(integer >> 64), Doubt.None);
                break;

            case NumberKind.Float:
                state.Floats.Push(real);
                break;
        }
    }

    private void Push(long value, Doubt doubt) {
        Sync();
        state.Stack.Push(value);
        analysis.Doubts.Add(doubt);
    }

    private void Sync() {
        var doubts = analysis.Doubts;
        var count = state.Stack.Count;

        if (doubts.Count > count) {
            doubts.RemoveRange(count, doubts.Count - count);
        }

        while (doubts.Count < count) {
            doubts.Add(Doubt.Unknown);
        }
    }

    private void Clear() {
        while (state.Stack.Count > floor) {
            state.Stack.Pop();
        }

        state.Floats.Clear();
        Sync();
    }

    private Result At(int row, int start, Func<Result> action) {
        state.Push(source);

        try {
            if (!source.TrySeek(row + 1)) {
                return Result.Ok;
            }

            state.Reload();

            var current = lines[row];
            var position = Tokenizer.IsPlain(current) ? start : current[..Math.Min(start, current.Length)].EnumerateRunes().Count();

            state.Tokens.Reset(source, position);
            state.TokenStart = start;

            return action();
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or OperationCanceledException)) {
            return new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
        }
        finally {
            state.Pop();
        }
    }
}
