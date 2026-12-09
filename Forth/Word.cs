global using Instruction = System.Func<Forth.State, Forth.Result>;

namespace Forth;

public record Word(Instruction Action, bool Immediate = false) {
    public string Name { get; init; } = "";
}
