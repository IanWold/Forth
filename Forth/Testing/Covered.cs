namespace Forth;

internal class Covered(string file, int line, string name, bool ran) {
    public string File { get; } = file;
    public int Line { get; } = line;
    public string Name { get; } = name;
    public bool Ran { get; set; } = ran;
}
