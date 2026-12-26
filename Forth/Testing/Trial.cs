namespace Forth;

internal class Trial(int depth, int floats, Source source, string line, int start, int number) {
    public int Depth { get; } = depth;
    public int Floats { get; } = floats;
    public Source Source { get; } = source;
    public string Line { get; } = line;
    public int Start { get; } = start;
    public int Number { get; } = number;
    public long[]? Results { get; set; }
    public double[] FloatResults { get; set; } = [];
    public int ResultDepth { get; set; }
    public int FloatResultDepth { get; set; }
    public (string? File, int Line, int Column) Place { get; init; }
    public bool Counted { get; init; } = true;
}
