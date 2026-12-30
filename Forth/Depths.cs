namespace Forth;

internal readonly record struct Depths(int Data, int Floats, int Bigs, int Returns, int Loops) {
    public static Depths Of(State state) =>
        new(state.Stack.Count, state.Floats.Count, state.Bigs.Count, state.ReturnStack.Count, state.Loops.Count);

    public (int Change, string Stack)? Since(Depths start) => this switch {
        _ when Data != start.Data => (Data - start.Data, "stack"),
        _ when Floats != start.Floats => (Floats - start.Floats, "floating-point stack"),
        _ when Bigs != start.Bigs => (Bigs - start.Bigs, "big-integer stack"),
        _ when Returns != start.Returns => (Returns - start.Returns, "return stack"),
        _ => null,
    };
}
