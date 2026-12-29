namespace Forth;

internal class Draft(string opener, int line, int start) {
    public string Opener { get; } = opener;
    public int Line { get; } = line;
    public int Start { get; } = start;
    public Symbol? Symbol { get; set; }
    public bool Safe { get; set; } = true;
    public bool Expects { get; set; }
    public string? Comment { get; set; }
    public bool Defines { get; set; }
    public bool Evaluates { get; set; }
    public bool Reads { get; set; }
    public bool Skips { get; set; }
    public bool Trials { get; set; }
    public bool Refills { get; set; }
    public bool Parses { get; set; }

    public bool Dynamic =>
        Defines || Evaluates || Reads || Skips;
}
