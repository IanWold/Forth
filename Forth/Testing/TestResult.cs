namespace Forth;

internal record TestResult((string? File, int Line, int Column) Place, string? Label, string Kind, string Result) {
    public string? Problem { get; init; }
    public string? Expected { get; init; }
    public string? Actual { get; init; }
    public string? Seed { get; init; }

    public OrderedDictionary<string, object?> Json() =>
        new() {
            ["file"] = Place.File is null ? null : Words.Shown(Place.File),
            ["line"] = JsonReport.Number(Place.Line),
            ["column"] = JsonReport.Number(Place.Column),
            ["label"] = Label,
            ["kind"] = Kind,
            ["result"] = Result,
            ["problem"] = Problem,
            ["expected"] = Expected,
            ["actual"] = Actual,
            ["seed"] = Seed,
        };
}
