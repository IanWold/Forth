namespace Forth;

internal abstract record Data(long Address, Instruction Action) : Word(Action);

internal record Created(long Address) : Data(Address, state => {
    state.Stack.Push(Address);
    return Result.Ok;
});

internal record Value(long Address) : Data(Address, state => {
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});

internal record FloatValue(long Address) : Data(Address, state => {
    state.Floats.Push(BitConverter.Int64BitsToDouble(state.Memory[Address]));
    return Result.Ok;
});

internal record DoubleValue(long Address) : Data(Address, state => {
    state.Stack.Push(state.Memory[Address + 1]);
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});

internal record Deferred(long Address) : Data(Address, state =>
    state.TryGetWord(state.Memory[Address], out var word) ? word.CallHeld(state) : new Error(Errors.Unset, "Requires an action set with is."));
