namespace Forth;

internal record Selector : Word {
    private readonly bool checks;
    private readonly bool floats;
    private readonly int change;
    private readonly int failedChange;
    private readonly int floatsChange;
    private readonly int failedFloatsChange;
    private readonly int takes;
    private readonly int floatsTaken;

    public Selector(Interface owner, int index, string comment, string value, int position, bool ior, Effect effect) : base((Instruction)null!) {
        var failed = effect.Otherwise ?? effect;

        Interface = owner;
        Index = index;
        Comment = comment;
        Value = value;
        Position = position;
        Ior = ior;
        Effect = effect;
        Action = Dispatch;
        checks = effect.Known;
        floats = effect.Floats;
        change = effect.Leaves - effect.Takes;
        failedChange = failed.Leaves - failed.Takes;
        floatsChange = effect.FloatsLeft - effect.FloatsTaken;
        failedFloatsChange = failed.FloatsLeft - failed.FloatsTaken;
        takes = Math.Max(position + 1, checks ? effect.Takes : 0);
        floatsTaken = checks ? effect.FloatsTaken : 0;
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

        if (stack.Count < takes) {
            return Errors.Underflow(takes);
        }

        if (floatsTaken > 0 && state.Floats.Count < floatsTaken) {
            return Errors.FloatsUnderflow(floatsTaken);
        }

        ref var slot = ref stack[Position];

        if (!state.Memory.TryGetHandle<Instance>(slot, out var instance) || instance.Implementation.Removed || instance.Implementation.MethodsOf(Interface) is not { } methods) {
            return Refuse(state);
        }

        if (methods[Index] is not { } method) {
            return new Error(Errors.MissingMethod, $"{instance.Implementation.Name} is missing {Name}.");
        }

        slot = instance.Value;

        if (!checks) {
            return method.Action(state);
        }

        var depth = stack.Count;
        var floatsDepth = state.Floats.Count;
        var result = method.Action(state);

        if (!ReferenceEquals(result.Value, Ok.Instance)) {
            return result;
        }

        var changed = stack.Count - depth;

        if (changed != change && changed != failedChange) {
            return Disagree(instance.Implementation, method, changed - change, "");
        }

        if (floats && state.Floats.Count - floatsDepth is var floatsChanged && floatsChanged != floatsChange && floatsChanged != failedFloatsChange) {
            return Disagree(instance.Implementation, method, floatsChanged - floatsChange, " on the floating-point stack");
        }

        return result;
    }

    public Error Disagree(Implementation implementation, Word method, int extra, string where) =>
        new(Errors.MethodMismatch, $"{method.Name} in {implementation.Name} left {Math.Abs(extra)} {(extra > 0 ? "more" : "fewer")} {(Math.Abs(extra) == 1 ? "item" : "items")}{where} than its selector {Comment} says.");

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

        var value = state.Stack[Position];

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

        state.Stack.Push(state.Ior(Errors.InvalidHandle, $"Requires a value of {Interface.Name}, not {value}."));

        return Result.Ok;
    }
}
