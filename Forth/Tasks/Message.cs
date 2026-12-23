namespace Forth;

internal class Message(long cell, long[]? text) {
    public long Cell => cell;
    public long[]? Text => text;
    public bool Accepted { get; set; }
}
