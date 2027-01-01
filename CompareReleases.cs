#:property PublishAot=false

using System.Diagnostics;
using System.Formats.Tar;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

const string Repository = "https://github.com/IanWold/Forth";
const string Usage = """
    Usage: dotnet run CompareReleases.cs -- OLD NEW [--release X.Y.Z] [--upgrading FILE]
           dotnet run CompareReleases.cs -- --inventory SOURCE
    OLD, NEW and SOURCE are each latest, a release such as 0.12.2, an ians-forth binary, or an inventory that --inventory wrote.
    """;

var caller = Environment.CurrentDirectory;

Directory.SetCurrentDirectory((string)AppContext.GetData("EntryPointFileDirectoryPath")!);

Release? release = null;
var upgrading = Path.GetFullPath("Docs/Upgrading.md");
var listing = false;
List<string> sources = [];

for (var i = 0; i < args.Length; i++) {
    switch (args[i]) {
        case "--release" when i + 1 < args.Length && Release.Parse(args[i + 1]) is { } named:
            release = named;
            i++;
            break;

        case "--upgrading" when i + 1 < args.Length:
            upgrading = Path.GetFullPath(args[++i], caller);
            break;

        case "--inventory":
            listing = true;
            break;

        case ['-', '-', ..]:
            Console.Error.WriteLine(Usage);
            return 2;

        default:
            sources.Add(args[i]);
            break;
    }
}

if (sources.Count != (listing ? 1 : 2)) {
    Console.Error.WriteLine(Usage);
    return 2;
}

var temporary = Directory.CreateTempSubdirectory("ians-forth-releases-");
var surveys = 0;

try {
    if (listing) {
        Console.Write(Load(sources[0]).Text());
        return 0;
    }

    var earlier = Load(sources[0]);
    var later = Load(sources[1]);
    var comparison = new Comparison(earlier, later, Guide.Read(upgrading), release);
    var report = comparison.Report();

    Console.Write(report);

    if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary) {
        File.AppendAllText(summary, report);
    }

    if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") {
        foreach (var failure in comparison.Failures) {
            Console.WriteLine($"::error title=Upgrading::{Escaped(failure)}");
        }

        foreach (var note in comparison.Notes) {
            Console.WriteLine($"::warning title=For a person to review::{Escaped(note)}");
        }
    }

    return comparison.Failures.Count == 0 ? 0 : 1;
}
catch (Problem problem) {
    Console.Error.WriteLine(problem.Message);
    return 2;
}
finally {
    try {
        temporary.Delete(recursive: true);
    }
    catch (IOException) {
    }
}

Inventory Load(string source) {
    var path = Path.GetFullPath(source, caller);

    if (source == "latest") {
        return Surveyed(Download(Latest()));
    }

    if (!File.Exists(path)) {
        return Release.Parse(source) is { } version
            ? Surveyed(Download(version.ToString()))
            : throw new Problem($"{source} isn't latest, a release such as 0.12.2, an ians-forth binary or an inventory.");
    }

    var start = new byte[Inventory.Heading.Length];

    using (var file = File.OpenRead(path)) {
        file.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
    }

    return Encoding.UTF8.GetString(start) == Inventory.Heading
        ? Inventory.Parse(File.ReadAllText(path), source)
        : Surveyed(path);
}

Inventory Surveyed(string binary) =>
    new Survey(binary, Path.Combine(temporary.FullName, $"survey-{surveys++}")).Read();

string Latest() {
    using var client = Client();
    using var response = Fetch(client, $"{Repository}/releases/latest");
    var address = response.RequestMessage?.RequestUri?.AbsolutePath ?? "";
    var tag = address[(address.LastIndexOf('/') + 1)..];

    return address.Contains("/releases/tag/", StringComparison.Ordinal) && Release.Parse(tag) is not null
        ? tag
        : throw new Problem($"{Repository}/releases/latest leads to {address}, not to a release.");
}

string Download(string version) {
    var platform = $"{(OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux")}-{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}";
    var archive = OperatingSystem.IsWindows() ? $"ians-forth-{platform}.zip" : $"ians-forth-{platform}.tar.gz";

    Console.Error.WriteLine($"Downloading Ian's Forth {version} for {platform}");

    using var client = Client();
    var bytes = Bytes(client, $"{Repository}/releases/download/{version}/{archive}");
    var sums = Encoding.UTF8.GetString(Bytes(client, $"{Repository}/releases/download/{version}/SHA256SUMS"));
    var expected = sums
        .Split('\n')
        .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .FirstOrDefault(parts => parts is [_, var name] && name.TrimStart('*') == archive)?[0]
        ?? throw new Problem($"The SHA256SUMS of {version} has no line for {archive}.");

    if (!Convert.ToHexStringLower(SHA256.HashData(bytes)).Equals(expected, StringComparison.OrdinalIgnoreCase)) {
        throw new Problem($"{archive} of {version} doesn't match its line in SHA256SUMS.");
    }

    var folder = Directory.CreateDirectory(Path.Combine(temporary.FullName, version)).FullName;

    using (var stream = new MemoryStream(bytes)) {
        if (OperatingSystem.IsWindows()) {
            ZipFile.ExtractToDirectory(stream, folder);
        }
        else {
            using var unzipped = new GZipStream(stream, CompressionMode.Decompress);

            TarFile.ExtractToDirectory(unzipped, folder, overwriteFiles: false);
        }
    }

    var binary = Path.Combine(folder, $"ians-forth-{platform}", OperatingSystem.IsWindows() ? "ians-forth.exe" : "ians-forth");

    if (!File.Exists(binary)) {
        throw new Problem($"{archive} of {version} has no {Path.GetFileName(binary)}.");
    }

    if (!OperatingSystem.IsWindows()) {
        File.SetUnixFileMode(binary, File.GetUnixFileMode(binary) | UnixFileMode.UserExecute);
    }

    return binary;
}

static HttpClient Client() {
    var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };

    client.DefaultRequestHeaders.UserAgent.ParseAdd("ians-forth-compare-releases");
    return client;
}

static HttpResponseMessage Fetch(HttpClient client, string address) {
    for (var attempt = 1; ; attempt++) {
        try {
            var response = client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();

            if (response.IsSuccessStatusCode) {
                return response;
            }

            var status = $"{(int)response.StatusCode} {response.ReasonPhrase}";
            var missing = response.StatusCode == System.Net.HttpStatusCode.NotFound;

            response.Dispose();

            if (missing || attempt == 3) {
                throw new Problem($"{address} answered {status}.");
            }

            Console.Error.WriteLine($"{address} answered {status}, so trying again");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException) {
            if (attempt == 3) {
                throw new Problem($"{address}: {exception.Message}");
            }

            Console.Error.WriteLine($"{address}: {exception.Message}, so trying again");
        }

        Thread.Sleep(TimeSpan.FromSeconds(5 * attempt));
    }
}

static byte[] Bytes(HttpClient client, string address) {
    using var response = Fetch(client, address);

    return response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
}

static string Escaped(string text) =>
    text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");

class Problem(string message) : Exception(message);

readonly record struct Release(int Major, int Minor, int Patch, string Label) : IComparable<Release> {
    private static readonly Regex Written = new(@"^(?<major>0|[1-9]\d*)\.(?<minor>0|[1-9]\d*)\.(?<patch>0|[1-9]\d*)(?:-(?<label>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$");

    public static Release? Parse(string? text) =>
        text is not null && Written.Match(text) is { Success: true } match
            ? new(Number(match, "major"), Number(match, "minor"), Number(match, "patch"), match.Groups["label"].Value)
            : null;

    public bool MayBreak(Release earlier) =>
        Major > earlier.Major || Major == 0 && earlier.Major == 0 && Minor > earlier.Minor;

    public bool MayAdd(Release earlier) =>
        Major > earlier.Major || Major == earlier.Major && Minor > earlier.Minor;

    public string Breaking =>
        Major == 0 ? $"0.{Minor + 1}.0" : $"{Major + 1}.0.0";

    public string Adding =>
        $"{Major}.{Minor + 1}.0";

    public string Kind(Release earlier) =>
        Major > earlier.Major
            ? "a major release"
            : Minor > earlier.Minor
                ? "a minor release"
                : "a patch release";

    public int CompareTo(Release other) {
        var order = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));

        if (order != 0 || Label == other.Label) {
            return order;
        }

        if (Label.Length == 0 || other.Label.Length == 0) {
            return Label.Length == 0 ? 1 : -1;
        }

        var mine = Label.Split('.');
        var theirs = other.Label.Split('.');

        for (var i = 0; i < Math.Min(mine.Length, theirs.Length); i++) {
            var part = (long.TryParse(mine[i], out var a), long.TryParse(theirs[i], out var b)) switch {
                (true, true) => a.CompareTo(b),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(mine[i], theirs[i]),
            };

            if (part != 0) {
                return part;
            }
        }

        return mine.Length.CompareTo(theirs.Length);
    }

    public static bool operator <(Release left, Release right) => left.CompareTo(right) < 0;

    public static bool operator >(Release left, Release right) => left.CompareTo(right) > 0;

    public static bool operator <=(Release left, Release right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Release left, Release right) => left.CompareTo(right) >= 0;

    public override string ToString() =>
        Label.Length > 0 ? $"{Major}.{Minor}.{Patch}-{Label}" : $"{Major}.{Minor}.{Patch}";

    private static int Number(Match match, string name) =>
        int.Parse(match.Groups[name].Value, CultureInfo.InvariantCulture);
}

record Entry(string Kind, string Key, string Contract, string Facts, string Review, string Text) {
    public (string Kind, string Key) Id => (Kind, Key);

    public string Line => string.Join('\t', Kind, Key, Contract, Facts, Review, Text);

    public string Subject => Kind switch {
        "word" => Key[(Key.IndexOf(' ') + 1)..],
        "option" or "exit" => Key.Split(' ').FirstOrDefault(part => part.StartsWith('-')) ?? Key,
        "json" => Key[(Key.IndexOf(' ') + 1)..].Split('.')[^1].Replace("[]", ""),
        "mcp" => Key.Split(' ')[^1],
        _ => Key,
    };

    public string Described => Kind switch {
        "option" => Code(Key),
        "error" => $"Error {Code(Key)}, {Code(Text)}",
        "json" => $"{Code(Key[(Key.IndexOf(' ') + 1)..])} in {Document(Key)}",
        "mcp" => Key.Split(' ') switch {
            [var tool] => $"The MCP tool {Code(tool)}",
            [var tool, var side, var member] => $"{Code(tool)}'s {side} {Code(member)}",
            _ => Code(Key),
        },
        _ => Code(Subject),
    };

    public Dictionary<string, string> Known =>
        Facts
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(fact => fact.Split('=', 2))
            .Where(parts => parts.Length == 2)
            .ToDictionary(parts => parts[0], parts => parts[1]);

    public string Thrown =>
        Review.Split(' ').FirstOrDefault(part => part.StartsWith("throws=", StringComparison.Ordinal)) is { } codes
            ? codes["throws=".Length..]
            : "";

    public static string Clean(string text) =>
        text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

    public static string Code(string text) =>
        text.Contains('`') ? $"`` {text} ``" : $"`{text}`";

    public static string Document(string key) =>
        key.Split(' ')[0] is var command && command.StartsWith("--", StringComparison.Ordinal)
            ? $"{Code(command)}'s document"
            : "a program's document";
}

class Inventory {
    public const string Heading = "inventory 1 ";

    private static readonly Comparer<(string Kind, string Key)> Order = Comparer<(string Kind, string Key)>.Create((a, b) => {
        var kind = string.CompareOrdinal(a.Kind, b.Kind);
        var folded = string.CompareOrdinal(a.Key.ToUpperInvariant(), b.Key.ToUpperInvariant());

        return kind != 0
            ? kind
            : folded != 0 || a.Kind == "word"
                ? folded
                : string.CompareOrdinal(a.Key, b.Key);
    });

    public Inventory(Release? release, IEnumerable<Entry> entries) {
        Released = release;

        foreach (var entry in entries) {
            Entries.TryAdd(entry.Id, entry);
        }
    }

    public Release? Released { get; }

    public SortedDictionary<(string Kind, string Key), Entry> Entries { get; } = new(Order);

    public string Name => Released?.ToString() ?? "this build";

    public static Inventory Parse(string text, string source) {
        var lines = text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        var named = lines[0][Heading.Length..];
        var release = named == "unreleased"
            ? (Release?)null
            : Release.Parse(named) ?? throw new Problem($"{source} names {named}, which isn't a release.");
        var entries = lines.Skip(1).Select((line, index) => line.Split('\t') is [var kind, var key, var contract, var facts, var review, var said]
            ? new Entry(kind, key, contract, facts, review, said)
            : throw new Problem($"Line {index + 2} of {source} doesn't have the six parts of an entry."));

        return new(release, entries);
    }

    public string Text() {
        var text = new StringBuilder($"{Heading}{Released?.ToString() ?? "unreleased"}\n");

        foreach (var entry in Entries.Values) {
            text.Append(entry.Line).Append('\n');
        }

        return text.ToString();
    }
}

class Survey(string binary, string folder) {
    private static readonly Regex ThrownCode = new(@"(?<![\w-])-\d{1,4}\b");

    private static readonly (string Name, string Text)[] Samples = [
        ("program.fth", """
            : HALVE ( n -- n )  2 / ;
            : BROKEN ( n -- n )  0 / ;
            : OUTER ( n -- n )  BROKEN ;
            3 HALVE . CR
            5 OUTER .

            """),
        ("uses.fth", """
            REQUIRE turtle
            : SWAPPED ( a b c -- c a b )  -ROT ;
            : NOTES ( -- addr u )  S" notes.txt" SLURP-FILE ;

            """),
        ("checked.fth", """
            : TOTAL ( n n -- n )  AD-D ;
            : SHORT ( n -- n n )  DUP DUP ;

            """),
        ("doubling.fth", """
            : DOUBLE ( n -- n )  2* ;
            : SPARE ( -- )  ;

            """),
        ("tests.fth", """
            REQUIRE doubling.fth
            TESTING doubling
            : PAIR ( -- n1 n2 )  1 2 ;
            : ALWAYS ( n1 n2 -- flag )  2DROP -1 ;
            : NEVER ( n1 n2 -- flag )  2DROP 0 ;
            T{ 2 DOUBLE -> 4 }T
            T{ 2 DOUBLE -> 5 }T
            T{ 1E 2E F+ -> 4E }T
            10 ' PAIR ' ALWAYS FOR-ALL
            10 ' PAIR ' NEVER FOR-ALL

            """),
        ("threw.fth", """
            T{ 1 0 / -> 0 }T

            """),
        ("leak.fth", """
            T{ 100 ALLOCATE THROW DROP -> }T

            """),
        ("errors.fth", """
            : ERRORS ( -- )  1000 1 DO  I NEGATE DUP .  ERROR$ TYPE CR  LOOP ;
            ERRORS

            """),
    ];

    private static readonly string[][] Commands = [
        ["--version"],
        ["--help"],
        ["--help", "DUP"],
        ["--help", "ALLOCATE"],
        ["--help", "dupp"],
        ["--search", "read a line"],
        ["--words"],
        ["--words", "Stack"],
        ["--words", "net"],
        ["--portability", "uses.fth"],
        ["--check", "checked.fth"],
        ["-e", "1 2 + . CR"],
        ["program.fth"],
        ["--test", "tests.fth", "threw.fth"],
        ["--test", "--cover", "tests.fth"],
        ["--test", "leak.fth"],
        ["--frobnicate"],
    ];

    private static readonly string[] Conversation = [
        """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"compare-releases","version":"1"}}}""",
        """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
        """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""",
    ];

    public Inventory Read() {
        Directory.CreateDirectory(folder);

        foreach (var (name, text) in Samples) {
            File.WriteAllText(Path.Combine(folder, name), text);
        }

        Console.Error.WriteLine($"Reading {binary}");

        var version = Document("--version");
        var release = version.GetProperty("release") is { ValueKind: JsonValueKind.String } named
            ? Release.Parse(named.GetString())
            : null;
        List<Entry> entries = [];

        foreach (var set in version.GetProperty("sets").EnumerateArray()) {
            entries.AddRange(Document("--words", set.GetProperty("name").GetString()!).GetProperty("words").EnumerateArray().Select(Word));
        }

        foreach (var option in version.GetProperty("options").EnumerateArray()) {
            entries.Add(new("option", Entry.Clean(option.GetProperty("usage").GetString()!), "", "", "", Entry.Clean(option.GetProperty("does").GetString()!)));
        }

        entries.AddRange(Errors());
        entries.AddRange(Shapes());
        entries.AddRange(Tools());

        return new(release, entries);
    }

    private static Entry Word(JsonElement word) {
        var help = word.GetProperty("help").GetString()!;
        var package = Said(word, "package");
        var codes = Codes(help);
        List<string> facts = [$"place={(package is null ? word.GetProperty("layer").GetString() : $"package:{package}")}"];

        if (word.TryGetProperty("immediate", out var immediate) && immediate.ValueKind is JsonValueKind.True or JsonValueKind.False) {
            facts.Add($"immediate={Yes(immediate)}");
            facts.Add($"compile-only={Yes(word.GetProperty("compileOnly"))}");
            facts.Add($"waits={Yes(word.GetProperty("waits"))}");
            facts.Add($"lifetime={Lifetime(word.GetProperty("lifetime"))}");
        }

        return new(
            "word",
            $"{word.GetProperty("wordList").GetString()} {word.GetProperty("name").GetString()}",
            Entry.Clean(Said(word, "effect") ?? "-"),
            string.Join(' ', facts),
            codes.Count == 0 ? "" : $"throws={string.Join(',', codes)}",
            Entry.Clean(First(help))
        );
    }

    private IEnumerable<Entry> Errors() {
        foreach (var line in Run(["errors.fth"]).Output.Split('\n')) {
            if (line.TrimEnd('\r').Split(' ', 2) is [var code, var message] && code.StartsWith('-') && message != $"Uncaught exception {code}.") {
                yield return new("error", code, "", "", "", Entry.Clean(message));
            }
        }
    }

    private IEnumerable<Entry> Shapes() {
        var shapes = new Dictionary<string, SortedSet<string>>();

        foreach (var command in Commands) {
            var (status, output, _) = Run(["--json", .. command]);
            var name = command.FirstOrDefault(argument => argument.StartsWith("--", StringComparison.Ordinal)) ?? "FILE";

            yield return new("exit", string.Join(' ', command), status.ToString(CultureInfo.InvariantCulture), "", "", "");
            Walk(Parsed(output, command), name, "", shapes);
        }

        foreach (var (path, types) in shapes) {
            var known = types.Where(type => type != "null").ToList();

            yield return new("json", path, known.Count == 0 ? "null" : string.Join('|', known), "", "", "");
        }
    }

    private IEnumerable<Entry> Tools() {
        var output = Run(["--mcp"], string.Join('\n', Conversation) + "\n").Output;
        var tools = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => Parsed(line, ["--mcp"]))
            .FirstOrDefault(message => message.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number && id.GetInt32() == 2);

        if (tools.ValueKind != JsonValueKind.Object || !tools.TryGetProperty("result", out var result)) {
            throw new Problem($"{binary} --mcp didn't list its tools.");
        }

        foreach (var tool in result.GetProperty("tools").EnumerateArray()) {
            var name = tool.GetProperty("name").GetString()!;
            var input = tool.GetProperty("inputSchema");
            var required = input.TryGetProperty("required", out var listed)
                ? listed.EnumerateArray().Select(item => item.GetString()).ToHashSet()
                : [];

            yield return new("mcp", name, "", "", "", "");

            foreach (var property in input.GetProperty("properties").EnumerateObject()) {
                yield return new("mcp", $"{name} input {property.Name}", $"{Type(property.Value)}{(required.Contains(property.Name) ? " required" : "")}", "", "", "");
            }

            if (tool.TryGetProperty("outputSchema", out var schema) && schema.TryGetProperty("properties", out var members)) {
                foreach (var member in members.EnumerateObject()) {
                    yield return new("mcp", $"{name} output {member.Name}", Type(member.Value), "", "", "");
                }
            }
        }
    }

    private JsonElement Document(params string[] arguments) =>
        Parsed(Run(["--json", .. arguments]).Output, arguments);

    private JsonElement Parsed(string text, string[] arguments) {
        try {
            using var document = JsonDocument.Parse(text);

            return document.RootElement.Clone();
        }
        catch (JsonException) {
            throw new Problem($"{binary} --json {string.Join(' ', arguments)} didn't print a JSON document: {text.Split('\n')[0]}");
        }
    }

    private (int Status, string Output, string Errors) Run(string[] arguments, string input = "") {
        var start = new ProcessStartInfo(binary, arguments) {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        start.Environment["XDG_DATA_HOME"] = Path.Combine(folder, "home");
        start.Environment["NO_COLOR"] = "1";

        using var process = Process.Start(start) ?? throw new Problem($"{binary} didn't start.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();

        process.StandardInput.Write(input);
        process.StandardInput.Close();

        if (!process.WaitForExit(TimeSpan.FromMinutes(2))) {
            process.Kill(entireProcessTree: true);
            throw new Problem($"{binary} {string.Join(' ', arguments)} didn't finish within two minutes.");
        }

        return (process.ExitCode, output.Result, errors.Result);
    }

    private static void Walk(JsonElement element, string command, string path, Dictionary<string, SortedSet<string>> shapes) {
        if (path.Length > 0) {
            var key = $"{command} {path}";

            if (!shapes.TryGetValue(key, out var types)) {
                shapes[key] = types = new(StringComparer.Ordinal);
            }

            types.Add(element.ValueKind switch {
                JsonValueKind.Object => "object",
                JsonValueKind.Array => "array",
                JsonValueKind.String => "string",
                JsonValueKind.Number => "number",
                JsonValueKind.True or JsonValueKind.False => "boolean",
                _ => "null",
            });
        }

        if (element.ValueKind == JsonValueKind.Object) {
            foreach (var property in element.EnumerateObject()) {
                Walk(property.Value, command, path.Length == 0 ? property.Name : $"{path}.{property.Name}", shapes);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array) {
            foreach (var item in element.EnumerateArray()) {
                Walk(item, command, $"{path}[]", shapes);
            }
        }
    }

    private static List<int> Codes(string help) => [..
        help.Split('\n')
            .Where(line => line.Contains("throw", StringComparison.OrdinalIgnoreCase))
            .SelectMany(line => ThrownCode.Matches(line).Select(match => int.Parse(match.Value, CultureInfo.InvariantCulture)))
            .Distinct()
            .OrderByDescending(code => code)
    ];

    private static string First(string help) {
        var body = help.Split('\n', 2) is [_, var rest] ? rest : help;
        var about = body
            .Trim('\n')
            .Split("\n\n")
            .FirstOrDefault(block => block.Length > 0 && !block.StartsWith("    ", StringComparison.Ordinal) && !block.StartsWith("See also:", StringComparison.Ordinal));

        return about?.Split('\n')[0].Trim() ?? "";
    }

    private static string? Said(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string Yes(JsonElement flag) =>
        flag.ValueKind == JsonValueKind.True ? "yes" : "no";

    private static string Lifetime(JsonElement lifetime) =>
        lifetime.ValueKind != JsonValueKind.Object
            ? "none"
            : Said(lifetime, "release") is { } release
                ? $"{Said(lifetime, "kind")}:{release}"
                : Said(lifetime, "kind") ?? "none";

    private static string Type(JsonElement schema) =>
        !schema.TryGetProperty("type", out var type)
            ? "any"
            : type.ValueKind == JsonValueKind.Array
                ? string.Join('|', type.EnumerateArray().Select(item => item.GetString()).Order(StringComparer.Ordinal))
                : type.GetString() ?? "any";
}

class Guide(List<Guide.Section> sections) {
    public const string Next = "Upgrading to the next release";

    public record Section(string Title, Release? Release, List<(string Heading, string Text)> Parts);

    public static Guide Read(string path) {
        List<Section> sections = [];

        foreach (var line in (File.Exists(path) ? File.ReadAllText(path) : "").ReplaceLineEndings("\n").Split('\n')) {
            if (line.StartsWith("## ", StringComparison.Ordinal)) {
                var title = line[3..].Trim();
                var version = title.StartsWith("Upgrading to ", StringComparison.Ordinal)
                    ? Release.Parse(title["Upgrading to ".Length..])
                    : null;

                sections.Add(new(title, version, [(title, "")]));
            }
            else if (sections.Count > 0 && line.StartsWith("### ", StringComparison.Ordinal)) {
                sections[^1].Parts.Add((line[4..].Trim(), ""));
            }
            else if (sections.Count > 0) {
                var parts = sections[^1].Parts;

                parts[^1] = (parts[^1].Heading, $"{parts[^1].Text}{line}\n");
            }
        }

        return new(sections);
    }

    public List<Section> Pending(Release? earlier, Release? release) => [
        .. sections
            .Where(section => section.Release is { } version && earlier is { } since && version > since && (release is not { } until || version <= until))
            .OrderBy(section => section.Release),
        .. sections.Where(section => section.Title == Next),
    ];
}

class Comparison {
    private static readonly Regex Item = new(@"\(([^()]*)\)");
    private static readonly Regex Marked = new(@"^[A-Za-z]:$");

    private readonly Inventory earlier;
    private readonly Inventory later;
    private readonly List<Guide.Section> pending;
    private readonly Release? target;
    private readonly string? refusal;
    private readonly List<string> words = [];
    private readonly List<string> added = [];
    private readonly List<(string Subject, string Sentence)> removed = [];
    private readonly List<(string Subject, string Sentence)> changed = [];
    private readonly List<(string Kind, string Subject, string Before, string After)> recased = [];

    public Comparison(Inventory earlier, Inventory later, Guide guide, Release? release) {
        this.earlier = earlier;
        this.later = later;
        pending = guide.Pending(earlier.Released, release);
        target = release;

        foreach (var id in new SortedSet<(string Kind, string Key)>(earlier.Entries.Keys.Concat(later.Entries.Keys), earlier.Entries.Comparer)) {
            var before = earlier.Entries.GetValueOrDefault(id);
            var after = later.Entries.GetValueOrDefault(id);

            if (after is null && before!.Kind != "exit") {
                removed.Add((before.Subject, before.Described));
            }
            else if (before is null && after!.Kind != "exit") {
                if (after.Kind == "word") {
                    words.Add(Entry.Code(after.Subject));
                }
                else {
                    added.Add(after.Described);
                }
            }
            else if (before is not null && after is not null && before != after) {
                if (after.Kind == "word" && before.Key.Split(' ', 2) is [var list, var word] && after.Key.Split(' ', 2) is [var relisted, var renamed]) {
                    if (list != relisted) {
                        recased.Add(("word list", relisted, list, relisted));
                    }

                    if (word != renamed) {
                        recased.Add(("word", after.Key, word, renamed));
                    }
                }

                Differ(before, after);
            }
        }

        foreach (var kind in (string[])["word list", "word", "lifetime", "help", "description", "error message"]) {
            if (recased.Where(change => change.Kind == kind).DistinctBy(change => (change.Subject, change.Before)).ToList() is [var (_, subject, was, now), ..] changes) {
                var count = changes.Count;

                Review.Add(kind switch {
                    "lifetime" => $"{Counted(count, "lifetime", "lifetimes")} changed only in case, such as {Entry.Code(subject)}'s, which was {Entry.Code(was)} and is now {Entry.Code(now)}",
                    "help" => $"{Counted(count, "word's help", "words' help")} changed only in case, such as {Entry.Code(subject)}'s, which began \"{was}\" and now begins \"{now}\"",
                    "description" => $"{Counted(count, "option's description", "options' descriptions")} changed only in case, such as {subject}'s, which was \"{was}\" and is now \"{now}\"",
                    "error message" => $"{Counted(count, "error message", "error messages")} changed only in case, such as error {Entry.Code(subject)}, which said \"{was}\" and now says \"{now}\"",
                    _ => $"{Counted(count, kind, $"{kind}s")} changed only in case, such as {Entry.Code(was)}, which is now {Entry.Code(now)}",
                });
            }
        }

        foreach (var (subject, sentence) in removed) {
            if (Covered(subject) is null) {
                Failures.Add($"{Plain(sentence)} is gone, and Upgrading.md has no entry for it.");
            }
        }

        foreach (var (subject, sentence) in changed) {
            if (Covered(subject) is null) {
                Failures.Add($"{Plain(sentence)}, and Upgrading.md has no entry for it.");
            }
        }

        if (target is { } version && earlier.Released is { } since) {
            if (Breaks && !version.MayBreak(since)) {
                refusal = version.MayAdd(since)
                    ? $"{version} is {version.Kind(since)} after {since}, so it can't break programs. Call it {since.Breaking}."
                    : $"{version} is {version.Kind(since)} after {since}, so it can only fix things. Call it {since.Breaking}.";
            }
            else if (Adds && !version.MayAdd(since)) {
                refusal = $"{version} is {version.Kind(since)} after {since}, so it can only fix things. Call it {since.Adding}.";
            }
        }

        if (refusal is not null) {
            Failures.Add(refusal);
        }
    }

    public List<string> Review { get; } = [];

    public List<string> Failures { get; } = [];

    public IEnumerable<string> Notes => Review.Select(note => Plain(Ended(note)));

    private bool Breaks => removed.Count + changed.Count > 0;

    private bool Adds => words.Count + added.Count > 0;

    public string Report() {
        var text = new StringBuilder();

        text.Append($"## Changes since {earlier.Name}\n\nComparing {later.Name} with {earlier.Name}.\n");

        if (!Breaks && !Adds && Review.Count == 0) {
            text.Append("\nNothing that programs can see has changed.\n");
        }

        if (Adds) {
            text.Append("\n### Added\n\n");

            if (words.Count > 0) {
                text.Append($"- {(words.Count == 1 ? "1 word" : $"{words.Count} words")}: {Listed(words)}.\n");
            }

            foreach (var item in added) {
                text.Append($"- {item}.\n");
            }
        }

        Section(text, "Removed", removed);
        Section(text, "Changed", changed);

        if (Review.Count > 0) {
            text.Append("\n### For a person to review\n\n");

            foreach (var note in Review) {
                text.Append($"- {Ended(note)}\n");
            }
        }

        var missing = removed.Concat(changed).Count(change => Covered(change.Subject) is null);

        if (missing > 0) {
            text.Append($"\n{(missing == 1 ? "1 change that breaks programs has" : $"{missing} changes that break programs have")} no entry in Upgrading.md. Each needs its old code and its new code under \"{Guide.Next}\".\n");
        }

        if (refusal is not null) {
            text.Append($"\n{refusal}\n");
        }
        else if ((Breaks || Adds) && earlier.Released is { } since) {
            text.Append(target is { } version
                ? $"\n{version} can carry these changes, since it's {version.Kind(since)} after {since}.\n"
                : $"\nThese changes make the next release {(Breaks ? since.Breaking : since.Adding)} at least.\n"
            );
        }

        return text.ToString();
    }

    private void Section(StringBuilder text, string heading, List<(string Subject, string Sentence)> changes) {
        if (changes.Count == 0) {
            return;
        }

        text.Append($"\n### {heading}\n\n");

        foreach (var (subject, sentence) in changes) {
            text.Append(Covered(subject) is { } place
                ? $"- {sentence}, which Upgrading covers under {place}.\n"
                : $"- {sentence}, with no entry in Upgrading.\n"
            );
        }
    }

    private void Differ(Entry before, Entry after) {
        var name = Entry.Code(after.Subject);

        switch (after.Kind) {
            case "word":
                var broken = changed.Count;

                if (before.Contract != after.Contract) {
                    if (Counts(before.Contract).SequenceEqual(Counts(after.Contract))) {
                        Review.Add($"{name}'s stack effect was written {Entry.Code(before.Contract)} and is now written {Entry.Code(after.Contract)}");
                    }
                    else {
                        changed.Add((after.Subject, $"{name} was {Entry.Code(before.Contract)} and is now {Entry.Code(after.Contract)}"));
                    }
                }

                var (was, now) = (before.Known, after.Known);

                foreach (var fact in was.Keys.Intersect(now.Keys).Where(fact => was[fact] != now[fact]).Order(StringComparer.Ordinal)) {
                    var (old, @new) = (was[fact], now[fact]);

                    switch (fact) {
                        case "immediate":
                            changed.Add((after.Subject, @new == "yes" ? $"{name} is now immediate" : $"{name} is no longer immediate"));
                            break;

                        case "compile-only" when @new == "yes":
                            changed.Add((after.Subject, $"{name} now works only inside a definition"));
                            break;

                        case "compile-only":
                            Review.Add($"{name} now works outside a definition too");
                            break;

                        case "lifetime" when old.Equals(@new, StringComparison.OrdinalIgnoreCase):
                            recased.Add(("lifetime", after.Subject, old, @new));
                            break;

                        case "waits":
                            Review.Add(@new == "yes" ? $"{name} now waits, giving other tasks a turn" : $"{name} no longer waits");
                            break;

                        default:
                            changed.Add((after.Subject, $"{name}'s {fact} was {Entry.Code(old)} and is now {Entry.Code(@new)}"));
                            break;
                    }
                }

                if (before.Thrown != after.Thrown) {
                    Review.Add($"{name}'s help named {Codes(before.Thrown, "no exceptions")} and now names {Codes(after.Thrown, "none")}");
                }

                if (before.Text != after.Text && before.Text.Equals(after.Text, StringComparison.OrdinalIgnoreCase)) {
                    recased.Add(("help", after.Subject, before.Text, after.Text));
                }
                else if (before.Text != after.Text && changed.Count == broken) {
                    Review.Add($"{name}'s help began \"{before.Text}\" and now begins \"{after.Text}\"");
                }

                break;

            case "json" when before.Contract != "null" && after.Contract != "null" && before.Contract != after.Contract:
                changed.Add((after.Subject, $"{after.Described} was {before.Contract} and is now {after.Contract}"));
                break;

            case "exit" when before.Contract != after.Contract:
                changed.Add((after.Subject, $"`ians-forth --json {after.Key}` exited with {before.Contract} and now exits with {after.Contract}"));
                break;

            case "mcp" when before.Contract != after.Contract && after.Contract != before.Contract.Replace(" required", ""):
                changed.Add((after.Subject, $"{after.Described} was {before.Contract} and is now {after.Contract}"));
                break;

            case "option" when before.Text != after.Text && before.Text.Equals(after.Text, StringComparison.OrdinalIgnoreCase):
                recased.Add(("description", after.Described, before.Text, after.Text));
                break;

            case "option" when before.Text != after.Text:
                Review.Add($"{after.Described} was described as \"{before.Text}\" and is now described as \"{after.Text}\"");
                break;

            case "error" when before.Text != after.Text && before.Text.Equals(after.Text, StringComparison.OrdinalIgnoreCase):
                recased.Add(("error message", after.Key, before.Text, after.Text));
                break;

            case "error" when before.Text != after.Text:
                Review.Add($"Error {Entry.Code(after.Key)} said \"{before.Text}\" and now says \"{after.Text}\"");
                break;
        }
    }

    private string? Covered(string subject) {
        var mention = new Regex($@"(?<=^|[\s`(\[""'])" + Regex.Escape(subject) + @"(?=$|[\s`)\]""']|[.,:;](?:\s|$))", RegexOptions.Multiline);

        foreach (var section in pending) {
            foreach (var (heading, text) in section.Parts) {
                if (mention.IsMatch(text)) {
                    return heading;
                }
            }
        }

        return null;
    }

    private static List<(char Stack, int Side, int Count)> Counts(string effect) {
        var counts = new SortedDictionary<(char Stack, int Side), int>();

        foreach (Match group in Item.Matches(effect)) {
            var tokens = group.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (!tokens.Contains("--")) {
                continue;
            }

            var (stack, side) = ('S', 0);

            foreach (var token in tokens) {
                if (token == "--") {
                    side = 1;
                }
                else if (Marked.IsMatch(token)) {
                    stack = char.ToUpperInvariant(token[0]);
                }
                else if (token != "|") {
                    var key = token.StartsWith('"') ? ('"', side) : (stack, side);

                    counts[key] = counts.GetValueOrDefault(key) + 1;
                }
            }
        }

        return [.. counts.Select(pair => (pair.Key.Stack, pair.Key.Side, pair.Value))];
    }

    private static string Codes(string list, string none) =>
        list.Length == 0 ? none : $"{(list.Contains(',') ? "exceptions" : "exception")} {Listed([.. list.Split(',')])}";

    private static string Counted(int count, string one, string many) =>
        count == 1 ? $"1 {one}" : $"{count} {many}";

    private static string Listed(List<string> items) =>
        items.Count switch {
            0 => "",
            1 => items[0],
            _ => $"{string.Join(", ", items[..^1])} and {items[^1]}",
        };

    private static string Ended(string sentence) =>
        sentence.TrimEnd('"') is [.., '.' or '?' or '!'] ? sentence : $"{sentence}.";

    private static string Plain(string sentence) =>
        sentence.Replace("`", "");
}
