namespace Forth;

internal record Callback(State State, Signature Signature, string Name, Word Word) {
    public bool Removed { get; set; }
    public bool Forgotten { get; set; }
}
