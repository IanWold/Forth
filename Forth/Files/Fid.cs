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

    public virtual bool CanWait => false;

    public virtual bool Fills => false;

    public virtual bool Ready => false;

    public virtual bool Returned { get; set; }

    public long Opened { get; set; }

    public virtual Fid Beneath => this;

    public virtual ReadOnlySpan<byte> Held => [];

    public virtual long Read() =>
        throw new NotSupportedException();

    public virtual long Peek() =>
        throw new NotSupportedException();

    public virtual int Read(Span<long> output) {
        var count = 0;

        while (count < output.Length && (count == 0 || Ready)) {
            var code = Read();

            if (code < 0) {
                break;
            }

            output[count++] = code;
        }

        return count;
    }

    public virtual int ReadBytes(Span<byte> output) =>
        throw new NotSupportedException();

    public virtual ReadOnlySpan<byte> Ahead(int count) =>
        throw new NotSupportedException();

    public virtual void Skip(int count) =>
        throw new NotSupportedException();

    public virtual int Line(Span<long> output) => 0;

    public virtual void Write(ReadOnlySpan<long> text) =>
        throw new NotSupportedException();

    public virtual void WriteBytes(ReadOnlySpan<byte> bytes) {
        Span<long> codes = stackalloc long[256];

        while (!bytes.IsEmpty) {
            var count = Math.Min(bytes.Length, codes.Length);

            for (var i = 0; i < count; i++) {
                codes[i] = bytes[i];
            }

            Write(codes[..count]);
            bytes = bytes[count..];
        }
    }

    public virtual void Resize(long length) =>
        throw new NotSupportedException();

    public virtual void Mark() { }

    public virtual void Rewind() { }

    public virtual void Unmark() { }

    public virtual void Flush() { }

    public virtual void Close() { }

    public bool Implements(Interface owner) =>
        ReferenceEquals(owner, Interface.Reader)
        ? CanRead
        : ReferenceEquals(owner, Interface.Writer)
            ? CanWrite
            : ReferenceEquals(owner, Interface.Closer)
                ? CanClose
                : ReferenceEquals(owner, Interface.Seeker)
                    ? CanSeek
                    : ReferenceEquals(owner, Interface.TimedReader) && CanWait;

    public static Fid Of(Stream stream, bool binary, string? path = null) =>
        binary ? new StreamFid(stream, path) : new TextFid(new StreamFid(stream, path), strict: false, owns: true);

    protected static Rune ToRune(long code) =>
        code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code)
        ? new Rune((int)code)
        : Rune.ReplacementChar;

    protected static Interruption NotByte(long code) =>
        new(new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255 under a text layer, not {code}, so read it without OPEN-TEXT."));
}
