using System.Text;

namespace Forth;

internal abstract class Fid {
    public virtual long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public virtual long Length =>
        throw new NotSupportedException();

    public virtual bool CanRead => false;

    public virtual bool CanWrite => false;

    public virtual bool CanSeek => false;

    public virtual bool CanClose => true;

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

    public bool Implements(Interface owner) =>
        ReferenceEquals(owner, Interface.Reader)
        ? CanRead
        : ReferenceEquals(owner, Interface.Writer)
            ? CanWrite
            : ReferenceEquals(owner, Interface.Closer)
                ? CanClose
                : ReferenceEquals(owner, Interface.Seeker) && CanSeek;

    protected static Rune ToRune(long code) =>
        code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code)
        ? new Rune((int)code)
        : Rune.ReplacementChar;
}
