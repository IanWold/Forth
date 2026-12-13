using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Forth;

public partial class Interpreter {
    private static readonly Word?[] Literals = new Word?[256];

    private readonly State state;
    private readonly UserSource user;
    private readonly Output output;
    private readonly Input input;
    private readonly ITerminal? terminal;
    private readonly LineEditor? editor;
    private readonly Action<string> report;
    private bool idling;

    public Interpreter(Output output, Input input, IEnumerable<string>? arguments = null, ITerminal? terminal = null, Action<string>? report = null, TextWriter? errors = null, Bundle? bundle = null) {
        this.output = output;
        this.input = input;
        this.terminal = terminal;
        this.report = report ?? (message => {
            output.EndLine();
            output.WriteLine(message);
        });
        state = new State(output, input, arguments ?? ["ians-forth"], errors ?? Console.Error) { Bundle = bundle };
        state.Scheduler.Failed = (job, error) => Report($"{job.Name}: {error.Message}");
        editor = terminal is null ? null : new LineEditor(terminal, Complete, Idle);
        user = new UserSource(() => {
            var line = Read(out var interrupted);

            if (interrupted) {
                state.Interrupted = true;
            }

            return line;
        });
        state.Push(user);
    }

    public bool IsDefining => state.IsDefining;

    public IEnumerable<string> Included => state.Included;

    public (string Line, int Start)? Failure { get; private set; }

    public string Status {
        get {
            List<string> parts = [state.IsDefining ? "compiled" : "ok"];
            List<string> stacks = [];
            var radix = state.Radix;

            if (radix != 10) {
                parts.Add(radix == 16 ? "hex" : $"base {state.Memory[State.Base]}");
            }

            if (state.Stack.Count > 0) {
                stacks.Add(Items($"<{state.Stack.Count}>", state.Stack.Select(value => Number.Format(value, radix > 0 ? radix : 10))));
            }

            if (state.Floats.Count > 0) {
                stacks.Add(Items($"F: <{state.Floats.Count}>", state.Floats.Select(value => Number.FormatFixed(value, state.Precision))));
            }

            if (state.Bigs.Count > 0) {
                stacks.Add(Items($"B: <{state.Bigs.Count}>", state.Bigs.Select(value => Big(value, radix > 0 ? radix : 10))));
            }

            parts.AddRange(stacks);

            List<string> open = [];
            var waiting = 0;

            foreach (var control in state.Control) {
                switch (control) {
                    case ColonSys { Definition: var definition }:
                        open.Add(definition.Named ? $": {definition.Word.Name}" : ":NONAME");
                        break;

                    case Orig { Opener: "WHILE" }:
                        waiting++;
                        break;

                    case Dest:
                        open.Add(control.Opener);
                        open.AddRange(Enumerable.Repeat("WHILE", waiting));
                        waiting = 0;
                        break;

                    default:
                        open.Add(control.Opener);
                        break;
                }
            }

            if (open.Count > 0) {
                var structures = string.Join(' ', open);
                parts.Add(stacks.Count > 0 ? $"| {structures}" : structures);
            }

            return string.Join(' ', parts);

            static string Big(BigInteger value, int radix) {
                if (value.GetBitLength() > 1 << 20) {
                    return $"({value.GetBitLength()} bits)";
                }

                var number = Number.Format(value, radix);

                return number.Length <= 20 ? number : $"{number[..10]}...({number.TrimStart('-').Length} digits)";
            }

            static string Items(string label, IEnumerable<string> values) {
                List<string> shown = [];
                var length = 0;

                foreach (var value in values) {
                    if (shown.Count > 0 && length + value.Length > 40) {
                        shown.Add("...");
                        break;
                    }

                    shown.Add(value);
                    length += value.Length + 1;
                }

                shown.Add(label);
                shown.Reverse();

                return string.Join(' ', shown);
            }
        }
    }

    public string? NextArgument() =>
        state.NextArgument();

    public void ReportWarnings() =>
        state.ReportWarnings();

    public void FlushFiles() =>
        state.FlushFiles();

    public string? ReadLine() {
        state.Interrupted = false;

        var line = Read(out var interrupted);

        if (interrupted) {
            state.Reset(keepStacks: true);
            return "";
        }

        return line;
    }

    public bool Interrupt() {
        if (state.Interrupted) {
            return false;
        }

        state.Interrupted = true;
        return true;
    }

    public Completion Complete(string line, int cursor) {
        var start = cursor;
        while (start > 0 && line[start - 1] > ' ') {
            start--;
        }

        var prefix = line[start..cursor];

        if (line[..start].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is [.., var previous] && previous.ToUpperInvariant() is "INCLUDE" or "REQUIRE") {
            var name = Path.GetFileName(prefix);
            var folder = prefix[..^name.Length];
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            try {
                return new(start, [..
                    new DirectoryInfo(folder.Length > 0 ? folder : ".").EnumerateFileSystemInfos()
                        .Where(entry => entry.Name.StartsWith(name, comparison) && !entry.Name.Contains(' ') && (name.StartsWith('.') || !entry.Name.StartsWith('.')))
                        .Select(entry => entry is DirectoryInfo
                            ? new Candidate($"{folder}{entry.Name}{Path.DirectorySeparatorChar}", Finished: false)
                            : new Candidate($"{folder}{entry.Name}"))
                        .OrderBy(candidate => candidate.Text, StringComparer.FromComparison(comparison))
                ]);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                return new(start, []);
            }
        }

        if (prefix.Length == 0) {
            return new(start, []);
        }

        var lower = prefix.Any(char.IsLower) && !prefix.Any(char.IsUpper);

        return new(start, [..
            (state.Definition?.Locals ?? []).Select(name => new Candidate(name, "local"))
                .Concat(state.Order.SelectMany(list => state.Contents(list)).Select(word => new Candidate(word.Name, Effect(word))))
                .Where(candidate => candidate.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .DistinctBy(candidate => candidate.Text, StringComparer.OrdinalIgnoreCase)
                .OrderBy(candidate => candidate.Text, StringComparer.OrdinalIgnoreCase)
                .Select(candidate => lower ? candidate with { Text = candidate.Text.ToLowerInvariant() } : candidate)
        ]);

        static string Effect(Word word) =>
            word.Description.Length > 0 ? word.Description.Split('\n', 2)[0].Trim()
                : word.Source is { } source && StackComment().Match(source) is { Success: true } match ? match.Groups["effect"].Value
                : "";
    }

    public Result Interpret(string line) {
        user.Enter(line);
        state.Reload();

        var result = Guard(() => Interpret(state));
        Failure = result is Error { Located: false } && state.Source == user ? (user.Text, state.TokenStart) : null;

        return Finish(result);
    }

    public Result Include(string path) =>
        Finish(Closed(Guard(() => Include(state, path)), $"{path}: "));

    public Result Evaluate(string code) {
        user.Enter(code);
        state.Reload();

        var result = Finish(Closed(Guard(() => Interpret(state)), ""));

        state.ReportWarnings();

        return result;
    }

    public Result EachLine(string code) {
        user.Enter($":NONAME {code}");
        state.Reload();

        return Finish(Guard(() => {
            if (Interpret(state) is not Ok and var failed) {
                return failed;
            }

            if (Words.Dictionary[";"].Action(state) is not Ok and var unclosed) {
                return unclosed;
            }

            state.ReportWarnings();

            if (state.Stack.Count == 0 || !state.TryGetWord(state.Stack.Pop(), out var word)) {
                return Errors.Token();
            }

            var memory = state.Memory;
            memory.TryAllocate(256, out var line);

            try {
                for (var number = 1; input.ReadLine() is string text; number++) {
                    state.Stack.Push(line, memory.Store(line, text));

                    if (word.Call(state) is not Ok and var result) {
                        return result is Error { Located: false } error ? error with { Message = $"stdin:{number}: {error.Message}", Located = true } : result;
                    }
                }

                return Result.Ok;
            }
            finally {
                memory.TryFree(line);
            }
        }));
    }

    public static Result Interpret(State state) {
        var tokens = state.Tokens;

        for (var token = tokens.Next(); !token.IsEmpty; token = tokens.Next()) {
            state.TokenStart = tokens.Start;
            var result = Execute(state, token);
            if (result is not Ok) {
                return result is Error error ? error.Within(token) : result;
            }
        }

        return Result.Ok;
    }

    public static Result Evaluate(State state, string text, long address) {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            return Errors.Overflow();
        }

        state.Push(new StringSource(text, address));

        try {
            return Interpret(state);
        }
        finally {
            state.Pop();
        }
    }

    public static Result Load(State state, BlockSource source) {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            return Errors.Overflow();
        }

        state.Push(source);

        try {
            var result = Interpret(state);
            return result is Error { Located: false } error
                ? error with { Message = $"Block {source.Block}: {error.Message}", Located = true }
                : result;
        }
        finally {
            state.Pop();
        }
    }

    public static Result Include(State state, string path) {
        if (Resolve(state, path) is not (string resolved, var bundled)) {
            return new Error(Errors.MissingFile, $"File not found: {path}");
        }

        Stream stream;
        try {
            stream = bundled ? state.Bundle!.Open(resolved) : new FileStream(resolved, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}");
        }

        return IncludeFile(state, state.OpenFile(new StreamChannel(stream, binary: false, resolved)), resolved, bundled);
    }

    public static Result IncludeFile(State state, long id, string path, bool bundled = false) {
        if (!state.TryGetFile(id, out var channel) || channel is not StreamChannel file) {
            return new Error(Errors.FileError, "Invalid file.");
        }

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            state.CloseFile(id);
            return Errors.Overflow();
        }

        state.Included.Add(Key(path, bundled));
        var source = new FileSource(id, path, file.Settle(), bundled ? Bundle.Folder(path) : null);
        state.Push(source);

        try {
            while (state.Refill()) {
                var result = Interpret(state);
                if (result is Error { Located: false } error) {
                    return error with { Message = $"{path}:{source.Line}: {error.Message}", Located = true };
                }

                if (result is not Ok) {
                    return result;
                }
            }

            return Result.Ok;
        }
        catch (IOException exception) {
            return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}") { Located = true };
        }
        finally {
            state.Pop();
            state.CloseFile(id);
        }
    }

    public static (string Path, bool Bundled)? Resolve(State state, string path) {
        var bundle = state.Bundle;

        if (!Path.IsPathRooted(path)) {
            for (var i = state.Sources.Count - 1; i >= 0; i--) {
                if (state.Sources[i] is FileSource file) {
                    var relative = Path.Combine(file.Folder, path);

                    if (file.Bundled && bundle!.Find(relative) is string name) {
                        return (name, true);
                    }

                    if (!file.Bundled && File.Exists(relative)) {
                        return (relative, false);
                    }

                    break;
                }
            }

            if (bundle?.Find(path) is string root) {
                return (root, true);
            }
        }

        return File.Exists(path) ? (path, false) : null;
    }

    public static string Key(string path, bool bundled) =>
        bundled ? path : Path.GetFullPath(path);

    private static Result Execute(State state, ReadOnlySpan<char> token) {
        if (state.IsCompiling && state.Definition!.TryGetLocal(token, out var local)) {
            state.Compile(Words.Local(local), Effect.Push);
            return Result.Ok;
        }

        if (!state.NumberNames && TryParseInteger(token, out var integer) && state.IsDecimal) {
            return Literal(state, integer);
        }

        if (state.TryFind(token, out var word)) {
            if (word.Immediate || !state.IsCompiling) {
                return word.Action(state);
            }

            state.Compile(word);
            return Result.Ok;
        }

        return Number.TryParse(token, state.Radix, out var number, out var real) switch {
            NumberKind.Cell => Literal(state, (long)number),
            NumberKind.DoubleCell => Literal(state, Words.Literal((long)number, (long)(number >> 64)), Effect.PushPair),
            NumberKind.Float => Literal(state, Words.FloatLiteral(real), Effect.PushFloat),
            _ => new Error(Errors.Undefined, "Unable to recognize word."),
        };
    }

    private static Result Literal(State state, long value) {
        if (state.IsCompiling && (ulong)value < (ulong)Literals.Length) {
            state.Compile(Literals[value] ??= new(Words.Literal(value)) { Effect = value == 0 ? Effect.Push : Effect.Nonzero });
        }
        else if (state.IsCompiling) {
            state.Compile(Words.Literal(value), Effect.Nonzero);
        }
        else {
            state.Stack.Push(value);
        }

        return Result.Ok;
    }

    private static Result Literal(State state, Instruction push, Effect effect) {
        if (!state.IsCompiling) {
            return push(state);
        }

        state.Compile(push, effect);
        return Result.Ok;
    }

    private static bool TryParseInteger(ReadOnlySpan<char> word, out long value) {
        var negative = word.StartsWith('-');
        var digits = negative ? word[1..] : word;
        value = 0;

        if (digits.IsEmpty || digits.Length > 19) {
            return false;
        }

        var magnitude = 0UL;
        foreach (var c in digits) {
            if (!char.IsAsciiDigit(c)) {
                return false;
            }

            magnitude = magnitude * 10 + (uint)(c - '0');
        }

        value = negative ? -(long)magnitude : (long)magnitude;
        return true;
    }

    private Result Guard(Func<Result> run) {
        try {
            return run();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            while (state.Sources.Count > 1) {
                state.Pop();
            }

            return new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
        }
    }

    private Result Closed(Result result, string location) {
        if (result is not Ok || state.Definition is not { } definition) {
            return result;
        }

        while (definition.Enclosing is { } enclosing) {
            definition = enclosing;
        }

        return new Error(Errors.ControlMismatch, $"{location}Unclosed definition of {(definition.Named ? definition.Word.Name : ":NONAME")}.");
    }

    private Result Finish(Result result) {
        if (result is Error error) {
            state.Reset(keepStacks: error.Code == Errors.Quit);
        }

        return result;
    }

    private Background Idle() {
        var scheduler = state.Scheduler;

        if (!scheduler.CanRun) {
            return new("", Busy: false, Interrupted: false);
        }

        var printed = new StringWriter();

        output.Divert(printed);
        idling = scheduler.Idle = true;
        terminal!.End();

        scheduler.Sleep(15);

        terminal.Begin();
        idling = scheduler.Idle = false;
        output.Restore();

        var interrupted = state.Interrupted;
        state.Interrupted = false;

        return new(printed.ToString(), scheduler.CanRun, interrupted);
    }

    private void Report(string message) {
        if (!idling) {
            report(message);
            return;
        }

        output.EndLine();
        output.Write($"\e[31m{message}\e[0m\n");
    }

    private string? Read(out bool interrupted) {
        interrupted = false;
        output.EndLine();

        if (editor is null) {
            return input.ReadLine();
        }

        output.Flush();

        var line = editor.ReadLine(out interrupted);

        if (line is not null || interrupted) {
            output.Write(" ");
            output.Mark();
        }

        return line;
    }

    [GeneratedRegex(@"^:\s+\S+\s+(?<effect>\([^)]*\))")]
    private static partial Regex StackComment();
}
