namespace Forth;

internal class Document(string path, string[] lines, string? package) {
    public string Path { get; } = path;
    public string[] Lines { get; } = lines;
    public string? Package { get; } = package;
    public List<Mark>[] Marks { get; } = [.. lines.Select(_ => new List<Mark>())];
    public List<Use>[] Uses { get; } = [.. lines.Select(_ => new List<Use>())];
    public WordList[][] Orders { get; } = new WordList[lines.Length][];
    public int[] Ticks { get; } = new int[lines.Length];
    public Opening?[] Opens { get; } = new Opening?[lines.Length + 1];
    public List<(int Line, int Start, int End, string Package)> Requires { get; } = [];
    public List<(int Line, int Start, int End)> Elsewhere { get; } = [];
}
