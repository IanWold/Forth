global using Instruction = System.Func<Forth.State, Forth.Result>;

namespace Forth;

public record Word(Instruction Action, bool Immediate = false) {
    public string Name { get; init; } = "";
}

public record Created(int Address) : Word(state => {
    state.Stack.Push(Address);
    return Result.Ok;
});

public record Value(int Address) : Word(state => {
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});
