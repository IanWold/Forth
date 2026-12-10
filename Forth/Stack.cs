using System.Collections;
using System.Runtime.CompilerServices;

namespace Forth;

public class Stack<T> : IEnumerable<T> where T : struct {
    private T[] items = new T[64];
    private int count;

    public int Count => count;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Push(T value) {
        var items = this.items;
        var index = count;

        if ((uint)index >= (uint)items.Length) {
            items = Grow();
        }

        items[index] = value;
        count = index + 1;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T Pop() {
        var value = items[count - 1];
        count--;
        return value;
    }

    public T Peek() =>
        items[count - 1];

    public T PeekAt(int depth) =>
        items[count - 1 - depth];

    public void Clear() =>
        count = 0;

    public void Resize(int depth) {
        while (count < depth) {
            Push(default);
        }

        count = depth;
    }

    public IEnumerator<T> GetEnumerator() {
        for (var i = count - 1; i >= 0; i--) {
            yield return items[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() =>
        GetEnumerator();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private T[] Grow() {
        Array.Resize(ref items, items.Length * 2);
        return items;
    }
}
