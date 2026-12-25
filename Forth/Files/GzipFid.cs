using System.Buffers.Binary;

namespace Forth;

internal class GzipFid : Fid {
    private readonly Fid beneath;
    private readonly Deflater deflater;
    private uint crc;
    private uint length;
    private bool started;
    private bool finished;
    private Exception? failure;

    public GzipFid(Fid beneath) {
        this.beneath = beneath;
        deflater = new Deflater(Put);
    }

    public override bool CanWrite => !finished;

    public override void Write(ReadOnlySpan<long> text) {
        for (var i = 0; i < text.Length; i++) {
            if (text[i] is < 0 or > 255) {
                throw new Interruption(new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {text[i]} at index {i}, so use >UTF8 first, or OPEN-TEXT, for text."));
            }
        }

        Span<byte> bytes = stackalloc byte[4096];

        while (!text.IsEmpty) {
            var count = Math.Min(text.Length, bytes.Length);

            for (var i = 0; i < count; i++) {
                bytes[i] = (byte)text[i];
            }

            WriteBytes(bytes[..count]);
            text = text[count..];
        }
    }

    public override void WriteBytes(ReadOnlySpan<byte> bytes) {
        Check();

        crc = Checksum.Crc32(bytes, crc);
        length += (uint)bytes.Length;

        try {
            deflater.Write(bytes);
        }
        catch (Exception exception) {
            throw Fail(exception);
        }
    }

    public override void Flush() {
        Check();

        try {
            deflater.Flush();
            beneath.Flush();
        }
        catch (Exception exception) {
            throw Fail(exception);
        }
    }

    public override void Close() {
        if (finished) {
            return;
        }

        Check();

        finished = true;

        Span<byte> trailer = stackalloc byte[8];

        BinaryPrimitives.WriteUInt32LittleEndian(trailer, crc);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer[4..], length);

        try {
            deflater.Finish();
            beneath.WriteBytes(trailer);
        }
        catch (Exception exception) {
            throw Fail(exception);
        }
    }

    private void Put(ReadOnlySpan<byte> bytes) {
        if (!started) {
            started = true;
            beneath.WriteBytes(Deflate.GzipHeader);
        }

        beneath.WriteBytes(bytes);
    }

    private void Check() {
        if (failure is not null) {
            throw failure;
        }
    }

    private Exception Fail(Exception exception) =>
        failure = exception switch {
            ObjectDisposedException => new IOException("Requires the file it writes to stay open."),
            NotSupportedException or UnauthorizedAccessException => new IOException(exception.Message, exception),
            _ => exception,
        };
}
