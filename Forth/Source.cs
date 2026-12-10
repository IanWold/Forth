using System.Text;

namespace Forth;

public abstract class Source {
    public string Text { get; private set; } = "";
    public bool Plain { get; private set; } = true;
    public long Position { get; set; }
    public long Buffer { get; set; } = -1;
    public bool Materialized { get; set; }
    public abstract long Id { get; }
    public virtual int Line => 0;

    public virtual bool Refill() => false;

    public virtual bool TrySeek(long line) => line == Line;

    protected void Load(string text) {
        Text = text;
        Plain = Tokenizer.IsPlain(text);
        Materialized = false;
    }
}

public sealed class UserSource(Func<string?> read) : Source {
    private int line;

    public override long Id => 0;
    public override int Line => line;

    public void Enter(string text) {
        line++;
        Load(text);
    }

    public override bool Refill() {
        if (read() is not string text) {
            return false;
        }

        Enter(text);
        return true;
    }
}

public sealed class StringSource : Source {
    public StringSource(string text, long address) {
        Address = address;
        Load(text);
    }

    public long Address { get; }
    public override long Id => -1;
}

public sealed class FileSource(long id, string path, Stream stream) : Source {
    private readonly long start = stream.CanSeek ? stream.Position : 0;
    private StreamReader reader = Open(stream);
    private int line;

    public override long Id => id;
    public override int Line => line;
    public string Path => path;

    public override bool Refill() {
        if (reader.ReadLine() is not string text) {
            return false;
        }

        line++;
        Load(text);
        return true;
    }

    public override bool TrySeek(long target) {
        if (target == line) {
            return true;
        }

        if (target < 1 || !stream.CanSeek) {
            return false;
        }

        if (target < line) {
            stream.Position = start;
            reader = Open(stream);
            line = 0;
        }

        while (line < target) {
            if (!Refill()) {
                return false;
            }
        }

        return true;
    }

    private static StreamReader Open(Stream stream) =>
        new(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 16384, leaveOpen: true);
}
