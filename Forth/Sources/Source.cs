namespace Forth;

internal abstract class Source {
    public string Text { get; private set; } = "";
    public bool Plain { get; private set; } = true;
    public long Position { get; set; }
    public int TokenStart { get; set; }
    public long Buffer { get; set; } = -1;
    public bool Materialized { get; set; }
    public long Block { get; protected set; }
    public abstract long Id { get; }
    public virtual int Line => 0;

    public virtual bool Refill() => false;

    public virtual bool TrySeek(long line) => line == Line;

    protected void Load(string text) {
        Text = text;
        Plain = Tokenizer.IsPlain(text);
        Materialized = false;
    }
}
