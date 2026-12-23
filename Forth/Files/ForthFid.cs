namespace Forth;

internal class ForthFid(State state, Instance instance) : Fid {
    private const int Chunk = 4096;

    private long[]? buffer;
    private int start;
    private int end;

    public bool Buffered => start < end;

    public override bool CanRead => instance.Methods(Interface.Reader) is not null;

    public override bool CanWrite => instance.Methods(Interface.Writer) is not null;

    public override bool CanSeek => instance.Methods(Interface.Seeker) is not null;

    public override bool CanClose => instance.Methods(Interface.Closer) is not null;

    public override long Position {
        get {
            Call(Interface.Seeker, 0, 2);
            return Unsigned() - (end - start);
        }
        set {
            Call(Interface.Seeker, 1, 0, value, 0);
            start = end = 0;
        }
    }

    public override long Length {
        get {
            Call(Interface.Seeker, 2, 2);
            return Unsigned();
        }
    }

    public override long Read() =>
        start < end || Fill() ? buffer![start++] : -1;

    public override long Peek() =>
        start < end || Fill() ? buffer![start] : -1;

    public override int ReadBytes(Span<byte> output) {
        if (start == end && !Fill()) {
            return 0;
        }

        var count = Math.Min(output.Length, end - start);

        for (var i = 0; i < count; i++) {
            var code = buffer![start + i];

            if (code is < 0 or > 255) {
                throw new Corrupt($"Requires bytes from 0 to 255, not {code}.");
            }

            output[i] = (byte)code;
        }

        start += count;

        return count;
    }

    public override void Write(ReadOnlySpan<long> text) {
        Settle();

        var memory = state.Memory;
        memory.TryAllocate(text.Length, out var address);

        try {
            text.CopyTo(memory.Span(address, text.Length));
            Call(Interface.Writer, 0, 0, address, text.Length);
        }
        finally {
            memory.TryFree(address);
        }
    }

    public override void Resize(long length) {
        Settle();
        Call(Interface.Seeker, 3, 0, length, 0);
    }

    public override void Flush() =>
        Call(Interface.Writer, 1, 0);

    public override void Close() {
        start = end = 0;
        Call(Interface.Closer, 0, 0);
    }

    private bool Fill() {
        var memory = state.Memory;
        memory.TryAllocate(Chunk, out var address);

        try {
            Call(Interface.Reader, 0, 1, address, Chunk);

            var count = state.Stack.Pop();

            if (count is < 0 or > Chunk) {
                throw new Interruption(Errors.Argument($"READ-FILE in {instance.Implementation.Name} left {count}, which isn't from 0 to {Chunk}."));
            }

            if (!memory.Contains(address, count)) {
                throw new Interruption(Errors.Address());
            }

            buffer ??= new long[Chunk];
            
            memory.Span(address, (int)count).CopyTo(buffer);

            start = 0;
            end = (int)count;

            return end > 0;
        }
        finally {
            memory.TryFree(address);
        }
    }

    private void Settle() {
        if (start < end && CanSeek) {
            var unread = Position;
            Position = unread;
        }
    }

    private long Unsigned() {
        var stack = state.Stack;
        var high = stack.Pop();
        var low = stack.Pop();

        return high == 0 && low >= 0 ? low : throw new IOException("The position is too large.");
    }

    private void Call(Interface owner, int index, int results, params ReadOnlySpan<long> arguments) =>
        instance.Call(state, owner, index, results, arguments);
}
