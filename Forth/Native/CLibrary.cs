namespace Forth;

internal class CLibrary(string name) {
    public string Name { get; } = name;
    public List<(string Name, nint Handle)> Libraries { get; } = [];
    public List<HandleType> HandleTypes { get; } = [];
    public bool Optional { get; set; }

    public HandleType? FindType(ReadOnlySpan<char> name) {
        foreach (var type in HandleTypes) {
            if (name.Equals(type.Name, StringComparison.OrdinalIgnoreCase)) {
                return type;
            }
        }

        return null;
    }

    public nint Find(string symbol) {
        foreach (var (_, handle) in Libraries) {
            if (handle != 0 && Loader.Symbol(handle, symbol) is var address and not 0) {
                return address;
            }
        }

        return Loader.Symbol(Loader.Standard, symbol);
    }

    public string Searched() {
        var names = Libraries.Select(library => library.Handle == 0 ? $"{library.Name} (not found)" : library.Name).Append("C's standard library").ToList();

        return names.Count == 1 ? names[0] : $"{string.Join(", ", names[..^1])} or {names[^1]}";
    }
}
