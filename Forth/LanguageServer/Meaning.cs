namespace Forth;

internal class Meaning(string maker) {
    public string Maker { get; } = maker;
    public long[] Cells { get; set; } = [];
    public double[] Floats { get; init; } = [];
    public bool Known { get; set; }
    public Doubt Doubt { get; set; }
    public long? Offset { get; init; }
    public long? Cell { get; init; }
    public WordList? List { get; init; }
    public Snapshot? Marker { get; init; }
    public Word? Target { get; init; }

    public bool Constant =>
        Maker is "CONSTANT" or "2CONSTANT" or "FCONSTANT";
}
