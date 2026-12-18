namespace Forth;

public class Instance(Implementation implementation, long value) {
    public Implementation Implementation { get; } = implementation;
    public long Value { get; } = value;
    public ForthFid? File { get; set; }
}
