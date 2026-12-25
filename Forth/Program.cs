using Forth;
using static Forth.Interpreter;

WorkingFolder.Remember();

var standard = Console.IsOutputRedirected ? new StandardOutputStream() : null;

using var writer = standard is not null
    ? new StreamWriter(standard, Console.OutputEncoding, bufferSize: 16384)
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

    program.FlushFiles();
    return Ended(exit, output);
}

switch (args) {
    case ["--help", var name] when Words.TryGetBuiltIn(name, out var word, out _):
        output.WriteWrapped(word.Help);
        return 0;

    case ["--help", var name] when FirstParty.TryGetWord(name, out var word, out var package):
        output.WriteWrapped(FirstParty.Help(word, package));
        return 0;

    case ["--help", var name]:
        ReportError(output, Errors.Unknown(name).Message);
        return 1;

    case ["--help", ..]:
        output.WriteLine("""
            Usage:
              ians-forth                          Start a prompt
              ians-forth FILE...                  Run programs
              ians-forth FILE ARG...              Run a program that reads its arguments with NEXT-ARG
              ians-forth -e CODE                  Run code, before, between or after files
              ians-forth -n CODE                  Run code on each line of standard input
              ians-forth --debug FILE ARG...      Run a program, and stop at a prompt where it fails
              ians-forth --profile FILE ARG...    Run a program, and then show how long each of its words took
              ians-forth --watch FILE ARG...      Run a program again whenever it changes
              ians-forth --test FILE...           Run files of tests and count how many passed
              ians-forth --test --cover FILE...   Run tests and list the definitions that they didn't run
              ians-forth --build FILE -o OUT      Make OUT, a program that runs FILE
              ians-forth --build                  Make the program that project.fth names
              ians-forth --build --embed PATTERN  With either of those, put the files that match PATTERN inside too
              ians-forth --get                    Get the packages that project.fth names
              ians-forth --get --check            Check packages against project.lock, without git or the network
              ians-forth --get NAME URL TAG       Get a package, for this project or for scripts outside one
              ians-forth --check FILE...          Report unknown words, unclosed structures and warnings, without running anything
              ians-forth --format FILE...         Lay out files and folders of Forth by Ian's Forth's conventions, changing only spaces and blank lines
              ians-forth --format                 Lay out every Forth file in the folder that project.fth is in
              ians-forth --format --check         With either of those, report what would change, without changing anything
              ians-forth --lsp                    Run a language server for editors, over standard input and output
              ians-forth --help WORD              Explain a word
              ians-forth --version                Print Ian's Forth's version
            """
        );
        return 0;

    case ["--version"]:
        output.WriteLine(Release.Current is { } release ? $"Ian's Forth {release}" : "Ian's Forth, built without a version");
        return 0;

    case ["--build", ..]:
        return Build(args[1..], output);

    case ["--get"]:
        return Get(null, output);

    case ["--get", "--check"]:
        return Check(output);

    case ["--get", var name, var url, var tag]:
        return Get(new Dependency(name, url, tag), output);

    case ["--get", ..]:
        ReportError(output, "Usage: ians-forth --get, ians-forth --get --check, or ians-forth --get NAME URL TAG");
        return 1;

    case ["--lsp"]:
        return LanguageServer.Serve();

    case ["--check", ..]:
        return LanguageServer.Check(args[1..]);

    case ["--format", ..]:
        return FormatCommand.Run(args[1..]);

    case ["--debug", _, ..]:
        return Ended(Debug(args[1..], output, input), output);

    case ["--debug"]:
        ReportError(output, "Usage: ians-forth --debug FILE ARG...");
        return 1;

    case ["--profile", _, ..]:
        return Ended(Profile(args[1..], output, input), output);

    case ["--profile"]:
        ReportError(output, "Usage: ians-forth --profile FILE ARG...");
        return 1;

    case ["--watch", _, ..]:
        return Ended(Watch(args[1..], output, input), output);
    
    case ["--watch"]:
        ReportError(output, "Usage: ians-forth --watch FILE ARG...");
        return 1;
    
    case ["--test", "--cover", _, ..]:
        return Ended(Test(args[2..], cover: true, output, input), output);
    
    case ["--test", _, ..] when args[1] != "--cover":
        return Ended(Test(args[1..], cover: false, output, input), output);

    case ["--test", ..]:
        ReportError(output, "Usage: ians-forth --test FILE..., or ians-forth --test --cover FILE...");
        return 1;
}

var terminal = ConsoleTerminal.TryCreate();
var interpreter = new Interpreter(output, input, ["ians-forth", .. args], terminal, message => ReportError(output, message, margin: output.Margin));

Signals.Install(prompt: args.Length == 0);
Signals.Listen(interpreter);

var status = args.Length > 0 ? Exit(interpreter.End(interpreter.AwaitTasks(RunArguments(interpreter))), output, interpreter.Unjoined > 0, interpreter.Signalled) : RunRepl(interpreter, output, terminal);

interpreter.FlushFiles();
return Ended(status, output);

static Result RunArguments(Interpreter interpreter) {
    while (interpreter.NextArgument() is string argument) {
        var result = argument switch {
            "-e" or "-n" when interpreter.NextArgument() is string code => argument == "-e" ? interpreter.Evaluate(code) : interpreter.EachLine(code),
            "-e" or "-n" => Errors.Argument($"Missing code after {argument}."),
            _ => interpreter.Include(argument),
        };

        if (result is not Ok) {
            return result;
        }
    }

    return Result.Ok;
}

static int Exit(Result result, Output output, bool unjoined, int signalled) {
    output.RestoreTerminal();

    switch (result) {
        case Error { Code: Errors.UserInterrupt } when signalled > 0:
            output.EndLine();
            return Signals.Stop(signalled);

        case Error { Code: Errors.ClosedOutput } when output.Closed:
            return Signals.Lost();

        case Error { Code: Errors.Quit } or Ok or Bye { Given: false }:
            output.EndLine();
            return unjoined ? 1 : 0;

        case Bye { Status: var status }:
            output.EndLine();
            return status;

        case Error { Code: Errors.Abort }:
            output.EndLine();
            return 1;

        case Error error:
            ReportError(output, Describe(error));
            return 1;
    }

    return 0;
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
        
        patterns.InsertRange(0, described.Embeds);
    }
    else {
        ReportError(output, "Usage: ians-forth --build FILE -o OUT, or ians-forth --build in a project, with --embed PATTERN for each pattern of files to embed");
        return 1;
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
        var packages = home is null ? [] : Packages.Verify(home, user, problems, _ => { });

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

    Packages.Verify(folder, project is null, problems, output.WriteLine);

    foreach (var problem in problems) {
        ReportError(output, problem);
    }

    return problems.Count == 0 ? 0 : 1;
}

static int Test(string[] files, bool cover, Output output, Input input) {
    var passed = 0L;
    var failed = 0L;
    List<Covered> covered = [];
    List<string> leaks = [];
    var places = new Dictionary<string, int>();

    Signals.Install(prompt: false);

    foreach (var file in files) {
        var interpreter = new Interpreter(output, input, ["ians-forth", file], ConsoleTerminal.TryCreate(), message => ReportError(output, message));

        if (cover) {
            interpreter.Cover();
        }

        interpreter.Track();

        Signals.Listen(interpreter);

        var result = interpreter.End(interpreter.AwaitTasks(interpreter.Include(file)));

        Signals.Listen(null);
        output.RestoreTerminal();
        interpreter.FlushFiles();

        if (result is Error { Code: Errors.UserInterrupt } && interpreter.Signalled > 0) {
            output.EndLine();
            return Signals.Stop(interpreter.Signalled);
        }

        if (result is Error { Code: Errors.ClosedOutput } && output.Closed) {
            return Signals.Lost();
        }

        var (run, failures) = interpreter.Tests;
        passed += run - failures;
        failed += failures;

        switch (result) {
            case Bye { Status: not 0 and var status }:
                ReportError(output, $"{file}: Exit status {status}.");
                failed++;
                break;

            case Error { Code: not Errors.Quit } error:
                if (error.Text.Length > 0) {
                    ReportError(output, Describe(error));
                }

                failed++;
                break;

            case var _ when interpreter.Unjoined > 0:
                ReportError(output, $"{file}: A task failed, and nothing joined it.");
                failed++;
                break;
        }

        leaks.AddRange(interpreter.Leaked(file));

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
            interpreter.FlushFiles();
            output.EndLine();
            output.Flush();

            return Signals.Stop(interpreter.Signalled);
        }

        if (result is not Error { Code: Errors.UserInterrupt }) {
            Exit(result, output, unjoined: false, signalled: 0);
        }

        interpreter.FlushFiles();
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

    if (result is Error { Code: not Errors.Quit } error && !(error.Code == Errors.UserInterrupt && interpreter.Signalled > 0)) {
        output.RestoreTerminal();

        if (error.Code != Errors.Abort) {
            ReportError(output, Describe(error));
        }

        Signals.Prompt = true;

        var left = interpreter.Debug("Stopped where the program failed, with its stacks as they were. Other tasks wait while you're here, and leaving ends the program.");
        var ended = interpreter.End(interpreter.AwaitTasks(left is Bye ? left : error));

        interpreter.FlushFiles();

        if (ended is Bye) {
            return Stopped(interpreter, Exit(ended, output, interpreter.Unjoined > 0, signalled: 0));
        }

        output.RestoreTerminal();
        output.EndLine();
        return 1;
    }

    var status = Exit(interpreter.End(interpreter.AwaitTasks(result)), output, interpreter.Unjoined > 0, interpreter.Signalled);

    interpreter.FlushFiles();
    return status;
}

static int Profile(string[] arguments, Output output, Input input) {
    var interpreter = new Interpreter(output, input, ["ians-forth", .. arguments], ConsoleTerminal.TryCreate(), message => ReportError(output, message, margin: output.Margin));

    interpreter.Profile();

    Signals.Install(prompt: false);
    Signals.Listen(interpreter);

    var status = Exit(interpreter.End(interpreter.AwaitTasks(RunArguments(interpreter))), output, interpreter.Unjoined > 0, interpreter.Signalled);

    interpreter.FlushFiles();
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
