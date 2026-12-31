using System.Numerics;

namespace Forth;

internal class Trial(int depth, int floats, int bigs, Source source, string line, int start, int number) {
    public int Depth { get; } = depth;
    public int Floats { get; } = floats;
    public int Bigs { get; } = bigs;
    public Source Source { get; } = source;
    public string Line { get; } = line;
    public int Start { get; } = start;
    public int Number { get; } = number;
    public long[]? Results { get; set; }
    public double[] FloatResults { get; set; } = [];
    public BigInteger[] BigResults { get; set; } = [];
    public int ResultDepth { get; set; }
    public int FloatResultDepth { get; set; }
    public int BigResultDepth { get; set; }
    public (string? File, int Line, int Column) Place { get; init; }
    public bool Counted { get; init; } = true;
}
