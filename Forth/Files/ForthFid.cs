namespace Forth;

internal class ForthFid(State state, Instance instance) : Fid {
    private const int Chunk = 4096;
    private const int Most = 1 << 16;

    private long[] buffer = [];
    private byte[] bytes = [];
    private int start;
    private int end;
    private int clean;
    private int mark = -1;
    private bool returned;
    private bool marked;

    public override bool CanRead => instance.Methods(Interface.Reader) is not null;

    public override bool CanWrite => instance.Methods(Interface.Writer) is not null;

    public override bool CanSeek => instance.Methods(Interface.Seeker) is not null;

    public override bool CanClose => instance.Methods(Interface.Closer) is not null;

    public override bool CanWait => instance.Methods(Interface.TimedReader) is not null;

    public long? Timeout { get; set; }

    public override bool Ready => start < end && !(returned && end - start == 1 && buffer[start] == '\n');

    public override bool Returned {
        get => returned;
        set => returned = value;
    }

    public override long Position {
        get {
            Call(Interface.Seeker, 0, 2);
            return Unsigned() - (end - start);
        }
        set {
            Call(Interface.Seeker, 1, 0, value, 0);
            start = end = clean = 0;
            returned = false;
        }
    }

    public override long Length {
        get {
            Call(Interface.Seeker, 2, 2);
            return Unsigned();
        }
    }

    public override ReadOnlySpan<byte> Held {
        get {
            if (clean < start) {
                clean = start;
            }

            while (clean < end && buffer[clean] is >= 0 and <= 255 and var code) {
                bytes[clean++] = (byte)code;
            }

            return bytes.AsSpan(start, clean - start);
        }
    }

    public override long Read() {
        Resume();

        return start < end || Fill() ? buffer[start++] : -1;
    }

    public override long Peek() {
        Resume();

        return start < end || Fill() ? buffer[start] : -1;
    }

    public override int Read(Span<long> output) {
        Resume();

        if (output.IsEmpty || (start == end && !Fill(Math.Min(output.Length, Most)))) {
            return 0;
        }

        var count = Math.Min(output.Length, end - start);

        buffer.AsSpan(start, count).CopyTo(output);

        start += count;

        return count;
    }

    public override int ReadBytes(Span<byte> output) {
        Resume();

        if (output.IsEmpty || (start == end && !Fill(Math.Min(output.Length, Most)))) {
            return 0;
        }

        var count = Math.Min(output.Length, end - start);

        for (var i = 0; i < count; i++) {
            var code = buffer[start + i];

            if (code is < 0 or > 255) {
                throw new Corrupt($"Requires bytes from 0 to 255, not {code}.");
            }

            output[i] = (byte)code;
        }

        start += count;

        return count;
    }

    public override ReadOnlySpan<byte> Ahead(int count) {
        Resume();

        var held = Held;

        while (held.Length < count) {
            if (clean < end) {
                throw NotByte(buffer[clean]);
            }

            if (!Fill()) {
                break;
            }

            held = Held;
        }

        return held;
    }

    public override void Skip(int count) =>
        start += count;

    public override int Line(Span<long> output) {
        if (returned) {
            return 0;
        }

        var held = buffer.AsSpan(start, Math.Min(end - start, output.Length));
        var count = 0;

        while (count < held.Length && held[count] is >= 0 and not ('\n' or '\r')) {
            count++;
        }

        held[..count].CopyTo(output);
        start += count;

        return count;
    }

    public override void Write(ReadOnlySpan<long> text) {
        Settle();

        var memory = state.Memory;
        var address = memory.Allocate(text.Length);

        try {
            text.CopyTo(memory.Span(address, text.Length));
            Call(Interface.Writer, 0, 0, address, text.Length);
        }
        finally {
            memory.TryFree(address);
        }
    }

    public override void WriteBytes(ReadOnlySpan<byte> bytes) {
        if (bytes.IsEmpty) {
            return;
        }

        Settle();

        var memory = state.Memory;
        var address = memory.Allocate(bytes.Length);

        try {
            var codes = memory.Span(address, bytes.Length);

            for (var i = 0; i < bytes.Length; i++) {
                codes[i] = bytes[i];
            }

            Call(Interface.Writer, 0, 0, address, bytes.Length);
        }
        finally {
            memory.TryFree(address);
        }
    }

    public override void Resize(long length) {
        Settle();
        Call(Interface.Seeker, 3, 0, length, 0);
    }

    public override void Mark() {
        if (mark < 0) {
            mark = start;
            marked = returned;
        }
    }

    public override void Rewind() {
        if (mark >= 0) {
            start = mark;
            returned = marked;
        }
    }

    public override void Unmark() =>
        mark = -1;

    public override void Flush() =>
        Call(Interface.Writer, 1, 0);

    public override void Close() {
        start = end = clean = 0;
        Call(Interface.Closer, 0, 0);
    }

    private bool Fill(int want = Chunk) {
        var keep = mark >= 0 ? mark : start;

        if (keep > 0) {
            buffer.AsSpan(keep, end - keep).CopyTo(buffer);
            bytes.AsSpan(keep, Math.Max(clean - keep, 0)).CopyTo(bytes);
            
            end -= keep;
            start -= keep;
            clean = Math.Max(clean - keep, 0);
            mark = mark >= 0 ? 0 : -1;
        }

        if (buffer.Length - end < want) {
            Array.Resize(ref buffer, Math.Max(buffer.Length * 2, end + want));
            Array.Resize(ref bytes, buffer.Length);
        }

        var limit = CanWait ? Timeout : null;
        var name = limit is null ? "read-file" : "read-within";
        var memory = state.Memory;
        var address = memory.Allocate(want);

        try {
            if (limit is { } within) {
                Call(Interface.TimedReader, 0, 1, address, want, within);
            }
            else {
                Call(Interface.Reader, 0, 1, address, want);
            }

            var count = state.Stack.Pop();

            if (count < 0 || count > want) {
                throw new Interruption(Errors.Argument($"{name} in {instance.Implementation.Name} left {count}, which isn't from 0 to {want}."));
            }

            if (!memory.Contains(address, count)) {
                throw new Interruption(Errors.Address());
            }

            var filled = buffer.AsSpan(end, (int)count);

            memory.Span(address, (int)count).CopyTo(filled);

            if (filled.IndexOfAnyInRange(long.MinValue, -1) is >= 0 and var index) {
                throw new Interruption(new Error(Errors.TypeMismatch, $"{name} in {instance.Implementation.Name} left {filled[index]} at index {index}, which isn't a character, since a read can't leave a negative cell."));
            }

            end += (int)count;

            return count > 0;
        }
        catch (Refusal refusal) when (limit is not null && refusal.Error.Code == Errors.TimeLimit) {
            throw new SocketTimeout();
        }
        finally {
            memory.TryFree(address);
        }
    }

    private void Resume() {
        if (returned) {
            returned = false;

            if ((start < end || Fill(1)) && buffer[start] == '\n') {
                start++;
            }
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
