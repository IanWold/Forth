namespace Forth;

internal record Leftover(long Order, string? File, int Line, string Word, string? Task) {
    public string Text =>
        $"{(File is null ? "" : $"{File}:{Line}: ")}{Word}{(Task is null ? "" : $" in task {Task}")}";

    public OrderedDictionary<string, object?> Json() =>
        new() {
            ["file"] = File,
            ["line"] = File is null ? null : JsonReport.Number(Line),
            ["word"] = Word,
            ["task"] = Task,
        };
}
