using System.Globalization;
using System.Text;

namespace Forth;

internal class LanguageServer(Stream input, Stream output) {
    private static readonly string[] TokenTypes = ["keyword", "function", "type", "number", "string", "comment"];
    private static readonly string[] TokenModifiers = ["declaration", "defaultLibrary"];

    public const long Largest = 64 * 1024 * 1024;
    private const int MaxHeader = 4096;
    private const string Scheme = "ians-forth";

    private readonly Dictionary<string, (string Uri, string[] Lines)> open = [];
    private readonly Dictionary<string, Analysis> analyses = [];
    private readonly Queue<object?> inbox = [];
    private readonly HashSet<object> cancelled = [];
    private readonly object gate = new();
    private (object? Id, string? Uri, CancellationTokenSource Source)? working;
    private object? asking;
    private bool shutdown;
    private bool serves;
    private bool marking;

    public static int Serve() {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();

        return new LanguageServer(input, output).Run();
    }

    public static int Check(string[] files, Output? json = null, bool strict = false) {
        var report = json is null ? null : new JsonReport();
        var status = Check(files, report, strict);

        report?.Write(json!);

        return status;
    }

    private static int Check(string[] files, JsonReport? report, bool strict) {
        if (files.Length == 0) {
            Fail("Usage: ians-forth --check FILE..., or ians-forth --check --strict FILE...");
            return 2;
        }

        HashSet<string> seen = [];
        var failed = false;
        var complete = true;

        foreach (var file in files) {
            if (!WorkingFolder.TryFull(file, out _)) {
                Fail($"Unable to read {file}: {WorkingFolder.Deleted}", file);
                failed = true;
                complete = false;
                continue;
            }

            if (!File.Exists(file)) {
                Fail($"File not found: {file}", file);
                failed = true;
                complete = false;
                continue;
            }

            var analysis = new Reader(Disk).Read(file);
            var order = analysis.Documents.Keys.ToList();

            if (!analysis.Documents.ContainsKey(analysis.Main)) {
                Fail($"Unable to read {file}", file);
                failed = true;
                complete = false;
                continue;
            }

            complete &= analysis.Complete;

            if (strict) {
                analysis.Diagnostics.AddRange(analysis.Unread);

                for (var i = 0; i < analysis.Diagnostics.Count; i++) {
                    if (analysis.Diagnostics[i] is { Code: "stopped" or "outside-folder" or "too-deep" } unread) {
                        analysis.Diagnostics[i] = unread with { Severity = Severity.Error };
                    }
                }
            }

            foreach (var diagnostic in analysis.Diagnostics.Where(diagnostic => !analysis.Documents.TryGetValue(diagnostic.File, out var document) || document.Package is null).OrderBy(diagnostic => order.IndexOf(diagnostic.File)).ThenBy(diagnostic => diagnostic.Line).ThenBy(diagnostic => diagnostic.Start)) {
                var place = $"{Words.Shown(diagnostic.File)}:{diagnostic.Line + 1}:{diagnostic.Start + 1}";
                var (kind, role) = diagnostic.Severity switch {
                    Severity.Error => ("error", Role.Error),
                    Severity.Warning => ("warning", Role.Warning),
                    _ => ("note", Role.Faint),
                };
                var line = $"{place}: {kind}: {diagnostic.Message} [{diagnostic.Code}]";

                if (!seen.Add(line)) {
                    continue;
                }

                failed |= diagnostic.Severity == Severity.Error;

                if (report is not null) {
                    report.Add(diagnostic);
                }
                else {
                    Write(diagnostic.Severity == Severity.Error ? Theme.Paint(line, role, Theme.OnErrors) : $"{place}: {Theme.Paint($"{kind}:", role, Theme.OnErrors)} {diagnostic.Message} [{diagnostic.Code}]");
                }
            }
        }

        report?["complete"] = complete;

        return failed || strict && !complete ? 1 : 0;

        void Fail(string message, string? file = null) {
            if (report is not null) {
                report.Error(message, file: file);
            }
            else {
                Write(Theme.Paint(message, Role.Error, Theme.OnErrors));
            }
        }

        static void Write(string line) =>
            Console.Error.WriteLine(line);
    }

    public int Run() {
        new Thread(Listen) { IsBackground = true }.Start();

        while (Next() is { } message) {
            var method = Get(message, "method") as string;
            var parameters = Get(message, "params");
            var asked = message is OrderedDictionary<string, object?> members && members.ContainsKey("id");
            var id = Get(message, "id");

            if (method == "exit") {
                return shutdown ? 0 : 1;
            }

            object? result;

            try {
                lock (gate) {
                    if (asking is not null && cancelled.Contains(asking)) {
                        throw new OperationCanceledException();
                    }
                }

                result = Handle(method ?? "", parameters, out var known);

                if (!known) {
                    if (asked) {
                        Send(Of(("jsonrpc", "2.0"), ("id", id), ("error", Of(("code", Number(-32601)), ("message", $"Unknown method {method}.")))));
                    }

                    continue;
                }
            }
            catch (OperationCanceledException) {
                if (asked) {
                    Send(Of(("jsonrpc", "2.0"), ("id", id), ("error", Of(("code", Number(-32800)), ("message", "Cancelled.")))));
                }

                continue;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException) {
                if (asked) {
                    Send(Of(("jsonrpc", "2.0"), ("id", id), ("error", Of(("code", Number(-32603)), ("message", exception.Message)))));
                }

                continue;
            }

            if (asked) {
                Send(Of(("jsonrpc", "2.0"), ("id", id), ("result", result)));
            }
        }

        return shutdown ? 0 : 1;
    }

    private object? Handle(string method, object? parameters, out bool known) {
        known = true;

        switch (method) {
            case "initialize":
                serves = Get(Get(Get(parameters, "capabilities"), "workspace"), "textDocumentContent") is OrderedDictionary<string, object?>;
                marking = Get(Get(Get(parameters, "initializationOptions"), "iansForth"), "markNonStandardWords") is true;

                return Of(
                    ("capabilities", Of(
                        ("positionEncoding", "utf-16"),
                        ("textDocumentSync", Of(("openClose", true), ("change", Number(1)))),
                        ("hoverProvider", true),
                        ("completionProvider", Of(("resolveProvider", false))),
                        ("definitionProvider", true),
                        ("referencesProvider", true),
                        ("documentSymbolProvider", true),
                        ("documentFormattingProvider", true),
                        ("documentRangeFormattingProvider", true),
                        ("semanticTokensProvider", Of(
                            ("legend", Of(("tokenTypes", List(TokenTypes)), ("tokenModifiers", List(TokenModifiers)))),
                            ("full", true)
                        )),
                        ("workspace", Of(("textDocumentContent", Of(("schemes", List([Scheme]))))))
                    )),
                    ("serverInfo", Of(("name", "ians-forth"), ("version", Release.Current?.ToString() ?? "")))
                );

            case "initialized" or "$/setTrace" or "$/cancelRequest" or "textDocument/didSave" or "workspace/didChangeWatchedFiles":
                return null;

            case "workspace/didChangeConfiguration":
                if (Get(Get(parameters, "settings"), "iansForth") is OrderedDictionary<string, object?> settings && Get(settings, "markNonStandardWords") is true != marking) {
                    marking = !marking;

                    foreach (var (path, document) in open.ToList()) {
                        Publish(document.Uri, path);
                    }
                }

                return null;

            case "shutdown":
                shutdown = true;
                return null;

            case "textDocument/didOpen":
                Opened(Get(Get(parameters, "textDocument"), "uri") as string, Get(Get(parameters, "textDocument"), "text") as string);
                return null;

            case "textDocument/didChange":
                Opened(Get(Get(parameters, "textDocument"), "uri") as string, Get(Get(parameters, "contentChanges") is List<object?> { Count: > 0 } changes ? changes[^1] : null, "text") as string);
                return null;

            case "textDocument/didClose":
                if (Get(Get(parameters, "textDocument"), "uri") is string closed) {
                    var path = PathOf(closed);

                    open.Remove(path);
                    analyses.Remove(path);
                    Send(Of(("jsonrpc", "2.0"), ("method", "textDocument/publishDiagnostics"), ("params", Of(("uri", closed), ("diagnostics", new List<object?>())))));
                }

                return null;

            case "textDocument/hover":
                return Hover(parameters);

            case "textDocument/completion":
                return Complete(parameters);

            case "textDocument/definition":
                return Definition(parameters);

            case "textDocument/references":
                return References(parameters);

            case "textDocument/documentSymbol":
                return Symbols(parameters);

            case "textDocument/semanticTokens/full":
                return Tokens(parameters);

            case "textDocument/formatting" or "textDocument/rangeFormatting":
                return Format(parameters, method == "textDocument/rangeFormatting");

            case "workspace/textDocumentContent":
                return Get(parameters, "uri") is string uri && Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && parsed.Scheme == Scheme && FirstParty.Text(Uri.UnescapeDataString(parsed.AbsolutePath.TrimStart('/'))) is { } text
                    ? Of(("text", text))
                    : throw new FileNotFoundException($"File not found: {Get(parameters, "uri")}");

            default:
                known = false;
                return null;
        }
    }

    private void Opened(string? uri, string? text) {
        if (uri is null || text is null) {
            return;
        }

        var path = PathOf(uri);

        open[path] = (uri, Reader.Split(text));
        analyses.Remove(path);

        if (!Superseded(uri)) {
            Publish(uri, path);
        }
    }

    private void Publish(string uri, string path) {
        Analysis analysis;

        try {
            analysis = analyses.TryGetValue(path, out var known) ? known : Analyze(path);
        }
        catch (OperationCanceledException) {
            return;
        }

        var reported = analysis.Diagnostics.Where(diagnostic => diagnostic.File == path).ToList();
        var found = marking ? Portability.Find(analysis, path).Where(finding => !reported.Any(diagnostic => diagnostic.Line == finding.Line && diagnostic.Start == finding.Start)).Select(finding => new Diagnostic(path, finding.Line, finding.Start, finding.End, Severity.Information, finding.Message, "non-standard")) : [];
        List<object?> diagnostics = [..
            reported.Concat(found).Select(diagnostic => Of(
                ("range", Range(diagnostic.Line, diagnostic.Start, diagnostic.Line, diagnostic.End)),
                ("severity", Number((int)diagnostic.Severity)),
                ("code", long.TryParse(diagnostic.Code, CultureInfo.InvariantCulture, out var code) ? Number(code) : diagnostic.Code),
                ("source", "ians-forth"),
                ("message", diagnostic.Message)
            ))
        ];

        Send(Of(("jsonrpc", "2.0"), ("method", "textDocument/publishDiagnostics"), ("params", Of(("uri", uri), ("diagnostics", diagnostics)))));
    }

    private Analysis Analyze(string path) {
        using var source = new CancellationTokenSource();

        lock (gate) {
            working = (asking, open.TryGetValue(path, out var document) ? document.Uri : null, source);

            if (asking is not null && cancelled.Contains(asking)) {
                source.Cancel();
            }
        }

        try {
            var analysis = new Reader(file => open.TryGetValue(file, out var document) ? document.Lines : Disk(file)).Read(path, source.Token);

            analyses[path] = analysis;

            return analysis;
        }
        finally {
            lock (gate) {
                working = null;
            }
        }
    }

    private void Listen() {
        while (true) {
            object? message;

            try {
                message = Receive();
            }
            catch (Exception exception) when (exception is IOException or ObjectDisposedException) {
                message = null;
            }

            lock (gate) {
                if (message is not null) {
                    Interrupt(message);
                }

                inbox.Enqueue(message);
                Monitor.Pulse(gate);
            }

            if (message is null) {
                return;
            }
        }
    }

    private object? Next() {
        lock (gate) {
            if (asking is not null) {
                cancelled.Remove(asking);
            }

            while (inbox.Count == 0) {
                Monitor.Wait(gate);
            }

            var message = inbox.Peek() is null ? null : inbox.Dequeue();

            asking = message is OrderedDictionary<string, object?> members && members.ContainsKey("method") && members.TryGetValue("id", out var id) ? id : null;

            return message;
        }
    }

    private void Interrupt(object message) {
        var method = Get(message, "method") as string;

        if (method == "$/cancelRequest" && Get(Get(message, "params"), "id") is { } id) {
            if (Equals(asking, id) || inbox.Any(queued => Equals(Get(queued, "id"), id))) {
                cancelled.Add(id);
            }

            if (working is { Id: { } busy } asked && Equals(busy, id)) {
                asked.Source.Cancel();
            }
        }
        else if (method == "exit" || method is "textDocument/didOpen" or "textDocument/didChange" or "textDocument/didClose" && working is { Id: null, Uri: { } busy } && Get(Get(Get(message, "params"), "textDocument"), "uri") as string == busy) {
            working?.Source.Cancel();
        }
    }

    private bool Superseded(string uri) {
        lock (gate) {
            return inbox.Any(queued => Get(queued, "method") is "textDocument/didOpen" or "textDocument/didChange" or "textDocument/didClose" && Get(Get(Get(queued, "params"), "textDocument"), "uri") as string == uri);
        }
    }

    private (Analysis Analysis, Document Document, string Path, int Line, int Character)? Find(object? parameters) {
        if (Get(Get(parameters, "textDocument"), "uri") is not string uri) {
            return null;
        }

        var path = PathOf(uri);
        var analysis = analyses.TryGetValue(path, out var known) ? known : Analyze(path);

        if (!analysis.Documents.TryGetValue(path, out var document)) {
            return null;
        }

        var position = Get(parameters, "position");

        return (analysis, document, path, Integer(Get(position, "line")), Integer(Get(position, "character")));
    }

    private static Use? UseAt(Document document, int line, int character) {
        if (line < 0 || line >= document.Uses.Length) {
            return null;
        }

        var uses = document.Uses[line];

        return uses.FirstOrDefault(use => use.Start <= character && character < use.End) ?? uses.FirstOrDefault(use => use.End == character);
    }

    private object? Hover(object? parameters) {
        if (Find(parameters) is not var (analysis, document, _, line, character) || UseAt(document, line, character) is not { } use) {
            return null;
        }

        return Of(
            ("contents", Of(("kind", "markdown"), ("value", Describe(analysis, use.Word)))),
            ("range", Range(use.Line, use.Start, use.Line, use.End))
        );
    }

    private static string Describe(Analysis analysis, Word word) {
        var builder = new StringBuilder();

        if (!analysis.Defined.TryGetValue(word, out var symbol) && Catalog.Of(word) is { } record) {
            builder.Append("```forth\n").Append(record.Line1).Append("\n```\n");

            if (record.Help.Split('\n', 2) is [_, var body] && body.Trim('\n') is { Length: > 0 } text) {
                builder.Append('\n').Append(Markdown(text)).Append('\n');
            }

            if (record.Reference is { } reference) {
                builder.Append($"\n[{Escape(record.Set)} reference]({reference})\n");
            }

            return builder.ToString();
        }

        if (symbol is null) {
            var parts = word.Description.Split('\n', 2);

            builder.Append("```forth\n").Append($"{word.Name} {parts[0].Trim()}".TrimEnd()).Append("\n```\n");

            if (parts.Length > 1) {
                builder.Append('\n').Append(Markdown(parts[1].Trim('\n'))).Append('\n');
            }

            if (Words.TryGetBuiltIn(word.Name, out _, out var list) && Words.Reference(word.Name, list) is var (heading, page)) {
                builder.Append($"\n[{Escape(heading)} reference]({page})\n");
            }

            return builder.ToString();
        }

        var effect = symbol.Comment ?? Highlighter.Effect(word);
        var value = symbol.Meaning is { Constant: true, Known: true, Doubt: Doubt.None } constant
            ? string.Concat(constant.Cells.Select(cell => $"{Forth.Number.Format(cell, 10)} ").Concat(constant.Floats.Select(real => $"{Forth.Number.FormatScientific(real, 17, engineering: false)} ")))
            : "";

        builder.Append("```forth\n").Append($"{value}{symbol.Definer} {symbol.Name} {effect}".TrimEnd()).Append("\n```\n");

        if (symbol.Meaning is { Constant: true, Known: true, Doubt: Doubt.Platform }) {
            builder.Append("\nIts value depends on the platform that the program runs on.\n");
        }
        else if (symbol.Meaning is { Known: false, Maker: "constant" or "2constant" or "fconstant" } or { Constant: true, Doubt: not Doubt.None } or { Maker: "value" or "2value" or "fvalue" }) {
            builder.Append("\nIts value isn't known without running the program.\n");
        }

        if (analysis.Documents.TryGetValue(symbol.File, out var document)) {
            List<string> above = [];

            for (var i = symbol.Line - 1; i >= 0 && document.Lines[i].TrimStart() is var comment && (comment == "\\" || comment.StartsWith("\\ ", StringComparison.Ordinal)); i--) {
                above.Insert(0, comment[1..].Trim());
            }

            if (above.Count > 0) {
                builder.Append('\n').Append(Markdown(string.Join('\n', above))).Append('\n');
            }
        }

        if (word.Documented && word.Description.Split('\n', 2) is [_, var help]) {
            builder.Append('\n').Append(Markdown(help.Trim('\n'))).Append('\n');
        }

        if (word.Verdict is { Sentence: var sentence }) {
            builder.Append('\n').Append(Escape(sentence)).Append('\n');
        }

        builder.Append($"\n{Escape($"{Words.Shown(symbol.File)}:{symbol.Line + 1}")}\n");

        return builder.ToString();
    }

    private object? Complete(object? parameters) {
        if (Find(parameters) is not var (analysis, document, _, line, character) || line >= document.Lines.Length) {
            return new List<object?>();
        }

        var text = document.Lines[line];
        var end = Math.Min(character, text.Length);
        var start = end;

        while (start > 0 && text[start - 1] > ' ') {
            start--;
        }

        var prefix = text[start..end];
        var lower = prefix.Any(char.IsLower) && !prefix.Any(char.IsUpper);
        var state = analysis.State;
        var order = document.Orders[line] ?? [.. state.Order];
        var tick = document.Ticks[line];
        var range = Range(line, start, line, end);
        HashSet<string> seen = [with(StringComparer.OrdinalIgnoreCase)];
        List<object?> items = [];

        foreach (var list in order) {
            if (!state.WordLists.Contains(list)) {
                continue;
            }

            foreach (var word in state.Contents(list)) {
                if (!word.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || word.Name.Length == 0) {
                    continue;
                }

                if (analysis.Defined.TryGetValue(word, out var symbol) && symbol.Tick > tick || !seen.Add(word.Name)) {
                    continue;
                }

                var name = lower ? word.Name.ToLowerInvariant() : word.Name;
                var effect = symbol?.Comment ?? Highlighter.Effect(word);

                items.Add(Of(
                    ("label", name),
                    ("kind", Number(Kind(word))),
                    ("detail", effect),
                    ("textEdit", Of(("range", range), ("newText", name)))
                ));
            }
        }

        return Of(("isIncomplete", false), ("items", items));

        static int Kind(Word word) => word switch {
            Value or FloatValue or DoubleValue or Created => 6,
            PackageWord => 9,
            Interface => 8,
            { Source: { } source } when source.StartsWith("vocabulary ", StringComparison.Ordinal) => 9,
            { Immediate: true } => 14,
            _ => 3,
        };
    }

    private OrderedDictionary<string, object?>? Definition(object? parameters) {
        if (Find(parameters) is not var (analysis, document, _, line, character) || UseAt(document, line, character) is not { } use || !analysis.Defined.TryGetValue(use.Word, out var symbol)) {
            return null;
        }

        return Location(symbol.File, symbol.Line, symbol.Start, symbol.End);
    }

    private List<object?>? References(object? parameters) {
        if (Find(parameters) is not var (analysis, document, _, line, character) || UseAt(document, line, character) is not { } use) {
            return [];
        }

        var declarations = Get(Get(parameters, "context"), "includeDeclaration") is not false;
        List<object?> locations = [];

        foreach (var (file, other) in analysis.Documents) {
            foreach (var uses in other.Uses) {
                foreach (var found in uses) {
                    if (ReferenceEquals(found.Word, use.Word) && (declarations || !found.Declares) && Location(file, found.Line, found.Start, found.End) is { } location) {
                        locations.Add(location);
                    }
                }
            }
        }

        return locations;
    }

    private List<object?>? Symbols(object? parameters) {
        if (Get(Get(parameters, "textDocument"), "uri") is not string uri) {
            return [];
        }

        var path = PathOf(uri);
        var analysis = analyses.TryGetValue(path, out var known) ? known : Analyze(path);

        return [.. analysis.Symbols.Where(symbol => symbol.File == path).OrderBy(symbol => symbol.Line).ThenBy(symbol => symbol.Start).Select(symbol => Of(
            ("name", symbol.Name),
            ("detail", symbol.Comment ?? (symbol.Word is { } word ? Highlighter.Effect(word) : "")),
            ("kind", Number(symbol.Definer.ToLowerInvariant() switch {
                "variable" or "2variable" or "fvariable" or "value" or "2value" or "fvalue" or "create" or "buffer:" or "+user" or "$user" or "task" => 13,
                "constant" or "2constant" or "fconstant" or "marker" => 14,
                "+field" or "field:" or "cfield:" or "ffield:" or "sffield:" or "dffield:" => 8,
                "begin-structure" => 23,
                "vocabulary" or "package" => 3,
                "end-interface" => 11,
                "selector" => 6,
                "begin-implementation" => 5,
                _ => 12,
            })),
            ("range", Range(symbol.Line, Math.Min(symbol.Opened, symbol.Start), symbol.LastLine, symbol.LastLine == symbol.Line ? Math.Max(symbol.LastEnd, symbol.End) : symbol.LastEnd)),
            ("selectionRange", Range(symbol.Line, symbol.Start, symbol.Line, symbol.End))
        ))];
    }

    private OrderedDictionary<string, object?>? Tokens(object? parameters) {
        if (Get(Get(parameters, "textDocument"), "uri") is not string uri) {
            return null;
        }

        var path = PathOf(uri);
        var analysis = analyses.TryGetValue(path, out var known) ? known : Analyze(path);
        List<object?> data = [];

        if (!analysis.Documents.TryGetValue(path, out var document)) {
            return Of(("data", data));
        }

        var previousLine = 0;
        var previousStart = 0;

        for (var line = 0; line < document.Marks.Length; line++) {
            foreach (var mark in document.Marks[line].OrderBy(mark => mark.Start)) {
                var type = mark.Role switch {
                    Role.Immediate => 0,
                    Role.Parsing => 1,
                    Role.Name => 2,
                    Role.Number => 3,
                    Role.Text => 4,
                    Role.Comment => 5,
                    _ => -1,
                };

                if (type < 0) {
                    continue;
                }

                var modifiers = (mark.Word is { } word && Highlighter.IsBuiltIn(word) ? 2 : 0)
                    | (document.Uses[line].Any(use => use.Declares && use.Start == mark.Start) ? 1 : 0);

                data.Add(Number(line - previousLine));
                data.Add(Number(line == previousLine ? mark.Start - previousStart : mark.Start));
                data.Add(Number(mark.End - mark.Start));
                data.Add(Number(type));
                data.Add(Number(modifiers));

                previousLine = line;
                previousStart = mark.Start;
            }
        }

        return Of(("data", data));
    }

    private List<object?> Format(object? parameters, bool ranged) {
        if (Get(Get(parameters, "textDocument"), "uri") is not string uri) {
            return [];
        }

        var path = PathOf(uri);
        var analysis = analyses.TryGetValue(path, out var known) ? known : Analyze(path);

        if (!analysis.Documents.TryGetValue(path, out var document)) {
            return [];
        }

        var formatted = Formatter.Format(analysis, document);
        var lines = document.Lines;
        var range = Get(parameters, "range");
        var first = ranged ? Integer(Get(Get(range, "start"), "line")) : 0;
        var last = ranged ? Integer(Get(Get(range, "end"), "line")) : lines.Length - 1;

        if (ranged && last > first && Integer(Get(Get(range, "end"), "character")) == 0) {
            last--;
        }

        List<object?> edits = [];

        for (var i = Math.Max(0, first); i <= Math.Min(last, lines.Length - 1); i++) {
            if (formatted.Lines[i] is not { } text) {
                edits.Add(Of(("range", i + 1 < lines.Length ? Range(i, 0, i + 1, 0) : Range(i, 0, i, lines[i].Length)), ("newText", "")));
            }
            else if (text != lines[i]) {
                edits.Add(Of(("range", Range(i, 0, i, lines[i].Length)), ("newText", text)));
            }
        }

        return edits;
    }

    private OrderedDictionary<string, object?>? Location(string path, int line, int start, int end) {
        var uri = open.TryGetValue(path, out var document) ? document.Uri
            : !FirstParty.IsFile(path) ? new Uri(path).AbsoluteUri
            : serves ? $"{Scheme}:/{string.Join('/', path.Split('/').Select(Uri.EscapeDataString))}"
            : null;

        return uri is null ? null : Of(("uri", uri), ("range", Range(line, start, line, end)));
    }

    private static OrderedDictionary<string, object?> Range(int line, int start, int lastLine, int end) =>
        Of(("start", Of(("line", Number(line)), ("character", Number(start)))), ("end", Of(("line", Number(lastLine)), ("character", Number(end)))));

    private static string PathOf(string uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out var parsed) && parsed.IsFile ? Path.GetFullPath(parsed.LocalPath) : Path.GetFullPath(Uri.EscapeDataString(uri), WorkingFolder.Current ?? Path.GetTempPath());

    public static string[]? Disk(string path) {
        try {
            return new FileInfo(path) is { Exists: true, Length: <= Largest } ? Reader.Split(File.ReadAllText(path)) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    private static string Markdown(string text) =>
        string.Join('\n', text.Split('\n').Select(line => line.StartsWith("    ", StringComparison.Ordinal) ? line : Escape(line)));

    private static string Escape(string text) {
        var builder = new StringBuilder(text.Length);

        foreach (var c in text) {
            if (c is '\\' or '`' or '*' or '_' or '[' or ']' or '<' or '>' or '#' or '|' or '~' or '&') {
                builder.Append('\\');
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    private object? Receive() {
        var length = -1;

        while (true) {
            var header = Header();

            if (header is null) {
                return null;
            }

            if (header.Length == 0) {
                break;
            }

            if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase) && int.TryParse(header.AsSpan(15).Trim(), CultureInfo.InvariantCulture, out var parsed)) {
                length = parsed;
            }
        }

        if (length < 0) {
            return new OrderedDictionary<string, object?>();
        }

        byte[]? body = length > Largest ? null : new byte[Math.Min(length, 1 << 16)];
        var scratch = body ?? new byte[1 << 16];
        var read = 0;

        while (read < length) {
            if (body is not null && read == body.Length) {
                try {
                    Array.Resize(ref body, (int)Math.Min(length, body.Length * 2L));
                }
                catch (OutOfMemoryException) {
                    body = null;
                }
            }

            var count = body is null ? input.Read(scratch, 0, Math.Min(length - read, scratch.Length)) : input.Read(body, read, body.Length - read);

            if (count <= 0) {
                return null;
            }

            read += count;
        }

        if (body is null) {
            return new OrderedDictionary<string, object?>();
        }

        try {
            return Json.Parse(Encoding.UTF8.GetString(body), out var message) is Ok ? message : new OrderedDictionary<string, object?>();
        }
        catch (OutOfMemoryException) {
            return new OrderedDictionary<string, object?>();
        }
    }

    private string? Header() {
        var bytes = new List<byte>();

        while (true) {
            var next = input.ReadByte();

            if (next < 0) {
                return null;
            }

            if (next == '\n') {
                return Encoding.ASCII.GetString(bytes.ToArray()).TrimEnd('\r');
            }

            if (bytes.Count < MaxHeader) {
                bytes.Add((byte)next);
            }
        }
    }

    private void Send(object message) {
        var builder = new StringBuilder();

        Json.TryWrite(builder, message);

        var body = Encoding.UTF8.GetBytes(builder.ToString());

        output.Write(Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n"));
        output.Write(body);
        output.Flush();
    }

    private static object? Get(object? value, string key) =>
        value is OrderedDictionary<string, object?> members && members.TryGetValue(key, out var member) ? member : null;

    private static int Integer(object? value) =>
        value is JsonNumber { Text: var text } && int.TryParse(text, CultureInfo.InvariantCulture, out var number) ? number : 0;

    private static JsonNumber Number(long value) =>
        new(value.ToString(CultureInfo.InvariantCulture));

    private static List<object?> List(IEnumerable<string> items) =>
        [.. items];

    private static OrderedDictionary<string, object?> Of(params (string Key, object? Value)[] members) {
        var dictionary = new OrderedDictionary<string, object?>();

        foreach (var (key, value) in members) {
            dictionary.Add(key, value);
        }

        return dictionary;
    }
}
