namespace Forth;

internal class HandleType(string name, CLibrary owner) {
    public string Name { get; } = name;
    public CLibrary Owner { get; } = owner;
    public Dictionary<nint, long> Live { get; } = [];
}
