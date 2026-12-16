namespace Forth;

public record Selector : Word {
    public Selector(Interface owner, int index, string comment, string value, int position, bool ior, Effect effect) : base((Instruction)null!) {
        Interface = owner;
        Index = index;
        Comment = comment;
        Value = value;
        Position = position;
        Ior = ior;
        Effect = effect;
        Action = Dispatch;
    }

    public Interface Interface { get; }
    public int Index { get; }
    public string Comment { get; }
    public string Value { get; }
    public int Position { get; }
    public bool Ior { get; }

    public override string Help => $"{Name} {Description}";

    private Result Dispatch(State state) {
        var stack = state.Stack;

        if (stack.Count <= Position) {
            return Errors.Underflow(Position + 1);
        }

        ref var slot = ref stack[Position];

        if (!state.Memory.TryGetHandle<Instance>(slot, out var instance) || instance.Implementation.Removed || instance.Implementation.MethodsOf(Interface) is not { } methods) {
            return Refuse(state);
        }

        if (methods[Index] is not { } method) {
            return new Error(Errors.MissingMethod, $"{instance.Implementation.Name} is missing {Name}.");
        }

        slot = instance.Value;

        return method.Action(state);
    }

    private Result Refuse(State state) {
        if (!Ior) {
            return new Error(Errors.InvalidHandle, $"Requires a value of {Interface.Name}.");
        }

        var effect = Effect!;

        if (state.Stack.Count < effect.Takes) {
            return Errors.Underflow(effect.Takes);
        }

        if (state.Floats.Count < effect.FloatsTaken) {
            return Errors.FloatsUnderflow(effect.FloatsTaken);
        }

        for (var i = 0; i < effect.Takes; i++) {
            state.Stack.Pop();
        }

        for (var i = 0; i < effect.FloatsTaken; i++) {
            state.Floats.Pop();
        }

        for (var i = 1; i < effect.Leaves; i++) {
            state.Stack.Push(0);
        }

        for (var i = 0; i < effect.FloatsLeft; i++) {
            state.Floats.Push(0);
        }

        state.Stack.Push(Errors.InvalidHandle);

        return Result.Ok;
    }
}
