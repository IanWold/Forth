namespace Forth;

internal class Scope(string? name, string root, Dictionary<string, Dependency> names, string? main) {
    public string? Name => name;
    public string Root => root;
    public Dictionary<string, Dependency> Names => names;
    public string? Main => main;
}
