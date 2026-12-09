namespace Forth;

public record Block(string Opener) {
    public List<Instruction> Code { get; } = [];
}

public record Definition(string Name) : Block(":");
