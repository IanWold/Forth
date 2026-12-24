namespace Forth;

internal class StringFid(long[] text) : Fid {
    private readonly byte[] window = new byte[4096];
    private long position;
    private long from;
    private int size;
    private long mark = -1;
    private bool returned;
    private bool marked;

    public override long Position {
        get => position;
        set {
            position = value;
            returned = false;
        }
    }

    public override long Length =>
        text.Length;

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool Fills => true;

    public override bool Ready => true;

    public override bool Returned {
        get => returned;
        set => returned = value;
    }

    public override ReadOnlySpan<byte> Held {
        get {
            if (position < from || position > from + size || from + size == position && position < text.Length) {
                Convert();
            }

            return window.AsSpan((int)(position - from), (int)(from + size - position));
        }
    }

    public override long Read() {
        Resume();

        return position < text.Length ? Cell(position++) : -1;
    }

    public override long Peek() {
        Resume();

        return position < text.Length ? Cell(position) : -1;
    }

    public override int Read(Span<long> output) {
        Resume();

        var count = (int)Math.Clamp(text.Length - position, 0, output.Length);

        for (var i = 0; i < count; i++) {
            output[i] = Cell(position + i);
        }

        position += count;

        return count;
    }

    public override int ReadBytes(Span<byte> output) {
        Resume();

        var count = (int)Math.Clamp(text.Length - position, 0, output.Length);

        for (var i = 0; i < count; i++) {
            var code = text[position + i];

            if (code is < 0 or > 255) {
                throw new Corrupt($"Requires bytes from 0 to 255, not {code}.");
            }

            output[i] = (byte)code;
        }

        position += count;

        return count;
    }

    public override ReadOnlySpan<byte> Ahead(int count) {
        Resume();

        var held = Held;

        if (held.Length < count && position + held.Length < text.Length) {
            Convert();
            held = Held;

            if (held.Length < count && position + held.Length < text.Length) {
                throw NotByte(text[position + held.Length]);
            }
        }

        return held;
    }

    public override void Skip(int count) =>
        position += count;

    public override int Line(Span<long> output) {
        if (returned || position >= text.Length) {
            return 0;
        }

        var rest = text.AsSpan((int)position, (int)Math.Min(text.Length - position, output.Length));
        var count = 0;

        while (count < rest.Length && rest[count] is >= 0 and not ('\n' or '\r')) {
            count++;
        }

        rest[..count].CopyTo(output);
        position += count;

        return count;
    }

    public override void Mark() {
        if (mark < 0) {
            mark = position;
            marked = returned;
        }
    }

    public override void Rewind() {
        if (mark >= 0) {
            position = mark;
            returned = marked;
        }
    }

    public override void Unmark() =>
        mark = -1;

    private long Cell(long index) =>
        text[index] >= 0 ? text[index] : throw new Interruption(new Error(Errors.TypeMismatch, $"Requires characters, not {text[index]} at index {index}, since a read can't leave a negative cell."));

    private void Convert() {
        from = position;
        size = 0;

        while (size < window.Length && from + size < text.Length && text[from + size] is >= 0 and <= 255 and var code) {
            window[size++] = (byte)code;
        }
    }

    private void Resume() {
        if (returned) {
            returned = false;

            if (position < text.Length && text[position] == '\n') {
                position++;
            }
        }
    }
}
