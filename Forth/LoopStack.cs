using System.Runtime.CompilerServices;

namespace Forth;

internal class LoopStack {
    public struct Frame {
        public long Index;
        public long Limit;
    }
    
    private Frame[] frames = new Frame[16];

    public int Count { get; set; }

    public ref Frame Top {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => ref frames[Count - 1];
    }

    public long Index(int depth) =>
        frames[Count - depth].Index;

    public void Push(long index, long limit) {
        if (Count == frames.Length) {
            Array.Resize(ref frames, frames.Length * 2);
        }

        frames[Count++] = new Frame { Index = index, Limit = limit };
    }
}
