namespace Forth;

public class Instance(Implementation implementation, long value) {
    public Implementation Implementation { get; } = implementation;
    public long Value { get; } = value;
    public ForthFid? File { get; set; }
    public ForthSystem? System { get; set; }

    public Word?[]? Methods(Interface owner) =>
        Implementation.Removed ? null : Implementation.MethodsOf(owner);

    public void Call(State state, Interface owner, int index, int results, params ReadOnlySpan<long> arguments) {
        if (Methods(owner) is not { } methods) {
            throw new Refusal(new Error(Errors.InvalidHandle, $"Requires a value of {owner.Name}."));
        }

        var name = owner.Selectors[index].Name;

        if (methods[index] is not { } method) {
            throw new Interruption(new Error(Errors.MissingMethod, $"{Implementation.Name} is missing {name}."));
        }

        var stack = state.Stack;
        var below = arguments.Length - owner.Selectors[index].Position;

        foreach (var argument in arguments[..below]) {
            stack.Push(argument);
        }

        stack.Push(Value);

        foreach (var argument in arguments[below..]) {
            stack.Push(argument);
        }

        switch (method.Call(state)) {
            case Error error:
                throw new Interruption(error);
            case Bye:
                throw new Interruption(new Error(Errors.Unsupported, $"Cannot use BYE in {name} in {Implementation.Name}."));
        }

        if (stack.Count < results + 1) {
            throw new Interruption(Errors.Underflow(results + 1));
        }

        var ior = stack.Pop();

        if (ior != 0) {
            for (var i = 0; i < results; i++) {
                stack.Pop();
            }

            throw new Refusal(Errors.Thrown(ior));
        }
    }
}
