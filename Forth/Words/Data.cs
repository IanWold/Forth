namespace Forth;

public abstract record Data(long Address, Instruction Action) : Word(Action);

public record Created(long Address) : Data(Address, state => {
    state.Stack.Push(Address);
    return Result.Ok;
});

public record Value(long Address) : Data(Address, state => {
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});

public record FloatValue(long Address) : Data(Address, state => {
    state.Floats.Push(BitConverter.Int64BitsToDouble(state.Memory[Address]));
    return Result.Ok;
});

public record DoubleValue(long Address) : Data(Address, state => {
    state.Stack.Push(state.Memory[Address + 1]);
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});

public record Deferred(long Address) : Data(Address, state =>
    state.TryGetWord(state.Memory[Address], out var word) ? word.Call(state) : new Error(Errors.Unset, "Requires an action set with IS."));
