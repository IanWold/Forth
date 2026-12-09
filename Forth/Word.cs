global using Instruction = System.Func<Forth.State, Forth.Result>;

namespace Forth;

public record Word(Instruction Action, bool Immediate = false) {
    public string Name { get; init; } = "";

    public Result Call(State state) => Action(state) switch {
        Error(var message) => new Error($"{Name}: {message}"),
        var result => result,
    };
}

public abstract record Data(long Address, Instruction Action) : Word(Action);

public record Created(long Address) : Data(Address, state => {
    state.Stack.Push(Address);
    return Result.Ok;
});

public record Value(long Address) : Data(Address, state => {
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});

public record Deferred(long Address) : Data(Address, state =>
    state.TryGetWord(state.Memory[Address], out var word) ? word.Call(state) : new Error("Requires an action set with IS."));
