namespace Forth;

internal class Document(string path, string[] lines, bool package) {
    public string Path { get; } = path;
    public string[] Lines { get; } = lines;
    public bool Package { get; } = package;
    public List<Mark>[] Marks { get; } = [.. lines.Select(_ => new List<Mark>())];
    public List<Use>[] Uses { get; } = [.. lines.Select(_ => new List<Use>())];
    public WordList[][] Orders { get; } = new WordList[lines.Length][];
    public int[] Ticks { get; } = new int[lines.Length];
    public Opening?[] Opens { get; } = new Opening?[lines.Length + 1];
}
