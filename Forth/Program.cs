using System.Globalization;
using System.Text;
using Forth;
using static Forth.Interpreter;

WorkingFolder.Remember();

var standard = Console.IsOutputRedirected ? new StandardOutputStream() : null;

using var writer = standard is not null
    ? new StreamWriter(
        standard,
        Console.OutputEncoding.CodePage == Encoding.UTF8.CodePage
            ? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            : Console.OutputEncoding,
        bufferSize: 16384
    )
    : Console.Out;

var output = new Output(writer) { Raw = standard ?? Console.OpenStandardOutput() };

standard?.Lost = output.Lose;

var input = new Input(Console.IsInputRedirected ? new FidReader(Fid.Of(new StandardInputStream(Console.OpenStandardInput()), binary: false)) : Console.In, output.Flush);

if (Bundle.Read(Environment.ProcessPath) is { } bundle) {
    var name = OperatingSystem.IsWindows() ? Path.GetFileNameWithoutExtension(Environment.ProcessPath) : Path.GetFileName(Environment.ProcessPath);
    var program = new Interpreter(output, input, [name!, .. args], ConsoleTerminal.TryCreate(), message => ReportError(output, message), bundle: bundle);

    Signals.Install(prompt: false);
    Signals.Listen(program);

    var exit = Exit(program.End(program.AwaitTasks(program.Include(bundle.Main))), output, program.Unjoined > 0, program.Signalled);

    program.CloseFiles();
    return Ended(exit, output);
}

args = OutputOptions.Parse(args, out var json, out var markdown);

if (OutputOptions.Refusal(args, json, markdown) is { } refusal) {
    return Ended(Misused(refusal, output, json && !markdown ? new JsonReport() : null), output);
}

if (FindCommand.Finds(args, json)) {
    return FindCommand.Run(args, json, markdown, output);
}

switch (args) {
    case ["--build", ..]:
        return Build(args[1..], output);

    case ["--get"]:
        return Get(null, output);

    case ["--get", "--check"]:
        return Check(output);

    case ["--get", var name, var url, var tag]:
        return Get(new Dependency(name, url, tag), output);

    case ["--get", ..]:
        return Misused("Usage: ians-forth --get, ians-forth --get --check, or ians-forth --get NAME URL TAG", output);

    case ["--lsp"]:
        return LanguageServer.Serve();

    case ["--mcp"]:
        return McpServer.Serve();

    case ["--check", "--strict", ..]:
        return Ended(LanguageServer.Check(args[2..], json ? output : null, strict: true), output);

    case ["--check", ..]:
        return Ended(LanguageServer.Check(args[1..], json ? output : null), output);

    case ["--portability", ..]:
        return PortabilityCommand.Run(args[1..]);

    case ["--format", ..]:
        return FormatCommand.Run(args[1..]);

    case ["--debug", _, ..]:
        return Ended(Debug(args[1..], output, input), output);

    case ["--debug"]:
        return Misused("Usage: ians-forth --debug FILE ARG...", output);

    case ["--profile", _, ..]:
        return Ended(Profile(args[1..], output, input), output);

    case ["--profile"]:
        return Misused("Usage: ians-forth --profile FILE ARG...", output);

    case ["--watch", _, ..]:
        return Ended(Watch(args[1..], output, input), output);
    
    case ["--watch"]:
        return Misused("Usage: ians-forth --watch FILE ARG...", output);
    
    case ["--test", "--cover", _, ..]:
        return Ended(Test(args[2..], cover: true, output, input, json ? new JsonReport() : null), output);
    
    case ["--test", _, ..] when args[1] != "--cover":
        return Ended(Test(args[1..], cover: false, output, input, json ? new JsonReport() : null), output);

    case ["--test", ..]:
        return Ended(Misused("Usage: ians-forth --test FILE..., ians-forth --test --cover FILE..., or ians-forth --test FILE:LINE", output, json ? new JsonReport() : null), output);
}

var report = json ? new JsonReport() : null;
var printed = json ? new StringWriter() : null;
var running = printed is null ? output : new Output(printed);
var terminal = json ? null : ConsoleTerminal.TryCreate();
var interpreter = new Interpreter(
    running,
    input,
    ["ians-forth", .. args],
    terminal,
    message => ReportError(output, message, margin: output.Margin)
) {
    Diagnosed = report is null ? null : report.Error,
};

if (report is not null) {
    interpreter.State.Warned = report.Warning;
}

Signals.Install(prompt: args.Length == 0);
Signals.Listen(interpreter);

var status = args.Length > 0 ? Exit(interpreter.End(interpreter.AwaitTasks(RunArguments(interpreter))), output, interpreter.Unjoined > 0, interpreter.Signalled, report) : RunRepl(interpreter, output, terminal);

interpreter.CloseFiles();

if (report is not null) {
    running.Flush();
    report["output"] = printed!.ToString();
    report.Write(output);
}

return Ended(status, output);

static Result RunArguments(Interpreter interpreter) {
    var included = false;

    while (interpreter.NextArgument() is string argument) {
        var option = !included && argument.Length > 2 && argument.StartsWith("--", StringComparison.Ordinal) && !File.Exists(argument);

        included |= argument is not ("-e" or "-n") && !option;

        var result = argument switch {
            "-e" or "-n" when interpreter.NextArgument() is string code => argument == "-e" ? interpreter.Evaluate(code) : interpreter.EachLine(code),
            "-e" or "-n" => Errors.Argument($"Missing code after {argument}.") with { Located = true, Misuse = "" },
            _ when option => Unknown(argument),
            _ => interpreter.Include(argument),
        };

        if (result is not Ok) {
            return result;
        }
    }

    return Result.Ok;

    static Error Unknown(string option) {
        var known = Usage.Options.Contains(option);
        var near = known ? null : Suggestions.Sentence(Suggestions.Near(option, Usage.Options, name => name));

        return Errors.Argument(known ? $"Misplaced option {option}." : $"Unknown option {option}.") with {
            Located = true,
            Misuse = near ?? "ians-forth --help lists the command line's options.",
        };
    }
}

static int Exit(Result result, Output output, bool unjoined, int signalled, JsonReport? report = null) {
    output.RestoreTerminal();

    switch (result) {
        case Error { Code: Errors.UserInterrupt } when signalled > 0:
            output.EndLastLine();
            return Signals.Stop(signalled);

        case Error { Code: Errors.ClosedOutput } when output.Closed:
            return Signals.Lost();

        case Error { Code: Errors.Quit } or Ok or Bye { Given: false }:
            output.EndLastLine();
            return unjoined ? 1 : 0;

        case Bye { Status: var status }:
            output.EndLastLine();
            return status;

        case Error { Code: Errors.Abort }:
            output.EndLastLine();
            return 1;

        case Error { Misuse: { } hint } error when report is null:
            ReportError(output, error.Text, suggestion: hint.Length > 0 ? hint : null);
            return 2;

        case Error { Misuse: not null } error:
            report!.Error(error.Text);
            return 2;

        case Error error when report is not null:
            report.Error(error);
            return 1;

        case Error error:
            ReportError(output, Describe(error));
            return 1;
    }

    return 0;
}

static int Misused(string message, Output output, JsonReport? report = null) {
    if (report is null) {
        ReportError(output, message);
    }
    else {
        report.Error(message);
        report.Write(output);
    }

    return 2;
}

static int Ended(int status, Output output) {
    output.Flush();

    if (status == 0 && output.Closed) {
        status = Signals.Lost();
    }

    Signals.End();
    Signals.Raise();

    return status;
}

static int Build(string[] arguments, Output output) {
    List<string> patterns = [];
    List<string> rest = [];

    for (var i = 0; i < arguments.Length; i++) {
        if (arguments[i] == "--embed" && i + 1 < arguments.Length) {
            patterns.Add(arguments[++i]);
        }
        else {
            rest.Add(arguments[i]);
        }
    }

    string file;
    string target;

    if (rest is [var named, "-o", var into]) {
        file = named;
        target = into;
    }
    else if (rest is []) {
        if (Packages.FindProject(WorkingFolder.Current) is not { } project) {
            ReportError(output, $"There's no {Project.FileName} here or in a folder above, so use ians-forth --build FILE -o OUT.");
            return 1;
        }

        var (described, error) = Packages.Read(project);

        if (described is null) {
            ReportError(output, error!);
            return 1;
        }

        if (described.Main is not { } main) {
            ReportError(output, $"{Path.Combine(project, Project.FileName)} needs a MAIN line naming the program's file.");
            return 1;
        }

        file = Path.Combine(project, main);
        target = Path.Combine(project, described.Output ?? Path.GetFileNameWithoutExtension(main));

        if (OperatingSystem.IsWindows() && !target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) {
            target += ".exe";
        }

        patterns.InsertRange(0, described.Embeds);
    }
    else {
        return Misused("Usage: ians-forth --build FILE -o OUT, or ians-forth --build in a project, with --embed PATTERN for each pattern of files to embed", output);
    }

    if (!WorkingFolder.TryFull(file, out var program) || !WorkingFolder.TryFull(target, out var built)) {
        ReportError(output, $"Unable to build {target}: {WorkingFolder.Deleted}");
        return 1;
    }

    if (!File.Exists(file)) {
        ReportError(output, $"File not found: {file}");
        return 1;
    }

    var executable = Environment.ProcessPath!;
    var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
    var replaced = built switch {
        var path when path.Equals(program, comparison) => "the program's own file",
        var path when path.Equals(executable, comparison) => "ians-forth itself",
        _ => null,
    };

    if (replaced is not null) {
        ReportError(output, $"Unable to build {target}, because that's {replaced}.");
        return 1;
    }

    var folder = Path.GetDirectoryName(program)!;
    var home = Packages.FindProject(folder);
    var user = home is null;

    home ??= Packages.UserFolder;

    try {
        List<string> problems = [];
        var packages = home is null ? [] : Packages.Verify(home, user, problems, _ => { }, Release.Current);

        if (problems.Count == 0 && Bundle.Write(executable, file, target, home, packages, patterns) is string refusal) {
            problems.Add(refusal);
        }

        foreach (var problem in problems) {
            ReportError(output, problem);
        }

        return problems.Count == 0 ? 0 : 1;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) {
        ReportError(output, $"Unable to build {target}: {exception.Message}");
        return 1;
    }
}

static int Get(Dependency? added, Output output) {
    var user = Packages.UserFolder;
    var folder = Packages.FindProject(WorkingFolder.Current) ?? (added is not null || user is not null && File.Exists(Path.Combine(user, Project.FileName)) ? user : null);

    if (folder is null) {
        ReportError(output, added is null
            ? $"There's no {Project.FileName} here or in a folder above. To get a package for scripts outside a project, use ians-forth --get NAME URL TAG."
            : "Unable to find a folder for your packages.");
        return 1;
    }

    Directory.CreateDirectory(folder);

    if (Packages.Get(folder, added, output.WriteLine, Release.Current) is string failure) {
        ReportError(output, failure);
        return 1;
    }

    return 0;
}

static int Check(Output output) {
    var project = Packages.FindProject(WorkingFolder.Current);
    var folder = project ?? Packages.UserFolder;

    if (folder is null) {
        return 0;
    }

    List<string> problems = [];

    Packages.Verify(folder, project is null, problems, output.WriteLine, Release.Current);

    foreach (var problem in problems) {
        ReportError(output, problem);
    }

    return problems.Count == 0 ? 0 : 1;
}

static int Test(string[] arguments, bool cover, Output output, Input input, JsonReport? report) {
    var passed = 0L;
    var failed = 0L;
    List<Covered> covered = [];
    List<string> leaks = [];
    List<object?> left = [];
    var places = new Dictionary<string, int>();
    List<(string File, int? Line)> files = [];
    var refused = false;

    foreach (var argument in arguments) {
        if (File.Exists(argument) || !Chosen(argument, out var file, out var line) || !File.Exists(file)) {
            files.Add((argument, null));
            continue;
        }

        if (Read(file) is { } text && TestLines.Refusal(text, line) is { } refusal) {
            if (report is null) {
                ReportError(output, $"{file}:{line}: {refusal}");
            }
            else {
                report.Error(refusal, file: file, line: line);
            }

            refused = true;
        }

        files.Add((file, line));
    }

    if (refused) {
        report?.Write(output);
        return 2;
    }

    var printed = report is null ? null : new StringWriter();
    var running = printed is null ? output : new Output(printed);
    List<TestResult>? results = report is null ? null : [];
    int? stopped = null;

    Signals.Install(prompt: false);

    foreach (var (file, chosen) in files) {
        var interpreter = new Interpreter(
            running,
            input,
            ["ians-forth", file],
            report is null ? ConsoleTerminal.TryCreate() : null,
            message => ReportError(output, message)
        ) {
            Diagnosed = report is null ? null : report.Error,
        };
        var testing = interpreter.State.Testing;

        if (report is not null) {
            interpreter.State.Warned = report.Warning;
            testing.Results = results;
        }

        if (chosen is { } line && WorkingFolder.TryFull(file, out var full)) {
            testing.Only = (full, line);
        }

        if (cover) {
            interpreter.Cover();
        }

        interpreter.Track();

        Signals.Listen(interpreter);

        var included = interpreter.Include(file);
        var open = interpreter.State.Job.Trial;
        var result = interpreter.End(interpreter.AwaitTasks(included));
        var leaked = interpreter.Leaked(file);
        var leakedJson = interpreter.LeakedJson(file);

        Signals.Listen(null);
        running.RestoreTerminal();
        interpreter.CloseFiles();

        var (run, failures) = interpreter.Tests;
        passed += run - failures;
        failed += failures;

        if (result is Error { Code: Errors.UserInterrupt } && interpreter.Signalled > 0) {
            running.EndLastLine();
            stopped = Signals.Stop(interpreter.Signalled);
            break;
        }

        if (result is Error { Code: Errors.ClosedOutput } && output.Closed) {
            return Signals.Lost();
        }

        if (results is not null && result is Error { Code: not Errors.Quit } thrown && open is { Counted: true }) {
            results.Add(new(open.Place, testing.Label, "T{", "threw") { Problem = JsonReport.Message(thrown) });
        }

        switch (result) {
            case Bye { Status: not 0 and var status }:
                Failed($"Exit status {status}.");
                failed++;
                break;

            case Error { Code: not Errors.Quit } error:
                if (error.Text.Length > 0) {
                    if (report is null) {
                        ReportError(output, Describe(error));
                    }
                    else {
                        report.Error(error);
                    }
                }

                failed++;
                break;

            case var _ when interpreter.Unjoined > 0:
                Failed("A task failed, and nothing joined it.");
                failed++;
                break;
        }

        leaks.AddRange(leaked);

        if (leakedJson is not null) {
            left.Add(leakedJson);
        }

        var seen = new Dictionary<string, int>();

        foreach (var definition in interpreter.Covered()) {
            var place = $"{definition.File}:{definition.Line}: {definition.Name}";
            var key = $"{place} {seen[place] = seen.GetValueOrDefault(place) + 1}";

            if (places.TryGetValue(key, out var index)) {
                covered[index].Ran |= definition.Ran;
            } else {
                places[key] = covered.Count;
                covered.Add(definition);
            }
        }

        void Failed(string message) {
            if (report is null) {
                ReportError(output, $"{file}: {message}");
            }
            else {
                report.Error(message, file: file);
            }
        }
    }

    if (report is not null) {
        running.Flush();

        report["tests"] = results!.Select(result => (object?)result.Json()).ToList();
        report["totals"] = new OrderedDictionary<string, object?> { ["passed"] = JsonReport.Number(passed), ["failed"] = JsonReport.Number(failed) };
        report["leaks"] = left;
        report["coverage"] = cover ? Coverage.Json(covered) : null;
        report["output"] = printed!.ToString();
        report.Write(output);

        return stopped ?? (failed > 0 ? 1 : 0);
    }

    if (stopped is { } signal) {
        return signal;
    }

    output.EndLine();
    output.WriteLine((passed, failed) switch {
        (0, 0) => "No tests ran.",
        (1, 0) => "1 test passed.",
        (_, 0) => $"{passed} tests passed.",
        _ => $"{passed} {(passed == 1 ? "test" : "tests")} passed, {failed} failed.",
    });

    foreach (var line in leaks) {
        output.WriteLine(line);
    }

    if (cover) {
        foreach (var line in Coverage.Describe(covered)) {
            output.WriteLine(line);
        }
    }

    return failed > 0 ? 1 : 0;

    static string? Read(string file) {
        try {
            return File.ReadAllText(file);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return null;
        }
    }

    static bool Chosen(string argument, out string file, out int line) {
        var colon = argument.LastIndexOf(':');

        file = colon > 0 ? argument[..colon] : argument;
        line = 0;

        return colon > 0 && int.TryParse(argument.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out line) && line > 0;
    }
}

static int Watch(string[] arguments, Output output, Input input) {
    if (!WorkingFolder.TryFull(arguments[0], out var file)) {
        ReportError(output, $"Unable to read {arguments[0]}: {WorkingFolder.Deleted}");
        return 1;
    }

    if (!File.Exists(file)) {
        ReportError(output, $"File not found: {arguments[0]}");
        return 1;
    }

    var home = WorkingFolder.Remember();
    var comparer = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
    var watched = new Dictionary<string, (DateTime, long)>(comparer) { [file] = Stamp(file) };
    var gate = new Lock();
    using var changed = new AutoResetEvent(false);
    Interpreter? running = null;

    Signals.Install(prompt: false);

    new Thread(() => {
        while (true) {
            Thread.Sleep(200);

            lock (gate) {
                foreach (var path in watched.Keys.ToArray()) {
                    if (Stamp(path) is var stamp && stamp != watched[path]) {
                        watched[path] = stamp;

                        changed.Set();
                        running?.Interrupt();
                    }
                }
            }
        }
    })
    {
        IsBackground = true
    }
        .Start();

    while (true) {
        if (home is not null && Directory.Exists(home)) {
            WorkingFolder.Set(home);
        }

        var interpreter = new Interpreter(output, input, ["ians-forth", .. arguments], ConsoleTerminal.TryCreate(), message => ReportError(output, message));
        lock (gate) {
            running = interpreter;
        }

        Signals.Listen(interpreter);

        var result = interpreter.End(interpreter.AwaitTasks(RunArguments(interpreter)));

        Signals.Listen(null);
        output.RestoreTerminal();

        lock (gate) {
            running = null;
            watched = interpreter.Loaded.Append(file).Distinct(comparer).ToDictionary(path => path, path => watched.TryGetValue(path, out var stamp) ? stamp : Stamp(path), comparer);
        }

        if (result is Error { Code: Errors.UserInterrupt } && interpreter.Signalled > 0) {
            interpreter.CloseFiles();
            output.EndLastLine();
            output.Flush();

            return Signals.Stop(interpreter.Signalled);
        }

        if (result is not Error { Code: Errors.UserInterrupt }) {
            Exit(result, output, unjoined: false, signalled: 0);
        }

        interpreter.CloseFiles();
        output.Flush();

        changed.WaitOne();

        while (changed.WaitOne(250)) { }

        output.Clear();
    }

    static (DateTime, long) Stamp(string path) =>
        new FileInfo(path) is { Exists: true } info ? (info.LastWriteTimeUtc, info.Length) : default;
}

static int RunRepl(Interpreter interpreter, Output output, ITerminal? terminal) {
    terminal?.Write("\e[H\e[2J\e[3J");

    return Leave(interpreter, interpreter.RunPrompt(), output);
}

static int Debug(string[] arguments, Output output, Input input) {
    var interpreter = new Interpreter(output, input, ["ians-forth", .. arguments], ConsoleTerminal.TryCreate(), message => ReportError(output, message, margin: output.Margin)) { Debugging = true };

    Signals.Install(prompt: false);
    Signals.Listen(interpreter);

    var result = RunArguments(interpreter);

    if (result is Error { Code: not Errors.Quit, Misuse: null } error && !(error.Code == Errors.UserInterrupt && interpreter.Signalled > 0)) {
        output.RestoreTerminal();

        if (error.Code != Errors.Abort) {
            ReportError(output, Describe(error));
        }

        Signals.Prompt = true;

        var left = interpreter.Debug("Stopped where the program failed, with its stacks as they were. Other tasks wait while you're here, and leaving ends the program.");
        var ended = interpreter.End(interpreter.AwaitTasks(left is Bye ? left : error));

        interpreter.CloseFiles();

        if (ended is Bye) {
            return Stopped(interpreter, Exit(ended, output, interpreter.Unjoined > 0, signalled: 0));
        }

        output.RestoreTerminal();
        output.EndLastLine();
        return 1;
    }

    var status = Exit(interpreter.End(interpreter.AwaitTasks(result)), output, interpreter.Unjoined > 0, interpreter.Signalled);

    interpreter.CloseFiles();
    return status;
}

static int Profile(string[] arguments, Output output, Input input) {
    var interpreter = new Interpreter(output, input, ["ians-forth", .. arguments], ConsoleTerminal.TryCreate(), message => ReportError(output, message, margin: output.Margin));

    interpreter.Profile();

    Signals.Install(prompt: false);
    Signals.Listen(interpreter);

    var status = Exit(interpreter.End(interpreter.AwaitTasks(RunArguments(interpreter))), output, interpreter.Unjoined > 0, interpreter.Signalled);

    interpreter.CloseFiles();
    output.Flush();

    foreach (var line in interpreter.Profiled()) {
        Console.Error.WriteLine(line);
    }

    return status;
}

static int Leave(Interpreter interpreter, Result result, Output output) {
    switch (interpreter.End(result)) {
        case Error { Code: Errors.ClosedOutput } when output.Closed:
            return Signals.Lost();

        case Error error:
            ReportError(output, Describe(error));
            return 1;

        case Bye { Status: var status }:
            return Stopped(interpreter, status);

        default:
            return 0;
    }
}

static int Stopped(Interpreter interpreter, int status) =>
    interpreter.Signalled > 0 && status == 128 + interpreter.Signalled ? Signals.Stop(interpreter.Signalled) : status;
