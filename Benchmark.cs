#:property PublishAot=false

using System.Diagnostics;
using System.Formats.Tar;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

Directory.SetCurrentDirectory((string)AppContext.GetData("EntryPointFileDirectoryPath")!);

var runs = 10;
var quick = false;
long? fixedSize = null;
string? against = null;
List<string> names = [];

for (var i = 0; i < args.Length; i++) {
    switch (args[i]) {
        case "--runs" when i + 1 < args.Length && int.TryParse(args[i + 1], out var count) && count > 0:
            runs = count;
            i++;
            break;

        case "--size" when i + 1 < args.Length && long.TryParse(args[i + 1], out var size) && size > 0:
            fixedSize = size;
            i++;
            break;

        case "--against" when i + 1 < args.Length:
            against = args[++i];
            break;

        case "--quick":
            quick = true;
            break;

        case ['-', ..]:
            Console.Error.WriteLine("Usage: dotnet run Benchmark.cs -- [NAME...] [--against COMMIT] [--runs N] [--size N] [--quick]");
            return 1;

        default:
            names.Add(args[i]);
            break;
    }
}

var longRun = TimeSpan.FromSeconds(10).TotalMilliseconds;
var temporary = Directory.CreateTempSubdirectory("ians-forth-benchmarks-");
var work = Directory.CreateDirectory(Path.Combine(temporary.FullName, "work")).FullName;
var dictionaries = new Dictionary<string, string>();
var forths = new List<Forth>();

Console.CancelKeyPress += (_, _) => Clean(temporary);

try {
    var programs = Benchmark.ReadAll("Benchmarks");
    var rows = Rows(programs).Where(row => names.Count == 0 || names.Exists(name => row.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))).ToList();

    if (rows.Count == 0) {
        Console.Error.WriteLine($"No benchmark is named {string.Join(" or ", names)}.");
        return 1;
    }

    var platform = $"{(OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux")}-{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}";
    var binary = OperatingSystem.IsWindows() ? "ians-forth.exe" : "ians-forth";
    var notes = new List<string>();
    var warnings = new List<string>();

    Console.Error.WriteLine("Building the working tree");
    var tree = Publish(Environment.CurrentDirectory, "tree");
    var current = new Suite(work, tree, programs);

    if (against is null) {
        forths.Add(new("ians-forth", tree, Kind.Ians, current));
    }
    else {
        var commit = Capture("git", "rev-parse", "--verify", "--quiet", $"{against}^{{commit}}");

        if (commit is null) {
            Console.Error.WriteLine($"{against} isn't a commit.");
            return 1;
        }

        Console.Error.WriteLine($"Building {against}");
        var source = Extract(commit, "other");
        var other = Publish(source, "other");
        var earlier = new Suite(Directory.CreateDirectory(Path.Combine(temporary.FullName, "work-other")).FullName, other, Benchmark.ReadAll(Path.Combine(source, "Benchmarks")));

        Console.Error.WriteLine($"Building {against} with a layout change");
        var layout = Extract(commit, "layout");
        File.WriteAllText(Path.Combine(layout, "Forth/LayoutControl.cs"), """
            namespace Forth;

            static class LayoutControl {
                [System.Runtime.CompilerServices.ModuleInitializer]
                internal static void Shift() =>
                    Environment.GetEnvironmentVariable("IANS_FORTH_LAYOUT_CONTROL");
            }
            """
        );

        forths.Add(new("working tree", tree, Kind.Ians, current));
        forths.Add(new(against, other, Kind.Ians, earlier));
        forths.Add(new($"{against} + layout", Publish(layout, "layout"), Kind.Ians, earlier));
        notes.Add($"Against: {against} ({commit[..7]}), and {against} + layout, which is {against} with one harmless change that moves its code, a module initializer that reads an environment variable");
        notes.Add($"{against} runs the benchmarks as they were at {against}, and a benchmark that {against} doesn't have is new");
    }

    if (against is null && Find("gforth-fast") is { } gforth) {
        var (_, output, errors, _) = Execute(new(gforth, ["--version"]), work);

        forths.Add(new("gforth-fast", gforth, Kind.Gforth, current));
        notes.Add($"Gforth: {Message(output, errors)}, at {gforth}");
    }

    if (against is null && Find("pforth") is { } pforth) {
        forths.Add(new("pforth", pforth, Kind.Pforth, current));
        notes.Add($"pForth: {pforth}");
    }

    if (against is null && forths.Count == 1) {
        notes.Add("Gforth and pForth: neither gforth-fast nor pforth is on PATH");
    }

    var empty = Path.Combine(work, "empty.fth");

    File.WriteAllText(empty, "");

    foreach (var forth in forths.Where(forth => forth.Kind == Kind.Ians)) {
        Execute(new(forth.Path, ["--build", empty, "-o", Built(forth)]), work);
    }

    int? core = null;
    var memory = OperatingSystem.IsLinux() && File.Exists("/usr/bin/time");

    if (OperatingSystem.IsLinux() && Find("taskset") is not null) {
        core = FastestCore();
        notes.Add($"Pinned to core {core} with taskset");

        if (Read($"/sys/devices/system/cpu/cpu{core}/cpufreq/energy_performance_preference") is { } preference && preference != "performance") {
            warnings.Add($"The energy preference of core {core} is {preference}, not performance, so timings can swing by 30% or more");
        }

        if (OnBattery()) {
            warnings.Add("The computer is on battery, so timings can swing by 30% or more");
        }
    }
    else {
        warnings.Add("Not pinned to a core, since there's no taskset");
    }

    if (!memory) {
        warnings.Add("No peak memory, since there's no GNU time at /usr/bin/time");
    }

    Console.WriteLine($"- Date: {DateTime.Now:yyyy-MM-dd HH:mm}");
    Console.WriteLine($"- Machine: {Machine()}");
    Console.WriteLine($"- System: {OperatingSystemName()}");
    Console.WriteLine($"- .NET SDK: {Capture("dotnet", "--version")}");
    Console.WriteLine($"- Build: Release, Native AOT, {platform}, {new FileInfo(tree).Length:N0} bytes");
    Console.WriteLine($"- Commit: {Capture("git", "rev-parse", "--short", "HEAD")}{(string.IsNullOrEmpty(Capture("git", "status", "--porcelain")) ? "" : ", with uncommitted changes")}");

    foreach (var note in notes) {
        Console.WriteLine($"- {note}");
    }

    foreach (var warning in warnings) {
        Console.WriteLine($"- Warning: {warning}");
        Console.Error.WriteLine($"Warning: {warning}");
    }

    Console.WriteLine($"- Times: the best and the median of {runs} {(runs == 1 ? "run" : "runs")}, in milliseconds, except that a run over {longRun / 1000:N0} seconds isn't repeated and has no median{(memory ? "; peak: the most resident memory of one more run, in MB" : "")}");
    Console.WriteLine();

    List<string> headings = ["Benchmark", "Size"];

    foreach (var forth in forths) {
        headings.AddRange([$"{forth.Name} best", "median", "peak MB"]);
    }

    if (against is not null) {
        headings.AddRange(["change", "layout"]);
    }

    var widths = headings
        .Select((heading, index) => index switch {
            0 => Math.Max(heading.Length, rows.Max(row => row.Name.Length)),
            1 => Math.Max(heading.Length, rows.Max(row => row.Size?.ToString("N0").Length ?? 0)),
            _ => Math.Max(heading.Length, 8),
        })
        .ToArray();

    Console.WriteLine(Line(headings));
    Console.WriteLine(Line(widths.Select((width, index) => index == 0 ? new string('-', width) : new string('-', width - 1) + ":")));

    var failures = new List<string>();

    foreach (var row in rows) {
        var label = row.Size is { } shown ? $"{row.Name} {shown:N0}" : row.Name;
        var results = forths.Select(forth => new Result(row.Command(forth), forth.Suite.Folder)).ToList();

        Console.Error.WriteLine($"Running {label}");

        foreach (var suite in forths.Select(forth => forth.Suite).Distinct()) {
            if (suite.Programs.GetValueOrDefault(row.Name) is not { HasSetup: true } setup) {
                continue;
            }

            var (status, output, errors, _) = Execute(new(suite.Setup, [setup.Source, "-e", $"{row.Size} SETUP"]), suite.Folder);

            if (status != 0) {
                foreach (var (_, result) in forths.Zip(results).Where(pair => pair.First.Suite == suite)) {
                    result.Failure = $"SETUP: {Message(output, errors)}";
                }
            }
        }

        foreach (var result in results.Where(result => result.Command is not null && result.Failure is null)) {
            var peak = Path.Combine(temporary.FullName, "peak.txt");
            var command = memory ? new Command("/usr/bin/time", ["-f", "%M", "-o", peak, result.Command!.Program, .. result.Command.Arguments], result.Command.Input) : result.Command!;
            var (status, output, errors, milliseconds) = Execute(Pinned(command, core), result.Folder);

            if (status != 0) {
                result.Failure = Message(output, errors);
                continue;
            }

            if (memory && long.TryParse(File.ReadAllLines(peak).LastOrDefault(), out var kilobytes)) {
                result.Peak = kilobytes / 1024.0;
            }

            if (milliseconds > longRun) {
                result.Times.Add(milliseconds);
                result.Once = true;
            }
        }

        for (var run = 0; run < runs; run++) {
            foreach (var result in results.Where(result => result.Command is not null && result.Failure is null && !result.Once)) {
                var (status, output, errors, milliseconds) = Execute(Pinned(result.Command!, core), result.Folder);

                if (status != 0) {
                    result.Failure = Message(output, errors);
                }
                else {
                    result.Times.Add(milliseconds);
                }
            }
        }

        List<string> cells = [row.Name, row.Size?.ToString("N0") ?? ""];

        foreach (var (forth, result) in forths.Zip(results)) {
            if (result.Failure is { } failure) {
                cells.AddRange(["failed", "", ""]);
                failures.Add($"{label} on {forth.Name}: {failure}");
            }
            else if (row.Size is not null && !forth.Suite.Programs.ContainsKey(row.Name)) {
                cells.AddRange(["new", "", ""]);
            }
            else if (result.Times.Count == 0) {
                cells.AddRange(["", "", ""]);
            }
            else {
                cells.AddRange([Time(result.Times.Min()), result.Once ? "" : Time(Median(result.Times)), result.Peak is { } peak ? Number(peak) : ""]);
            }
        }

        if (against is not null) {
            cells.Add(Change(results[0], results[1]));
            cells.Add(Change(results[2], results[1]));
        }

        Console.WriteLine(Line(cells));
    }

    if (failures.Count > 0) {
        Console.WriteLine();

        foreach (var failure in failures) {
            Console.WriteLine($"- Failed: {failure}");
        }
    }

    return failures.Count > 0 ? 1 : 0;

    string Line(IEnumerable<string> cells) =>
        $"| {string.Join(" | ", cells.Select((cell, index) => index == 0 ? cell.PadRight(widths[index]) : cell.PadLeft(widths[index])))} |";

    string Publish(string source, string name) {
        var output = Path.Combine(temporary.FullName, "builds", name);
        var (status, printed, errors, _) = Execute(new("dotnet", ["publish", Path.Combine(source, "Forth/Forth.csproj"), "-c", "Release", "-r", platform, "-o", output]), source);

        if (status != 0) {
            throw new InvalidOperationException($"The build of {name} failed:\n{printed}{errors}");
        }

        return Path.Combine(output, binary);
    }
}
catch (InvalidOperationException exception) {
    Console.Error.WriteLine(exception.Message);
    return 1;
}
finally {
    Clean(temporary);
}

string Extract(string commit, string name) {
    var folder = Directory.CreateDirectory(Path.Combine(temporary.FullName, "sources", name)).FullName;

    using var git = Process.Start(new ProcessStartInfo("git", ["archive", "--format=tar", commit]) { RedirectStandardOutput = true })!;

    TarFile.ExtractToDirectory(git.StandardOutput.BaseStream, folder, overwriteFiles: false);
    git.WaitForExit();

    return folder;
}

string Built(Forth forth) =>
    Path.Combine(work, $"built-{forths.IndexOf(forth)}");

string Dictionary(Forth pforth, string code) {
    if (!dictionaries.TryGetValue(code, out var path)) {
        path = Path.Combine(temporary.FullName, $"pforth-{dictionaries.Count}.dic");
        Execute(new(pforth.Path, ["-q"], $"{code}\nc\" {path}\" SAVE-FORTH\nBYE\n"), work);
        dictionaries[code] = path;
    }

    return path;
}

string Driver(Benchmark program, long size) {
    var path = Path.Combine(work, $"pforth-{program.Name}-{size}.fth");
    File.WriteAllText(path, $"S\" {program.Source}\" INCLUDED\n{size} BENCHMARK\n");
    return path;
}

IEnumerable<Row> Rows(Dictionary<string, Benchmark> programs) {
    yield return new("startup prompt", null, forth => forth.Kind switch {
        Kind.Ians => new(forth.Path, [], "BYE\n"),
        Kind.Gforth => new(forth.Path, [], "bye\n"),
        Kind.Pforth => new(forth.Path, ["-q"], "bye\n"),
        _ => null,
    });

    yield return new("startup -e", null, forth => forth.Kind switch {
        Kind.Ians => new(forth.Path, ["-e", "BYE"]),
        Kind.Gforth => new(forth.Path, ["-e", "bye"]),
        _ => null,
    });

    yield return new("startup built", null, forth => forth.Kind switch {
        Kind.Ians => new(Built(forth), []),
        _ => null,
    });

    foreach (var program in programs.Values) {
        long[] sizes = fixedSize is { } given ? [given] : quick ? [program.Sizes.Min()] : program.Sizes;

        foreach (var size in sizes) {
            yield return new(program.Name, size, forth => forth.Kind switch {
                Kind.Ians => forth.Suite.Programs.GetValueOrDefault(program.Name) is { } own ? new(forth.Path, [own.Source, "-e", $"{size} BENCHMARK"]) : null,
                Kind.Gforth when program.Forths.Contains("gforth-fast") => new(forth.Path, program.GforthDictionary is { } room
                    ? ["-m", room, program.Source, "-e", $"{size} BENCHMARK bye"]
                    : [program.Source, "-e", $"{size} BENCHMARK bye"]),
                Kind.Pforth when program.Forths.Contains("pforth") => new(forth.Path, program.PforthDictionary is { } code
                    ? ["-q", $"-d{Dictionary(forth, code)}", Driver(program, size)]
                    : ["-q", Driver(program, size)]),
                _ => null,
            });
        }
    }
}

static void Clean(DirectoryInfo folder) {
    try {
        folder.Delete(recursive: true);
    }
    catch (IOException) {
    }
}

static Run Execute(Command command, string folder) {
    var start = new ProcessStartInfo(command.Program, command.Arguments) {
        WorkingDirectory = folder,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
    };
    var watch = Stopwatch.StartNew();

    using var process = Process.Start(start)!;
    var output = process.StandardOutput.ReadToEndAsync();
    var errors = process.StandardError.ReadToEndAsync();

    process.StandardInput.Write(command.Input);
    process.StandardInput.Close();
    process.WaitForExit();
    watch.Stop();

    return new(process.ExitCode, output.Result, errors.Result, watch.Elapsed.TotalMilliseconds);
}

static Command Pinned(Command command, int? core) =>
    core is null ? command : new("taskset", ["-c", core.Value.ToString(CultureInfo.InvariantCulture), command.Program, .. command.Arguments], command.Input);

static string? Capture(string program, params string[] arguments) {
    try {
        var (status, output, _, _) = Execute(new(program, arguments), Environment.CurrentDirectory);
        return status == 0 ? output.Trim() : null;
    }
    catch (System.ComponentModel.Win32Exception) {
        return null;
    }
}

static string? Find(string name) =>
    (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Select(folder => Path.Combine(folder, OperatingSystem.IsWindows() ? $"{name}.exe" : name))
        .FirstOrDefault(File.Exists);

static string? Read(string path) =>
    File.Exists(path) ? File.ReadAllText(path).Trim() : null;

static int FastestCore() {
    var cores = Directory.GetDirectories("/sys/devices/system/cpu", "cpu*")
        .Select(folder => (Name: Path.GetFileName(folder), Speed: Read(Path.Combine(folder, "cpufreq/cpuinfo_max_freq"))))
        .Where(core => core.Name[3..].All(char.IsDigit) && core.Speed is not null)
        .Select(core => (Number: int.Parse(core.Name[3..], CultureInfo.InvariantCulture), Speed: long.Parse(core.Speed!, CultureInfo.InvariantCulture)))
        .ToList();

    return cores.Count == 0 ? Environment.ProcessorCount - 1 : cores.OrderBy(core => core.Speed).ThenBy(core => core.Number).Last().Number;
}

static bool OnBattery() {
    var supplies = Directory.Exists("/sys/class/power_supply") ? Directory.GetDirectories("/sys/class/power_supply") : [];
    var batteries = supplies.Where(supply => Read(Path.Combine(supply, "type")) == "Battery").ToList();

    return batteries.Count > 0 && !supplies.Except(batteries).Any(supply => Read(Path.Combine(supply, "online")) == "1");
}

static string Machine() {
    var model = OperatingSystem.IsLinux() && Read("/proc/cpuinfo") is { } info && Regex.Match(info, @"^model name\s*:\s*(.+)$", RegexOptions.Multiline) is { Success: true } match
        ? match.Groups[1].Value.Trim()
        : RuntimeInformation.OSArchitecture.ToString();

    return $"{model}, {Environment.ProcessorCount} logical cores";
}

static string OperatingSystemName() =>
    OperatingSystem.IsLinux() && Read("/proc/sys/kernel/osrelease") is { } kernel
        ? $"{RuntimeInformation.OSDescription}, Linux {kernel}"
        : RuntimeInformation.OSDescription;

static string Message(string output, string errors) =>
    (errors + output).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "No message";

static double Median(List<double> times) {
    var sorted = times.Order().ToList();
    return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
}

static string Number(double value) =>
    value.ToString("N1", CultureInfo.InvariantCulture);

static string Time(double milliseconds) =>
    milliseconds.ToString(milliseconds < 10 ? "N2" : "N1", CultureInfo.InvariantCulture);

static string Change(Result result, Result baseline) =>
    result.Times.Count == 0 || baseline.Times.Count == 0
        ? ""
        : ((result.Times.Min() - baseline.Times.Min()) / baseline.Times.Min()).ToString("+0.0%;-0.0%;0.0%", CultureInfo.InvariantCulture);

enum Kind { Ians, Gforth, Pforth }

record Suite(string Folder, string Setup, Dictionary<string, Benchmark> Programs);

record Forth(string Name, string Path, Kind Kind, Suite Suite);

record Command(string Program, IEnumerable<string> Arguments, string Input = "");

record Run(int Status, string Output, string Errors, double Milliseconds);

record Row(string Name, long? Size, Func<Forth, Command?> Command);

record Benchmark(string Name, string Source, long[] Sizes, string[] Forths, bool HasSetup, string? PforthDictionary, string? GforthDictionary) {
    public static Dictionary<string, Benchmark> ReadAll(string folder) =>
        Directory.Exists(folder) ? Directory.GetFiles(folder, "*.fth").Order().Select(Read).ToDictionary(program => program.Name) : [];

    public static Benchmark Read(string path) {
        var text = File.ReadAllText(path);
        var sizes = Regex.Match(text, @"^\\ Sizes:(.*)$", RegexOptions.Multiline).Groups[1].Value;
        var forths = Regex.Match(text, @"^\\ Forths:(.*)$", RegexOptions.Multiline) is { Success: true } line ? line.Groups[1].Value : "ians-forth";
        var dictionary = Regex.Match(text, @"^\\ pForth dictionary:(.*)$", RegexOptions.Multiline) is { Success: true } code ? code.Groups[1].Value.Trim() : null;
        var room = Regex.Match(text, @"^\\ Gforth dictionary:(.*)$", RegexOptions.Multiline) is { Success: true } size ? size.Groups[1].Value.Trim() : null;

        return new(
            Path.GetFileNameWithoutExtension(path),
            Path.GetFullPath(path),
            [.. sizes.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(size => long.Parse(size, CultureInfo.InvariantCulture))],
            forths.Split(' ', StringSplitOptions.RemoveEmptyEntries),
            Regex.IsMatch(text, @"^: SETUP\b", RegexOptions.Multiline),
            dictionary,
            room
        );
    }
}

class Result(Command? command, string folder) {
    public Command? Command { get; } = command;
    public string Folder { get; } = folder;
    public List<double> Times { get; } = [];
    public double? Peak { get; set; }
    public bool Once { get; set; }
    public string? Failure { get; set; }
}
