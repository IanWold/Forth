namespace Forth;

internal class Choice(Doubt doubt, bool taken, Held entry, int start) {
    public Doubt Doubt { get; } = doubt;
    public bool Taken { get; } = taken;
    public Held Entry { get; } = entry;
    public bool Else { get; set; }
    public int Start { get; set; } = start;
    public HashSet<string>? First { get; set; }
    public Snapshot? Snapshot { get; set; }
    public Held? Kept { get; set; }
    public Held? Other { get; set; }

    public bool Read =>
        Doubt != Doubt.None;

    public bool Aside =>
        Read && Else == Taken;
}
