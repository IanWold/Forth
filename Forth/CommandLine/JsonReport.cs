using System.Text;

namespace Forth;

internal class JsonReport {
    public const int Format = 1;

    private readonly OrderedDictionary<string, object?> members = new() {
        ["format"] = new JsonNumber(Format.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        ["release"] = Release.Current?.ToString(),
    };

    private readonly List<object?> diagnostics = [];

    public object? this[string key] {
        set => members[key] = value;
    }

    public void Error(string message, string? code = null) =>
        Add("error", message, code);

    public void Warning(string message, string? code = null) =>
        Add("warning", message, code);

    public void Write(Output output) {
        var builder = new StringBuilder();
        members["diagnostics"] = diagnostics;

        Json.TryWrite(builder, members);
        output.WriteLine(builder.ToString());
    }

    private void Add(string severity, string message, string? code) =>
        diagnostics.Add(new OrderedDictionary<string, object?> {
            ["code"] = code is not null && long.TryParse(code, out _) ? new JsonNumber(code) : null,
            ["severity"] = severity,
            ["message"] = message,
        });
}
