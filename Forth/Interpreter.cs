using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

internal partial class Interpreter : IDebugger {
    public const string Prompt = "||> ";
    public const string Continuation = "... ";
    public const string Margin = "    ";

    private const string Withdrawn = "";

    private static readonly Word?[] Literals = new Word?[256];

    private readonly State state;
    private readonly UserSource user;
    private readonly Output output;
    private readonly Input input;
    private readonly ITerminal? terminal;
    private readonly LineEditor? editor;
    private readonly Action<string> report;
    private readonly StringWriter diverted = new();
    private LineEditor? stopEditor;
    private UserSource typing;
    private bool idling;
    private bool prompted;
    private bool prompting;
    private bool surfaced;
    private int stopped;

    public Interpreter(Output output, Input input, IEnumerable<string>? arguments = null, ITerminal? terminal = null, Action<string>? report = null, TextWriter? errors = null, Bundle? bundle = null, string? version = null) {
        this.output = output;
        this.input = input;
        this.terminal = terminal;
        this.report = report ?? (message => {
            output.EndLine();
            output.WriteLine(message);
        });
        state = new State(output, input, arguments ?? ["ians-forth"], errors ?? Console.Error) {
            Bundle = bundle,
            Version = version is null ? Release.Current : Release.Parse(version, tagged: false),
        };

        Bootstrap.Run(state, Bootstrap.Order);

        state.Scheduler.Failed = (job, error) => Failed(Placed(error with { Task = job.Name }));
        editor = terminal is null ? null : new LineEditor(terminal, Complete, Idle, Annotate);
        user = typing = new UserSource(ReadMore);
        state.Push(user);
        state.Debugger = this;
    }

    public bool Debugging { get; init; }

    public Action<Error>? Diagnosed { get; init; }

    public bool CanBreak => terminal is not null || prompting || Debugging;

    public bool IsDefining => state.Compiler.IsDefining;

    public State State => state;

    public IEnumerable<string> Loaded => state.Loaded;

    public (string Line, int Start)? Failure { get; private set; }

    public (long Run, long Failed) Tests => (state.Testing.TestsRun, state.Testing.TestsFailed);

    public void Cover() =>
        state.Testing.Coverage = new Coverage(state);

    public void Profile() =>
        state.Profile = new Profile(state);

    public List<string> Profiled() {
        if (state.Profile is not { } profile) {
            return [];
        }

        profile.Stop();
        state.Profile = profile.Outer;

        return profile.Table();
    }

    public void Track() {
        state.Memory.Leaks = new Leaks(state);
        state.Strict = true;
    }

    public void CheckLifetimes() =>
        state.Strict = true;

    public List<string> Leaked(string name) =>
        state.Memory.Leaks?.Describe(name) ?? [];

    public OrderedDictionary<string, object?>? LeakedJson(string name) =>
        state.Memory.Leaks?.Json(name);

    public IEnumerable<(string Word, LifetimeKind Kind)> Makers() =>
        state.Memory.Leaks?.Makers() ?? [];

    public IEnumerable<string> Waiters() =>
        state.Memory.Leaks?.Waiters() ?? [];

    public int Unjoined => state.Scheduler.Unjoined;

    public int Signalled => state.Scheduler.Signalled;

    public Bye? Leaving => state.Scheduler.Leaving;

    public Result AwaitTasks(Result result) {
        var scheduler = state.Scheduler;

        if (result is Bye || !scheduler.HasTasks) {
            return result;
        }

        if (result is not (Ok or Error { Code: Errors.Quit })) {
            return Cleaned(Guard(scheduler.CancelAll), result);
        }

        var waited = Guard(scheduler.AwaitAll);

        if (waited is Error { Leaving: { } bye }) {
            return bye;
        }

        return waited is Ok ? result : Cleaned(Guard(scheduler.CancelAll), waited);

        static Result Cleaned(Result cleanup, Result result) =>
            cleanup is Error { Leaving: { } bye } ? bye : result;
    }

    public Result End(Result result) {
        var ended = Guard(() => Words.EndTask(state, result));

        if (!state.Scheduler.HasTasks) {
            Callbacks.Retire(state);
        }

        state.ReportWarnings();

        return ended;
    }

    public List<Covered> Covered() =>
        state.Testing.Coverage?.Results(state) ?? [];

    public string Status {
        get {
            List<string> parts = [state.Compiler.IsDefining ? "compiled" : "ok"];
            var stacks = Stacks();

            if (Base() is { Length: > 0 } radix) {
                parts.Add(radix);
            }

            parts.AddRange(stacks.Select(stack => string.Join(' ', [stack.Label, .. stack.Items])));

            if (Open() is { Length: > 0 } structures) {
                parts.Add(stacks.Count > 0 ? $"| {structures}" : structures);
            }

            return string.Join(' ', parts);
        }
    }

    private string StackLine(bool colors) {
        var stacks = Stacks();
        var radix = Base();

        if (state.Compiler.IsDefining) {
            return "";
        }

        if (state.Stack.Count == 0) {
            stacks.Insert(0, ("<0>", []));
        }

        var line = new StringBuilder();

        foreach (var (label, items) in stacks) {
            line.Append(line.Length > 0 ? "  " : "").Append(Theme.Paint(label, Role.Faint, colors));

            foreach (var item in items) {
                line.Append(' ').Append(item == "..." || !colors ? Theme.Paint(item, Role.Faint, colors) : Theme.Paint($" {item} ", Role.Item));
            }
        }

        if (radix.Length > 0) {
            line.Append("  ").Append(Theme.Paint(radix, Role.Faint, colors));
        }

        return line.ToString();
    }

    private string Base() => state.Radix switch {
        10 => "",
        16 => "hex",
        _ => $"base {state.Memory[State.Base]}",
    };

    private List<(string Label, List<string> Items)> Stacks() {
        var radix = state.Radix > 0 ? state.Radix : 10;
        List<(string Label, List<string> Items)> stacks = [];

        if (state.Stack.Count > 0) {
            stacks.Add(($"<{state.Stack.Count}>", Shown(state.Stack.Select(value => Number.Format(value, radix)))));
        }

        if (state.Floats.Count > 0) {
            stacks.Add(($"F: <{state.Floats.Count}>", Shown(state.Floats.Select(value => Number.FormatFixed(value, state.Precision)))));
        }

        if (state.Bigs.Count > 0) {
            stacks.Add(($"B: <{state.Bigs.Count}>", Shown(state.Bigs.Select(value => Big(value, radix)))));
        }

        return stacks;

        static string Big(BigInteger value, int radix) {
            if (value.GetBitLength() > 1 << 20) {
                return $"({value.GetBitLength()} bits)";
            }

            var number = Number.Format(value, radix);

            return number.Length <= 20 ? number : $"{number[..10]}...({number.TrimStart('-').Length} digits)";
        }

        static List<string> Shown(IEnumerable<string> values) {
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

            shown.Reverse();

            return shown;
        }
    }

    private string Open() {
        List<string> open = [];
        var waiting = 0;

        foreach (var control in state.Compiler.Control) {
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

        return string.Join(' ', open);
    }

    public string? NextArgument() =>
        state.OptionsParsed ? null : state.NextArgument();

    public void ReportWarnings() =>
        state.ReportWarnings();

    public void CloseFiles() =>
        state.CloseFiles(pipes: false);

    public string? ReadLine() {
        state.Scheduler.Dismiss();

        var line = Read(out var interrupted);

        if (state.Scheduler.Leaving is not null) {
            return null;
        }

        if (interrupted) {
            state.Reset(keepStacks: true);
            return "";
        }

        return line;
    }

    public bool Interrupt() {
        if (state.Pressed) {
            return false;
        }

        state.Press();
        return true;
    }

    private Completion Complete(string line, int cursor) {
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
            (state.Compiler.Definition?.Locals ?? []).Select(name => new Candidate(name, "local"))
                .Concat(state.Order.SelectMany(list => state.Contents(list)).Select(word => new Candidate(word.Name, StackEffect(word))))
                .Where(candidate => candidate.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .DistinctBy(candidate => candidate.Text, StringComparer.OrdinalIgnoreCase)
                .OrderBy(candidate => candidate.Text, StringComparer.OrdinalIgnoreCase)
                .Select(candidate => lower ? candidate with { Text = candidate.Text.ToLowerInvariant() } : candidate)
        ]);
    }

    private Annotation Annotate(string line, int cursor) {
        var marks = Highlighter.Scan(state, line, cursor);

        if (cursor < 0) {
            return new(marks, "");
        }

        var hint = marks.LastOrDefault(mark => mark.Start <= cursor) is { Word: { } word } ? Hint(word) : "";

        return new(marks, hint.Length == 0 && state.Compiler.IsDefining ? $"Inside {Open()}" : hint);

        static string Hint(Word word) {
            var effect = StackEffect(word);
            var about = word.Description.Split('\n', 2) is [_, var text] ? text.TrimStart().Split('\n', 2)[0].Trim() : "";

            return effect.Length + about.Length == 0 ? "" : $"{word.Name} {effect}".TrimEnd() + (about.Length > 0 ? $"  {about}" : "");
        }
    }

    public string? Suggest(Result result) {
        if (result is not Error { Code: Errors.Undefined, Unknown: { Length: > 2 } name }) {
            return null;
        }

        var outside = Words.Lists.Where(list => !state.Order.Any(order => order.Name.Equals(list.Key, StringComparison.OrdinalIgnoreCase))).SelectMany(list => list.Value.Values.Select(word => (word.Name, Where: $" (in the {list.Key} word list)")));
        var packaged = FirstParty.Words.Where(word => !state.TryFind(word.Word.Name, out _)).Select(word => (word.Word.Name, Where: $" (in the {word.Package} package)"));
        var candidates = state.Order.SelectMany(list => state.Contents(list)).Select(word => (word.Name, Where: "")).Concat(outside).Concat(packaged);

        return Suggestions.Sentence(Suggestions.Near(name, candidates, candidate => candidate.Name).Select(candidate => Suggestions.Cased(name, candidate.Name) + candidate.Where));
    }

    private static string StackEffect(Word word) =>
        word.Description.Length > 0 ? word.Description.Split('\n', 2)[0].Trim()
            : word.Source is { } source && StackComment().Match(source) is { Success: true } match ? Contract.Groups(source, match.Groups["effect"].Index)
            : "";

    public Result Interpret(string line) {
        var source = typing;
        var snapshot = stopped > 0 ? Checkpoint.Take(state) : null;
        var restores = SaveRestores();

        source.Enter(line);
        state.Reload();

        var result = Guard(() => Interpret(state), state.Sources.IndexOf(source) + 1);
        Failure = result is Error { Located: false } && state.Source == source ? (source.Text, state.TokenStart) : null;
        result = Finish(result, restores);

        if (snapshot is not null && result is Error { Code: not Errors.Quit }) {
            snapshot.Restore(state);
        }

        return result;
    }

    public Result RunPrompt() {
        prompting = true;

        while (ReadLine() is string line) {
            if (!IsDefining && line.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase)) {
                break;
            }

            var result = Interpret(line);

            output.RestoreTerminal();

            switch (result) {
                case Ok when terminal is null:
                    var said = Status;
                    var end = said.IndexOf(' ') is >= 0 and var space ? space : said.Length;

                    output.Write($" {Theme.Paint(said[..end], Role.Faint, output.IsStyled)}{said[end..]}");
                    break;

                case Ok:
                    break;

                case Error { Code: Errors.ClosedOutput } when output.Closed:
                    return result;

                case Error error:
                    Explain(error);
                    break;

                case Bye:
                    output.EndLastLine();
                    ReportWarnings();
                    return result;
            }

            output.EndLine();
            ReportWarnings();
        }

        output.EndLine();
        return Leaving ?? Result.Ok;
    }

    public Result Debug(string message) {
        var previous = typing;
        var depth = state.Sources.Count;
        var margin = output.Margin;

        Stopping();
        output.EndLine();
        output.WriteLine(message);

        if (state.Job != state.Scheduler.Operator) {
            typing = new UserSource(ReadMore);
            state.Push(typing);
        }

        prompted = true;

        try {
            return RunPrompt() is Bye bye ? bye : Result.Ok;
        }
        finally {
            while (state.Sources.Count > depth) {
                state.Pop();
            }

            typing = previous;

            if (output.Margin != margin) {
                output.EndLine();
                output.Indent(margin);
            }

            Resuming();
        }
    }

    public Result Stop(Job job, Error error) {
        if (error.Code != Errors.Abort) {
            Report(Describe(Placed(error with { Task = job.Name })));
        }

        return Debug($"Stopped where task {job.Name} failed, with its stacks as they were. Other tasks wait while you're here, and leaving lets the task fail.");
    }

    public void Stopping() {
        if (stopped++ > 0 || !idling) {
            return;
        }

        surfaced = true;
        output.Restore();
        output.WriteStandard("\n");

        if (diverted.ToString() is { Length: > 0 } waiting) {
            diverted.GetStringBuilder().Clear();
            output.WriteStandard(waiting);
        }
    }

    public void Resuming() {
        if (--stopped > 0 || !surfaced) {
            return;
        }

        surfaced = false;
        output.EndLine();
        output.WriteStandard("\n");
        output.Divert(diverted);
    }

    public string? ReadStep(out bool interrupted) =>
        Read(out interrupted, header: false);

    public Result RunStep(string line) {
        var source = new UserSource(() => null);
        var snapshot = Checkpoint.Take(state);
        var restores = SaveRestores();
        var depth = state.Sources.Count;

        source.Enter(line);
        state.Push(source);

        var result = Guard(() => Interpret(state), depth + 1);
        Failure = result is Error { Located: false } && state.Source == source ? (source.Text, state.TokenStart) : null;

        while (state.Sources.Count > depth) {
            state.Pop();
        }

        output.RestoreTerminal();

        if (result is Bye or Error { Code: Errors.Quit } or Error { Leaving: not null }) {
            return result;
        }

        if (result is Error error) {
            snapshot.Restore(state);
            state.PutBackRestores(restores);
            Explain(error);
        }

        output.EndLine();
        ReportWarnings();

        return Result.Ok;
    }

    private void Explain(Error error) {
        if (error.Code is Errors.Quit or Errors.Abort) {
            return;
        }

        ReportError(
            output,
            Describe(error),
            terminal is not null && Failure is { } failure ? LineEditor.Point(failure.Line, failure.Start, terminal.Width - Margin.Length, repeat: !output.IsMarked) : [],
            terminal is not null ? Suggest(error) : null,
            terminal is not null ? Margin : ""
        );
    }

    private string? ReadMore() {
        var line = Read(out var interrupted);

        if (interrupted) {
            state.Press();
        }

        return line;
    }

    public static string Describe(Error error) =>
        string.Join('\n', error.Lines());

    public static void ReportError(Output output, string message, string[]? pointer = null, string? suggestion = null, string margin = "") {
        output.EndLineBefore(Console.Error);

        var colors = Theme.OnErrors;
        var lines = message.Split('\n');
        pointer ??= [];

        foreach (var line in pointer.SkipLast(1)) {
            Console.Error.WriteLine($"{margin}{Theme.Paint(line, Role.Faint, colors)}");
        }

        foreach (var line in pointer.TakeLast(1).Append(lines[0])) {
            Console.Error.WriteLine($"{margin}{Theme.Paint(line, Role.Error, colors)}");
        }

        foreach (var line in lines.Skip(1)) {
            Console.Error.WriteLine($"{margin}{line}");
        }

        if (suggestion is not null) {
            Console.Error.WriteLine($"{margin}{suggestion}");
        }
    }

    public Result Include(string path) {
        if (state.Bundle is null) {
            if (!WorkingFolder.TryFull(path, out var full)) {
                return new Error(Errors.FileError, $"Unable to read {path}: {WorkingFolder.Deleted}") { Located = true };
            }

            state.Main ??= full;
        }

        var restores = SaveRestores();

        return Finish(Closed(Guard(() => Include(state, path))), restores);
    }

    public Result Evaluate(string code) {
        var restores = SaveRestores();

        user.Enter(code);
        state.Reload();

        var result = Finish(Closed(Guard(() => Interpret(state))), restores);

        state.ReportWarnings();

        return result;
    }

    public Result Run(Func<Result> run) {
        var restores = SaveRestores();
        var result = Finish(Closed(Guard(run)), restores);

        state.ReportWarnings();

        return result;
    }

    public Result EachLine(string code) {
        var restores = SaveRestores();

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
            var line = memory.Allocate(256);

            try {
                for (var number = 1; input.ReadLine() is string text; number++) {
                    state.Stack.Push(line, memory.Store(line, text));

                    if (word.Action(state) is not Ok and var result) {
                        var place = $"stdin:{number}:1";

                        return result switch {
                            Error { Located: false } error => error.At(place),
                            Error { Included: not null } nested => nested.IncludedFrom(place),
                            _ => result,
                        };
                    }
                }

                return Result.Ok;
            }
            finally {
                memory.TryFree(line);
            }
        }), restores);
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
                ? error.Flatten($"Block {source.Block}: ") with { Located = true }
                : result;
        }
        finally {
            state.Pop();
        }
    }

    public static Result Include(State state, string path) {
        Location? location;

        try {
            location = Resolve(state, path, false);
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }

        if (location is not { } found) {
            return Missing(path, false);
        }

        var key = Key(found.Path, found.Bundled, found.FileSystem);

        return Await(state, key, null, false, out _) is Error error ? error : Include(state, found, path, key);
    }

    public static Error Missing(string path, bool packages) =>
        new(Errors.MissingFile, packages && Packages.IsPackage(path) ? $"Package not found: {path}" : $"File not found: {path}");

    public static Result Include(State state, Location found, string path, string key, Attempt? joined = null) =>
        Load(state, key, found.Package, joined, () => {
            if (found.FileSystem is { } system) {
                try {
                    var opened = Open(state, system, found.Path);

                    return found.Package is null
                        ? RunFile(state, opened, found.Path, system: system)
                        : Packages.Load(state, found, () => Joined(state, RunFile(state, opened, found.Path, system: system)));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}");
                }
            }

            Stream stream;

            try {
                stream = found.Bundled ? state.Bundle!.Open(found.Path) : new FileStream(found.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}");
            }

            var id = state.OpenFile(Fid.Of(stream, binary: false, found.Path));

            state.Loaded.Add(key);

            return found.Package is null
                ? RunFile(state, id, found.Path, found.Bundled)
                : Packages.Load(state, found, () => Joined(state, RunFile(state, id, found.Path, found.Bundled)));
        });

    public static Result IncludeFile(State state, long id, string path) {
        var key = Key(path, false);

        if (Await(state, key, null, false, out _) is Error error) {
            state.CloseFile(id);
            return error;
        }

        state.Loaded.Add(key);

        return Load(state, key, null, null, () => RunFile(state, id, path));
    }

    private static Result Joined(State state, Result result) =>
        result is Ok && state.Job.Attempt?.Lead is { Done: true, Outcome: not Ok and var failed }
            ? failed
            : result;

    private static Result Load(State state, string key, string? root, Attempt? joined, Func<Result> run) {
        var job = state.Job;
        var lead = joined ?? Leading(state, root, job);
        var attempt = new Attempt(job) { Lead = lead };
        var outer = job.Attempt;
        var owned = !state.Loading.TryGetValue(key, out var held) || held.Job != job;
        var leads = root is not null && lead is null;
        var finished = false;
        var result = Result.Ok;

        if (owned) {
            state.Loading[key] = attempt;
        }

        if (leads) {
            state.PackageLoads[root!] = attempt;
        }

        if (root is not null) {
            job.Attempt = attempt;
        }

        try {
            result = run();
            finished = true;

            if (result is Ok && !state.Included.Contains(key)) {
                state.Included.Add(key);
                (root is null ? outer : lead)?.Recorded.Add(key);
            }

            if (result is Ok) {
                lead?.Recorded.AddRange(attempt.Recorded);
            }

            return result;
        }
        finally {
            job.Attempt = outer;

            if (root is not null && (!finished || result is not Ok)) {
                foreach (var recorded in attempt.Recorded) {
                    if (state.Included.IndexOf(recorded) is >= 0 and var at) {
                        state.Included[at] = Withdrawn;
                    }
                }
            }

            if (owned || leads) {
                attempt.Outcome = finished ? result : new Error(Errors.Unsupported, $"Internal error while loading {Words.Shown(key)}.");
                attempt.Done = true;
            }

            if (owned && state.Loading.TryGetValue(key, out var current) && current == attempt) {
                state.Loading.Remove(key);
            }

            if (leads && state.PackageLoads.TryGetValue(root!, out var package) && package == attempt) {
                state.PackageLoads.Remove(root!);
            }
        }
    }

    private static Attempt? Leading(State state, string? root, Job job) =>
        root is not null && state.PackageLoads.TryGetValue(root, out var leading) && leading.Job == job && !leading.Done
            ? leading
            : null;

    public static Result Await(State state, string key, string? root, bool require, out Attempt? joined) {
        var me = state.Job;

        joined = null;
        state.Memory.Leaks?.Waited();

        while (true) {
            var package = false;
            var attempt = Blocking(state.Loading, key, me);

            if (attempt is null && root is not null) {
                attempt = Blocking(state.PackageLoads, root, me);
                package = attempt is not null;
            }

            if (attempt is null) {
                return Result.Ok;
            }

            if (Cycles(attempt, package, me)) {
                joined = attempt;
                return Result.Ok;
            }

            var name = package
                ? state.PackageScopes.GetValueOrDefault(root!)?.Name ?? Words.Shown(root!)
                : Words.Shown(key);

            bool ready() =>
                attempt.Done || !attempt.Job.Running || Cycles(attempt, package, me);

            me.Awaiting = attempt;
            me.AwaitingPackage = package;

            var result = state.Scheduler.Await(ready, $"waits for {name} to load");

            me.Awaiting = null;
            me.AwaitingPackage = false;

            if (result is not Ok) {
                return result;
            }

            if (require && !package && attempt.Done && attempt.Outcome is not Ok) {
                return attempt.Outcome;
            }
        }
    }

    private static Attempt? Blocking(Dictionary<string, Attempt> loads, string key, Job me) =>
        loads.TryGetValue(key, out var attempt) && attempt.Job != me && attempt.Job.Running && !attempt.Done
            ? attempt
            : null;

    private static bool Cycles(Attempt attempt, bool package, Job me) {
        HashSet<Job> seen = [];
        var others = false;
        var job = attempt.Job;

        while (seen.Add(job)) {
            if (job == me) {
                return package || !others;
            }

            if (job.Awaiting is { Done: false } awaited && job.Running) {
                others |= job.AwaitingPackage;
                job = awaited.Job;
            }
            else if (job.Joining is { Running: true } joining) {
                job = joining;
            }
            else {
                return false;
            }
        }

        return false;
    }

    public static Result RunFile(State state, long id, string path, bool bundled = false, Func<State, Result>? interpret = null, FileSystem? system = null) {
        if (!state.TryGetFile(id, out var opened)) {
            return state.Unopened(Errors.FileError, id);
        }

        if (opened.Beneath is not StreamFid file) {
            return new Error(Errors.FileError, $"Requires a file id of a file on the disk, not {Errors.Fid(id)}.");
        }

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            state.CloseFile(id);
            return Errors.Overflow();
        }

        var source = new FileSource(id, path, file.Settle(), system is not null ? FileSystem.Parent(path) : bundled ? Bundle.Folder(path) : null, system);
        state.Push(source);

        try {
            while (state.Refill()) {
                var result = (interpret ?? Interpret)(state);

                if (result is Error { Located: false } error) {
                    var (line, column) = error.Opened ?? (source.Line, state.TokenStart + 1);
                    return error.At($"{Words.Shown(source.FullPath)}:{line}:{column}");
                }

                if (result is Error { Included: not null } nested) {
                    return nested.IncludedFrom($"{Words.Shown(source.FullPath)}:{source.Line}:{state.TokenStart + 1}");
                }

                if (result is not Ok) {
                    return result;
                }
            }

            if (state.Job.Trial is { } trial && ReferenceEquals(trial.Source, source)) {
                state.Job.Trial = null;
                return Errors.Mismatch("Unclosed T{.").At($"{Words.Shown(source.FullPath)}:{trial.Number}:{trial.Start + 1}");
            }

            return Result.Ok;
        }
        catch (IOException exception) {
            return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}") { Located = true };
        }
        catch (OutOfMemoryException) {
            return Errors.OutOfMemory().At($"{Words.Shown(source.FullPath)}:{source.Line}:{state.TokenStart + 1}");
        }
        finally {
            state.Pop();
            state.CloseFile(id);
        }
    }

    public static Location? Resolve(State state, string path, bool packages) {
        if (packages && Packages.TryFind(state, path, out var package)) {
            return package;
        }

        if (state.FileSystem is not DiskSystem) {
            return Resolve(state, state.FileSystem, path);
        }

        var bundle = state.Bundle;

        if (!Path.IsPathRooted(path)) {
            for (var i = state.Sources.Count - 1; i >= 0; i--) {
                if (state.Sources[i] is FileSource { FileSystem: null } file) {
                    var relative = Path.Combine(file.Folder, path);

                    if (file.Bundled && bundle!.Find(relative) is string name) {
                        return new(name, true);
                    }

                    if (!file.Bundled && File.Exists(relative)) {
                        return new(relative, false);
                    }

                    break;
                }

                if (state.Sources[i] is FileSource) {
                    break;
                }
            }

            if (bundle?.Find(path) is string root) {
                return new(root, true);
            }
        }

        return bundle?.EmbeddedFile(path) is string embedded
            ? new(embedded, true)
            : File.Exists(path)
                ? new(path, false)
                : null;
    }

    public static string Key(string path, bool bundled, FileSystem? system = null) =>
        system is not null ? $"{system.Number}:{path}" : bundled ? path : Path.GetFullPath(path);

    private static Location? Resolve(State state, FileSystem system, string path) {
        for (var i = state.Sources.Count - 1; i >= 0; i--) {
            if (state.Sources[i] is FileSource file) {
                if (ReferenceEquals(file.FileSystem, system) && FileSystem.Clean(FileSystem.Join(file.Folder, path)) is string relative && system.Kind(relative) == PathKind.File) {
                    return new(relative, false, FileSystem: system);
                }

                break;
            }
        }

        return FileSystem.Clean(path) is string clean && system.Kind(clean) == PathKind.File ? new(clean, false, FileSystem: system) : null;
    }

    private static long Open(State state, FileSystem system, string path) {
        var id = system.Open(path, binary: false);

        if (state.TryGetFile(id, out var file) && file.Beneath is StreamFid) {
            return id;
        }

        var text = new StringBuilder();

        try {
            for (var code = file!.Read(); code >= 0; code = file.Read()) {
                text.Append(code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code) ? new Rune((int)code) : Rune.ReplacementChar);
            }
        }
        finally {
            state.CloseFile(id);
        }

        return state.OpenFile(Fid.Of(new MemoryStream(Encoding.UTF8.GetBytes(text.ToString()), writable: false), binary: false, path));
    }

    public static Result Execute(State state, ReadOnlySpan<char> token) {
        if (state.IsCompiling && state.Compiler.Definition!.TryGetLocal(token, out var local)) {
            state.Compile(Words.Local(local), Effect.Push);
            return Result.Ok;
        }

        if (!state.NumberNames && TryParseInteger(token, out var integer) && state.IsDecimal) {
            return Literal(state, integer);
        }

        if (state.TryFind(token, out var word)) {
            if (word.Immediate || !state.IsCompiling) {
                if (state.Inspecting) {
                    Inspect(word);
                }

                var result = word.Action(state);
                return result is Error error ? error.In(word) : result;
            }

            state.Compile(word);
            return Result.Ok;
        }

        return Number.TryParse(token, state.Radix, out var number, out var real) switch {
            NumberKind.Cell => Literal(state, (long)number),
            NumberKind.DoubleCell => Literal(state, Words.Literal((long)number, (long)(number >> 64)), Effect.PushPair),
            NumberKind.Float => Literal(state, Words.FloatLiteral(real), Effect.PushFloat),
            _ => new Error(Errors.Undefined, Errors.Unrecognized("Unable to recognize word.", token.ToString())) { Unknown = token.ToString() },
        };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Inspect(Word word) {
        if (!Highlighter.IsBuiltIn(word) || !word.Immediate && word.Name is not (":" or ":NONAME")) {
            throw new Refusal(Errors.Inspecting());
        }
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

    private Result Guard(Func<Result> run, int floor = 1) {
        try {
            return run();
        }
        catch (Exception exception) {
            while (state.Sources.Count > Math.Max(floor, 1)) {
                state.Pop();
            }

            return exception is OutOfMemoryException ? Errors.OutOfMemory() : new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
        }
    }

    private Result Closed(Result result) =>
        result is Ok && state.Compiler.Definition is { } definition ? definition.Unclosed() : result;

    public Error Placed(Error error) =>
        error.Located || state.Reading() is null || state.Location() is not { } place ? error : error.At(place, included: false);

    private Result Finish(Result result, long[] restores) {
        if (result is Error { Leaving: { } bye }) {
            return bye;
        }

        if (result is Error error) {
            state.Reset(keepStacks: error.Code == Errors.Quit || Debugging);
            state.PutBackRestores(restores);
        }

        return result;
    }

    private long[] SaveRestores() {
        var count = state.CatchRestores.Count;
        long[] restores = count == 0 ? [] : new long[count];

        state.SaveRestores(restores);

        return restores;
    }

    private Background Idle() {
        var scheduler = state.Scheduler;

        if (!scheduler.CanRun) {
            if (!Signals.Installed) {
                return new("", Busy: false, Interrupted: false);
            }

            Signals.Nap();

            return new("", Busy: true, Interrupted: scheduler.Leaving is not null);
        }

        diverted.GetStringBuilder().Clear();
        output.Divert(diverted);
        idling = scheduler.Idle = true;
        terminal!.End();

        state.Job.Waits = "waits at the prompt";
        scheduler.Sleep(15);
        state.Job.Waits = null;

        terminal.Begin();
        idling = scheduler.Idle = false;
        output.Restore();

        var interrupted = state.Pressed || scheduler.Leaving is not null;
        scheduler.Dismiss();

        var text = string.Join('\n', diverted.ToString().Split('\n').Select(line => line.Length > 0 ? Margin + line : line));

        return new(text, scheduler.CanRun, interrupted);
    }

    private void Failed(Error error) {
        if (Diagnosed is { } diagnosed) {
            diagnosed(error);
            return;
        }

        Report(Describe(error));
    }

    private void Report(string message) {
        if (!idling) {
            report(message);
            return;
        }

        var lines = message.Split('\n');

        output.EndStandardLine();
        output.WriteStandard($"{string.Join('\n', lines.Skip(1).Prepend(Theme.Paint(lines[0], Role.Error, terminal?.Colors ?? false)))}\n");
    }

    private string? Read(out bool interrupted, bool header = true) {
        interrupted = false;
        output.EndLine();

        if (editor is null) {
            return Signals.Installed && input.Ready is false ? ReadAside() : input.ReadLine();
        }

        var reader = stopped > 0 ? stopEditor ??= new LineEditor(terminal!, Complete, annotate: Annotate) : editor;

        output.Flush();
        reader.Header = header && prompted ? StackLine(terminal is { Colors: true }) : "";
        reader.Prompt = state.Compiler.IsDefining ? (Continuation, Role.Faint) : (Prompt, Role.Prompt);
        prompted = true;

        var line = reader.ReadLine(out interrupted);

        if (line is not null || interrupted) {
            output.WriteLine();
            output.Mark();
            output.Indent(Margin);
        }

        return line;
    }

    private string? ReadAside() {
        var reading = Task.Run(input.ReadLine);

        while (!reading.Wait(100)) {
            if (state.Scheduler.Leaving is not null) {
                return null;
            }
        }

        return reading.GetAwaiter().GetResult();
    }

    [GeneratedRegex(@"^:\s+\S+\s+(?<effect>\([^)]*\))")]
    private static partial Regex StackComment();
}
