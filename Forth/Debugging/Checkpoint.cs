using System.Numerics;

namespace Forth;

internal record Checkpoint(long[] Stack, double[] Floats, BigInteger[] Bigs, long[] Returns, int Loops, int LocalBase, int LocalTop, Definition? Definition, int Control, bool Compiling) {
    public static Checkpoint Take(State state) =>
        new([.. state.Stack], [.. state.Floats], [.. state.Bigs], [.. state.ReturnStack], state.Loops.Count, state.LocalBase, state.LocalTop, state.Compiler.Definition, state.Compiler.Control.Count, state.IsCompiling);

    public void Restore(State state) {
        Refill(state.Stack, Stack);
        Refill(state.Floats, Floats);
        Refill(state.Bigs, Bigs);
        Refill(state.ReturnStack, Returns);

        state.Loops.Count = Loops;
        state.LocalBase = LocalBase;
        state.LocalTop = LocalTop;
        state.Compiler.Definition = Definition;

        if (state.Compiler.Control.Count > Control) {
            state.Compiler.Control.RemoveRange(Control, state.Compiler.Control.Count - Control);
        }

        state.IsCompiling = Compiling;
    }

    private static void Refill<T>(Stack<T> stack, T[] items) where T : struct {
        stack.Clear();

        for (var i = items.Length - 1; i >= 0; i--) {
            stack.Push(items[i]);
        }
    }
}
