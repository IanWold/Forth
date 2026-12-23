namespace Forth.Embedding;

internal class HostCall(Interpreter owner, string? waiter, HostCall? outer) {
    public Interpreter Owner => owner;
    public string? Waiter => waiter;
    public HostCall? Outer => outer;
    public Bye? Leaving { get; set; }
}
