namespace Forth;

internal record Step(string Kind, string? Name, string? Place, int Times = 1) {
    public const string Word = "word";
    public const string BuiltIn = "built-in";
    public const string Task = "task";
    public const string Include = "include";
    public const string More = "more";

    public string Text => Kind switch {
        Task => $"in task {Name}",
        Include => $"included from {Place}",
        More => "...",
        BuiltIn => $"at {Name} (built in)",
        _ => $"at {Name}{(Place is null ? "" : $" ({Place})")}{(Times > 1 ? $", {Times} times" : "")}",
    };
}
