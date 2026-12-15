using System.Text;

namespace Forth;

public abstract class Channel {
    public virtual long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public virtual long Length =>
        throw new NotSupportedException();

    public virtual bool CanWrite => false;

    public virtual long Read() =>
        throw new NotSupportedException();

    public virtual long Peek() =>
        throw new NotSupportedException();

    public virtual int ReadBytes(Span<byte> output) =>
        throw new NotSupportedException();

    public virtual void Write(ReadOnlySpan<long> text) =>
        throw new NotSupportedException();

    public virtual void Resize(long length) =>
        throw new NotSupportedException();

    public virtual void Flush() { }

    public virtual void Close() { }

    protected static Rune ToRune(long code) =>
        code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code)
        ? new Rune((int)code)
        : Rune.ReplacementChar;
}
