namespace Forth;

internal class Symbol(string name, string definer, string file, int line, int start, int end, int opened) {
    public string Name { get; } = name;
    public string Definer { get; } = definer;
    public string File { get; } = file;
    public int Opened { get; } = opened;
    public int Line { get; } = line;
    public int Start { get; } = start;
    public int End { get; } = end;
    public int LastLine { get; set; } = line;
    public int LastEnd { get; set; } = end;
    public int Tick { get; set; }
    public string? Comment { get; set; }
    public Word? Word { get; set; }
    public bool Defines { get; set; }
    public bool Evaluates { get; set; }
    public bool Reads { get; set; }
    public bool Skips { get; set; }
    public bool Trials { get; set; }
    public bool Refills { get; set; }
    public bool Parses { get; set; }
    public Meaning? Meaning { get; set; }
}
