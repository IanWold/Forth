namespace Forth;

internal class Analysis(string main, State state) {
    public string Main { get; } = main;
    public State State { get; } = state;
    public Dictionary<string, Document> Documents { get; } = [];
    public List<Diagnostic> Diagnostics { get; } = [];
    public List<Symbol> Symbols { get; } = [];
    public Dictionary<Word, Symbol> Defined { get; } = new(ReferenceEqualityComparer.Instance);
    public bool Guessing { get; set; }
    public int Tick { get; set; }
}
