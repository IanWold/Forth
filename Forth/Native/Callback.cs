namespace Forth;

internal record Callback(State State, Signature Signature, string Name, Word Word) {
    public bool Removed { get; set; }
    public bool Forgotten { get; set; }
    public nint Address { get; set; }
    public int Shape { get; set; }
    public int Index { get; set; }
    public int Number { get; set; }
    public int Made { get; set; }
}
