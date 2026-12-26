using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

internal partial class JsonReport {
    public const int Format = 1;

    private readonly OrderedDictionary<string, object?> members = new() {
        ["format"] = Number(Format),
        ["release"] = Release.Current?.ToString(),
    };

    private readonly List<object?> diagnostics = [];

    [GeneratedRegex(@"^(?<file>.+?):(?<line>\d+)(?::(?<column>\d+))?$")]
    private static partial Regex Located();

    public object? this[string key] {
        set => members[key] = value;
    }

    public void Error(string message, string? code = null, string? file = null, int? line = null) =>
        Add(Coded(code), "error", file, line is { } number ? (number, 0) : null, message);

    public void Error(Error error) =>
        diagnostics.Add(Diagnostic(error));

    public void Warning(string message, string? code = null) =>
        Add(Coded(code), "warning", null, null, message);

    public void Warning(string message, string name, string? file, int line, int column) =>
        Add(name, "warning", file is null ? null : Words.Shown(file), file is null ? null : (line, column), message);

    public void Add(Diagnostic diagnostic) =>
        Add(
            (object?)Coded(diagnostic.Code) ?? diagnostic.Code,
            diagnostic.Severity switch {
                Severity.Error => "error",
                Severity.Warning => "warning",
                _ => "note",
            },
            Words.Shown(diagnostic.File),
            (diagnostic.Line + 1, diagnostic.Start + 1),
            diagnostic.Message
        );

    public void Write(Output output) {
        var builder = new StringBuilder();
        members["diagnostics"] = diagnostics;

        Json.TryWrite(builder, members);
        output.WriteLine(builder.ToString());
    }

    public static OrderedDictionary<string, object?> Diagnostic(Error error) {
        var (file, line, column) = Place(error.Place);

        return Entry(Number(error.Code), "error", file, line, column, Message(error), [.. error.Steps().Select(Trace)]);
    }

    public static string Message(Error error) =>
        error.Place is null ? error.Message : error.Headline;

    public static JsonNumber Number(long value) =>
        new(value.ToString(CultureInfo.InvariantCulture));

    public static (string? File, object? Line, object? Column) Place(string? place) =>
        place is not null && Located().Match(place) is { Success: true } match
            ? (match.Groups["file"].Value, Parsed(match, "line"), Parsed(match, "column"))
            : (place, null, null);

    private static JsonNumber? Parsed(Match match, string name) =>
        match.Groups[name] is { Success: true } group ? Number(long.Parse(group.Value, CultureInfo.InvariantCulture)) : null;

    private static object? Trace(Step step) {
        var (file, line, column) = Place(step.Place);

        return new OrderedDictionary<string, object?> {
            ["kind"] = step.Kind,
            ["name"] = step.Name,
            ["file"] = file,
            ["line"] = line,
            ["column"] = column,
            ["times"] = Number(step.Times),
        };
    }

    private void Add(object? code, string severity, string? file, (int Line, int Column)? at, string message) {
        var line = at is { } place ? Number(place.Line) : null;
        var column = at is { Column: > 0 } placed ? Number(placed.Column) : null;

        diagnostics.Add(Entry(code, severity, file, line, column, message, []));
    }

    private static OrderedDictionary<string, object?> Entry(
        object? code,
        string severity,
        string? file,
        object? line,
        object? column,
        string message,
        List<object?> trace
    ) =>
        new() {
            ["code"] = code,
            ["severity"] = severity,
            ["file"] = file,
            ["line"] = line,
            ["column"] = column,
            ["message"] = message,
            ["trace"] = trace,
        };

    private static JsonNumber? Coded(string? code) =>
        code is not null && long.TryParse(code, CultureInfo.InvariantCulture, out var number) ? Number(number) : null;
}
