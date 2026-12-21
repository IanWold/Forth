namespace Forth;

public class Pass {
    private static readonly HashSet<string> Declaratives = [
        with(StringComparer.OrdinalIgnoreCase),
        "VARIABLE", "2VARIABLE", "FVARIABLE", "CONSTANT", "2CONSTANT", "FCONSTANT", "VALUE", "2VALUE", "FVALUE",
        "CREATE", "BUFFER:", "DEFER", "MARKER", "VOCABULARY", "SYNONYM",
        "BEGIN-STRUCTURE", "END-STRUCTURE", "+FIELD", "FIELD:", "CFIELD:", "FFIELD:", "SFFIELD:", "DFFIELD:",
        "INTERFACE", "SELECTOR", "END-INTERFACE", "BEGIN-IMPLEMENTATION", "IMPLEMENTATION", "END-IMPLEMENTATION",
        "PACKAGE", "PRIVATE", "PUBLIC", "END-PACKAGE", "TASK", "+USER",
        "C-LIBRARY", "END-C-LIBRARY", "C-HANDLE", "C-FUNCTION", "C-FUNPTR", "C-VALUE", "C-VARIABLE", "C-CALLBACK",
        "SWITCH", "NUMBER-OPTION", "DURATION-OPTION", "TEXT-OPTION", "IMMEDIATE", "\\G",
    ];

    private static readonly HashSet<string> Steady = [
        with(StringComparer.OrdinalIgnoreCase),
        "ALSO", "ONLY", "PREVIOUS", "FORTH", "DEFINITIONS", "WORDLIST", "FORTH-WORDLIST", "GET-ORDER", "SET-ORDER", "GET-CURRENT", "SET-CURRENT",
        "HEX", "DECIMAL", "DUP", "DROP", "SWAP", "OVER", "ROT", "-ROT", "NIP", "TUCK", "2DUP", "2DROP", "2SWAP", "2OVER",
        "+", "-", "*", "/", "MOD", "1+", "1-", "2*", "2/", "NEGATE", "ABS", "MIN", "MAX", "AND", "OR", "XOR", "INVERT", "LSHIFT", "RSHIFT",
        "CELL", "CELLS", "CELL+", "CHARS", "CHAR+", "FLOATS", "FLOAT+", "ALIGNED", "TRUE", "FALSE", "BL", "WARNINGS", "BASE", "!",
    ];

    private static readonly HashSet<string> Referrers = [
        with(StringComparer.OrdinalIgnoreCase),
        "'", "[']", "POSTPONE", "[COMPILE]", "TO", "IS", "ACTION-OF", "DBG", "HELP", "SEE", "LOCATE", "EDIT", "WHERE", "[DEFINED]", "[UNDEFINED]",
    ];

    private static readonly HashSet<string> Evaluators = [
        with(StringComparer.OrdinalIgnoreCase),
        "EVALUATE", "INCLUDED", "INCLUDE-FILE", "REQUIRED", "INCLUDE", "REQUIRE", "LOAD", "THRU",
    ];

    private static readonly HashSet<string> Readers = [
        with(StringComparer.OrdinalIgnoreCase),
        "'", "CHAR", "WORD", "PARSE-NAME",
    ];

    private static readonly HashSet<string> Skippers = [
        with(StringComparer.OrdinalIgnoreCase),
        "PARSE", "SOURCE", ">IN", "REFILL", "SAVE-INPUT", "RESTORE-INPUT",
    ];

    private readonly Reader reader;
    private readonly Analysis analysis;
    private readonly State state;
    private readonly Document document;
    private readonly string path;
    private readonly string[] lines;
    private readonly Reading reading;
    private int line;
    private Word? parser;
    private int parsed;
    private bool ran;
    private bool failed;
    private Word? made;
    private Draft? draft;
    private (int Line, int Start, int End)? trial;
    private string? text;
    private int floor;
    private readonly HashSet<long> settings = [];

    public Pass(Reader reader, Analysis analysis, string path, string[] lines, bool package) {
        this.reader = reader;
        this.analysis = analysis;
        this.path = path;
        this.lines = lines;
        state = analysis.State;
        document = new Document(path, lines, package);
        reading = new Reading { Lines = true, Learns = false, Marked = Marked, Parses = Parses };
        floor = state.Stack.Count;
    }

    public void Run() {
        if (!reader.Enter(path)) {
            return;
        }

        analysis.Documents.TryAdd(path, document);

        try {
            for (line = 0; line < lines.Length; line++) {
                var current = lines[line];

                document.Orders[line] = [.. state.Order];
                document.Ticks[line] = analysis.Tick;
                reading.Line = line;

                if (line == 0 && current.StartsWith("#!")) {
                    document.Marks[0].Add(new(0, current.Length, Role.Comment));
                    continue;
                }

                document.Marks[line] = Highlighter.Scan(state, current, reading);
            }

            line = Math.Max(0, lines.Length - 1);
            Finish();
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
                Push(token);
                break;

            case Role.Comment when expects && token.StartsWith('('):
                draft!.Comment = token;
                break;

            case Role.Text when !reading.Compiling && parser is { Name: "S\"" or "S\\\"" } quote && Highlighter.IsBuiltIn(quote):
                text = token.EndsWith('"') ? token[..^1] : token;
                break;

            case Role.Name when mark.Item is not (null or "local"):
                Name(mark, token);
                break;
        }
    }

    private void Use(Mark mark, Word word, string token) {
        var builtIn = Highlighter.IsBuiltIn(word);
        var name = builtIn ? word.Name.ToUpperInvariant() : "";
        var quoted = text;

        document.Uses[line].Add(new(line, mark.Start, mark.End, word));

        parser = word;
        parsed = mark.Start;
        ran = failed = false;
        made = null;
        text = null;

        if (reading.Compiling) {
            Compiled(mark, word, name, builtIn);
            return;
        }

        if (builtIn && word.CompileOnly) {
            Report(line, mark.Start, mark.End, $"{token}: Only valid inside a definition.", Errors.CompileOnly);
            Clear();
            return;
        }

        switch (name) {
            case ":" or ":NONAME":
                draft = new Draft(name, line, mark.Start) { Expects = name == ":NONAME" };
                return;

            case "T{":
                if (trial is { } open) {
                    Report(open.Line, open.Start, open.End, $"{lines[open.Line][open.Start..open.End]}: Unclosed T{{.", Errors.ControlMismatch);
                }

                trial = (line, mark.Start, mark.End);
                Clear();
                return;

            case "}T":
                trial = null;
                Clear();
                return;

            case "INCLUDED" or "REQUIRED":
                if (quoted is not null) {
                    Follow(quoted, name == "REQUIRED", token, mark.Start, mark.End);
                }
                else {
                    analysis.Guessing = true;
                }

                Clear();
                return;

            case "EVALUATE" or ">IN" or "SOURCE" or "REFILL":
                analysis.Guessing = true;
                Clear();
                return;
        }

        if (Runs(word, name, builtIn) && Ready(word, name, builtIn)) {
            Execute(mark, word, name);
            return;
        }

        if (!builtIn && analysis.Defined.TryGetValue(word, out var symbol)) {
            var items = Highlighter.Parsed(word);

            trial = symbol.Trials ? null : trial;
            analysis.Guessing |= symbol.Defines || symbol.Evaluates || symbol.Reads && items.Length == 0 || symbol.Skips && !items.Any(item => item.StartsWith("ccc", StringComparison.Ordinal));
        }

        Clear();
    }

    private void Compiled(Mark mark, Word word, string name, bool builtIn) {
        if (draft is not { } definition) {
            return;
        }

        if (!builtIn) {
            if (!word.Immediate && analysis.Defined.TryGetValue(word, out var symbol)) {
                definition.Defines |= symbol.Defines;
                definition.Evaluates |= symbol.Evaluates;
                definition.Reads |= symbol.Reads;
                definition.Skips |= symbol.Skips;
                definition.Trials |= symbol.Trials;
            }

            if (word.Immediate) {
                definition.Safe = false;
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

        definition.Defines |= name == ":" || Declaratives.Contains(name) && Highlighter.Parsed(word).Length > 0;
        definition.Evaluates |= Evaluators.Contains(name);
        definition.Reads |= Readers.Contains(name);
        definition.Skips |= Skippers.Contains(name);
        definition.Trials |= name == "}T";
    }

    private void Name(Mark mark, string token) {
        if (parser is not { } word) {
            return;
        }

        var builtIn = Highlighter.IsBuiltIn(word);
        var name = builtIn ? word.Name.ToUpperInvariant() : "";

        if (name == ":" && draft is { Symbol: null } definition && !reading.Compiling) {
            definition.Symbol = new Symbol(token, ":", path, line, mark.Start, mark.End, definition.Line == line ? definition.Start : mark.Start);
            definition.Expects = true;
            return;
        }

        if (name is "INCLUDE" or "REQUIRE" && !reading.Compiling) {
            Follow(token, name == "REQUIRE", lines[line][parsed..(parsed + word.Name.Length)], parsed, mark.End);
            return;
        }

        if (Referrers.Contains(name)) {
            if (!(name is "TO" or "IS" or "ACTION-OF" && reading.IsLocal(token))) {
                Reference(mark, token, report: name is not ("[DEFINED]" or "[UNDEFINED]"));
            }

            return;
        }

        if (ran) {
            if (made is { } defined && token.Equals(defined.Name, StringComparison.OrdinalIgnoreCase)) {
                Declare(defined, word.Name, mark);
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
            else if (name == "SYNONYM") {
                Reference(mark, token, report: true);
            }

            return;
        }

        if (!builtIn) {
            Reference(mark, token, report: false);
        }
    }

    private void Reference(Mark mark, string token, bool report) {
        if (state.TryFind(token, out var word)) {
            document.Uses[line].Add(new(line, mark.Start, mark.End, word));
        }
        else if (report) {
            Unknown(mark, token);
        }
    }

    private void Unknown(Mark mark, string token) {
        if (draft is { } definition && reading.Compiling) {
            definition.Safe = false;
        }

        Report(line, mark.Start, mark.End, $"{token}: Unable to recognize word.", Errors.Undefined);
    }

    private void Declare(Word word, string definer, Mark mark) {
        var symbol = new Symbol(word.Name, definer, path, line, mark.Start, mark.End, parsed) { Word = word, Tick = ++analysis.Tick };

        analysis.Symbols.Add(symbol);
        analysis.Defined[word] = symbol;
        document.Uses[line].Add(new(line, mark.Start, mark.End, word, Declares: true));
    }

    private void Close(Mark mark) {
        var definition = draft!;
        draft = null;

        var word = definition.Safe ? Compile(definition, mark) : null;

        if (definition.Symbol is not { } symbol) {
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
        word ??= Placeholder(definition, symbol);
        symbol.Word = word;
        symbol.Tick = ++analysis.Tick;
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

                var at = source.Line - 1;

                if (at > line || at == line && state.Tokens.Start >= close.End) {
                    return Result.Ok;
                }

                state.TokenStart = state.Tokens.Start;

                if (Interpreter.Execute(state, token) is Error error) {
                    var framed = error.Within(token);
                    var (row, column) = framed.Opened ?? (source.Line, state.TokenStart + 1);
                    var prefix = framed.Trace is not null && framed.Frames()[0].Name is { Length: > 0 } name ? $"{name}: " : "";

                    Report(row - 1, column - 1, Reader.End(lines, row - 1, column - 1), $"{prefix}{framed.Text}", framed.Code);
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

        if (definition.Opener == ":NONAME") {
            return null;
        }

        return ReferenceEquals(state.Compiler.Latest, before) ? null : state.Compiler.Latest;
    }

    private Word Placeholder(Draft definition, Symbol symbol) {
        var comment = definition.Comment;
        var word = new Word(_ => Result.Ok) {
            Effect = comment is null ? Effect.Unknown : Checker.Parse(comment) ?? Effect.Unknown,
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
            "+FIELD" or "FIELD:" or "CFIELD:" or "FFIELD:" or "SFFIELD:" or "DFFIELD:" or "PRIVATE" or "PUBLIC" or "END-PACKAGE" => 1,
            "END-STRUCTURE" => 2,
            _ => 0,
        };
        var pending = new List<long>();

        while (state.Stack.Count > floor) {
            pending.Add(state.Stack.Pop());
        }

        pending.Reverse();

        for (var i = state.Stack.Count; i < system; i++) {
            state.Stack.Push(0);
        }

        for (var i = pending.Count; i < effect.Takes - system; i++) {
            state.Stack.Push(0);
        }

        foreach (var value in pending) {
            state.Stack.Push(value);
        }

        while (state.Floats.Count < effect.FloatsTaken) {
            state.Floats.Push(0);
        }

        var before = state.Compiler.Latest;
        var result = At(line, mark.Start, () => {
            var token = state.Tokens.Next();
            state.TokenStart = state.Tokens.Start;
            return Interpreter.Execute(state, token);
        });

        ran = true;
        failed = result is not Ok;

        if (!failed && name is "WARNINGS" or "BASE") {
            settings.Add(state.Stack.Peek());
        }

        reading.Radix = state.Radix is > 0 and var radix ? radix : 10;

        made = ReferenceEquals(state.Compiler.Latest, before) ? null : state.Compiler.Latest;
        floor = system > 0 || name is "BEGIN-STRUCTURE" or "PACKAGE" ? state.Stack.Count : Math.Min(floor, state.Stack.Count);

        if (failed && state.Compiler.Definition is not null) {
            state.Reset(keepStacks: true);
        }
    }

    private bool Ready(Word word, string name, bool builtIn) {
        if (!builtIn || !Steady.Contains(name) && !Words.Lists.ContainsKey(name)) {
            return true;
        }

        var pending = state.Stack.Count - floor;
        var ready = name switch {
            "SET-ORDER" => pending > 0 && state.Stack.Peek() is var count && count >= -1 && count < pending,
            "PREVIOUS" => state.Order.Count > 1,
            "!" => pending >= 2 && settings.Contains(state.Stack.Peek()),
            _ => pending >= Checker.EffectOf(word).Takes,
        };

        analysis.Guessing |= !ready && name is "SET-ORDER" or "SET-CURRENT" or "PREVIOUS";

        return ready;
    }

    private static bool Runs(Word word, string name, bool builtIn) =>
        word is Interface || (
            builtIn
            ? Declaratives.Contains(name) || Steady.Contains(name) || Words.Lists.ContainsKey(name)
            : word is Created or Value or FloatValue or DoubleValue or PackageWord
                || word.Source is { } source && (source.StartsWith("VOCABULARY ", StringComparison.Ordinal) || source.StartsWith("MARKER ", StringComparison.Ordinal)
                    || !source.StartsWith(':') && (source.Contains(" CONSTANT ", StringComparison.Ordinal) || source.Contains(" 2CONSTANT ", StringComparison.Ordinal) || source.Contains(" FCONSTANT ", StringComparison.Ordinal))
                )
        );

    private void Follow(string name, bool require, string word, int start, int end) {
        Location? found = null;
        var problem = At(line, start, () => {
            found = Interpreter.Resolve(state, name, require);
            return Result.Ok;
        });

        if (problem is Error error) {
            Report(line, start, end, $"{word}: {error.Text}", error.Code);
            return;
        }

        if (found is not { } location) {
            Report(line, start, end, $"{word}: {(require && Packages.IsPackage(name) ? "Package" : "File")} not found: {name}", Errors.MissingFile);
            return;
        }

        if (location.Bundled || location.FileSystem is not null) {
            return;
        }

        var key = Interpreter.Key(location.Path, false);

        if (require && state.Included.Contains(key)) {
            return;
        }

        if (!state.Included.Contains(key)) {
            state.Included.Add(key);
        }

        if (reader.Lines(key) is not { } text) {
            Report(line, start, end, $"{word}: Unable to read {name}", Errors.FileError);
            return;
        }

        var saved = floor;
        var package = document.Package || location.Package is not null;

        if (location.Package is null) {
            new Pass(reader, analysis, key, text, package).Run();
        }
        else {
            At(line, start, () => Packages.Load(state, location, () => {
                new Pass(reader, analysis, key, text, package).Run();
                state.Stack.Clear();
                return Result.Ok;
            }));
        }

        floor = Math.Min(saved, state.Stack.Count);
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
            Report(unclosed.Line, unclosed.Start, unclosed.End, "Unclosed T{.", Errors.ControlMismatch);
        }
    }

    private void Report(int row, int start, int end, string message, long code) =>
        analysis.Diagnostics.Add(new(path, row, start, Math.Max(start, end), Severity.Error, message, code.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private void Push(string token) {
        switch (Number.TryParse(token, state.Radix, out var integer, out var real)) {
            case NumberKind.Cell:
                state.Stack.Push((long)integer);
                break;

            case NumberKind.DoubleCell:
                state.Stack.Push((long)integer);
                state.Stack.Push((long)(integer >> 64));
                break;

            case NumberKind.Float:
                state.Floats.Push(real);
                break;
        }
    }

    private void Clear() {
        while (state.Stack.Count > floor) {
            state.Stack.Pop();
        }

        state.Floats.Clear();
    }

    private Result At(int row, int start, Func<Result> action) {
        var source = new DocumentSource(path, lines);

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
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            return new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
        }
        finally {
            state.Pop();
        }
    }
}
