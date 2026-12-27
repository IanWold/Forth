using System.Buffers;
using System.Text;

namespace Forth;

internal class TextFid(Fid inner, bool strict, bool owns) : Fid {
    private readonly StreamFid? stream = inner as StreamFid;

    public Fid Inner => inner;

    public bool Strict => strict;

    public override long Position {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override long Length =>
        inner.Length;

    public override bool CanRead =>
        inner.CanRead;

    public override bool CanWrite =>
        inner.CanWrite;

    public override bool CanSeek =>
        inner.CanSeek;

    public override bool CanWait =>
        inner.CanWait;

    public override bool Fills =>
        inner.Fills;

    public override bool Ready {
        get {
            var held = inner.Held;

            if (held.IsEmpty || inner.Returned) {
                return inner.Ready;
            }

            return held[0] < 0x80 || Rune.DecodeFromUtf8(held, out _, out _) != OperationStatus.NeedMoreData;
        }
    }

    public override bool Returned {
        get => inner.Returned;
        set => inner.Returned = value;
    }

    public override Fid Beneath => inner;

    public override ReadOnlySpan<byte> Held =>
        inner.Held;

    public override long Read() =>
        stream is not null && (stream.Ascii(out var code) || stream.Character(out code)) ? code : Decode(consume: true);

    public override long Peek() =>
        Decode(consume: false);

    public override int Read(Span<long> output) {
        if (output.IsEmpty) {
            return 0;
        }

        var held = inner.Ahead(1);

        if (held.IsEmpty) {
            return 0;
        }

        var count = 0;
        var used = 0;

        while (count < output.Length && used < held.Length) {
            var first = held[used];

            if (first < 0x80) {
                output[count++] = first;
                used++;
                continue;
            }

            var status = Rune.DecodeFromUtf8(held[used..], out var rune, out var size);

            if (status == OperationStatus.Done) {
                output[count++] = rune.Value;
                used += size;
            }
            else if (status == OperationStatus.NeedMoreData) {
                break;
            }
            else if (strict) {
                if (count == 0) {
                    throw Malformed();
                }

                break;
            }
            else {
                output[count++] = 0xFFFD;
                used += size;
            }
        }

        inner.Skip(used);

        if (count > 0) {
            return count;
        }

        var code = Decode(consume: true);

        if (code < 0) {
            return 0;
        }

        output[0] = code;
        return 1;
    }

    public override int Line(Span<long> output) {
        if (inner.Returned) {
            return 0;
        }

        var held = inner.Held;
        var most = Math.Min(held.Length, output.Length);
        var count = 0;

        while (count < most && held[count] is < 0x80 and not ((byte)'\n' or (byte)'\r')) {
            output[count] = held[count];
            count++;
        }

        inner.Skip(count);

        return count;
    }

    public override int ReadBytes(Span<byte> output) =>
        inner.ReadBytes(output);

    public override ReadOnlySpan<byte> Ahead(int count) =>
        inner.Ahead(count);

    public override void Skip(int count) =>
        inner.Skip(count);

    public override void Write(ReadOnlySpan<long> text) {
        var bytes = ArrayPool<byte>.Shared.Rent(text.Length * 4);
        var count = 0;

        try {
            for (var i = 0; i < text.Length; i++) {
                var code = text[i];

                if (code is >= 0 and < 0x80) {
                    bytes[count++] = (byte)code;
                }
                else if (strict && !(code is >= 0 and <= 0x10FFFF && Rune.IsValid((int)code))) {
                    throw new Interruption(new Error(Errors.TypeMismatch, $"Requires characters under UTF8 STRICT, not {code} at index {i}."));
                }
                else {
                    count += ToRune(code).EncodeToUtf8(bytes.AsSpan(count));
                }
            }

            inner.WriteBytes(bytes.AsSpan(0, count));
        }
        finally {
            ArrayPool<byte>.Shared.Return(bytes);
        }
    }

    public override void WriteBytes(ReadOnlySpan<byte> bytes) =>
        inner.WriteBytes(bytes);

    public override void Resize(long length) =>
        inner.Resize(length);

    public override void Mark() =>
        inner.Mark();

    public override void Rewind() =>
        inner.Rewind();

    public override void Unmark() =>
        inner.Unmark();

    public override void Flush() =>
        inner.Flush();

    public override void Close() {
        if (owns) {
            inner.Close();
        }
    }

    private long Decode(bool consume) {
        var held = inner.Ahead(1);

        if (held.IsEmpty) {
            return -1;
        }

        int first = held[0];

        if (first < 0x80) {
            if (consume) {
                inner.Skip(1);
            }

            return first;
        }

        var needed = first switch {
            < 0xC2 => 1,
            < 0xE0 => 2,
            < 0xF0 => 3,
            < 0xF5 => 4,
            _ => 1,
        };

        if (held.Length < needed) {
            held = inner.Ahead(needed);
        }

        var status = Rune.DecodeFromUtf8(held, out var rune, out var size);

        if (status != OperationStatus.Done && strict) {
            throw status == OperationStatus.NeedMoreData ? Cut() : Malformed();
        }

        if (consume) {
            inner.Skip(size);
        }

        return status == OperationStatus.Done ? rune.Value : 0xFFFD;
    }

    private static Refusal Malformed() =>
        new(new Error(Errors.InvalidEncoding, "Requires UTF-8 under UTF8 STRICT, not a malformed character."));

    private static Refusal Cut() =>
        new(new Error(Errors.EndOfFile, "Requires UTF-8 under UTF8 STRICT, not a character that the end cuts off."));
}
