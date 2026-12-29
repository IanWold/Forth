namespace Forth;

internal class Instance(Implementation implementation, long value, long opened) {
    public Implementation Implementation { get; } = implementation;
    public long Value { get; } = value;
    public long Opened { get; } = opened;
    public ForthFid? File { get; set; }
    public ForthSystem? System { get; set; }

    public Word?[]? Methods(Interface owner) =>
        Implementation.Removed ? null : Implementation.MethodsOf(owner);

    public void Call(State state, Interface owner, int index, int results, params ReadOnlySpan<long> arguments) {
        if (Methods(owner) is not { } methods) {
            throw new Refusal(new Error(Errors.InvalidHandle, $"Requires a value of {owner.Name}."));
        }

        var selector = owner.Selectors[index];
        var name = selector.Name;

        if (methods[index] is not { } method) {
            throw new Interruption(new Error(Errors.MissingMethod, $"{Implementation.Name} is missing {name}."));
        }

        var stack = state.Stack;
        var depth = stack.Count;
        var below = arguments.Length - selector.Position;

        foreach (var argument in arguments[..below]) {
            stack.Push(argument);
        }

        stack.Push(Value);

        foreach (var argument in arguments[below..]) {
            stack.Push(argument);
        }

        switch (method.CallHeld(state)) {
            case Error error:
                throw new Interruption(Library.Outside(error));
            case Bye:
                throw new Interruption(new Error(Errors.Unsupported, $"Cannot use BYE in {name} in {Implementation.Name}."));
        }

        if (stack.Count != depth + results + 1) {
            throw new Interruption(selector.Disagree(Implementation, method, stack.Count - depth - results - 1, ""));
        }

        var ior = stack.Pop();

        if (ior != 0) {
            for (var i = 0; i < results; i++) {
                stack.Pop();
            }

            throw new Refusal(state.Reason(ior) ?? Errors.Thrown(ior));
        }
    }
}
