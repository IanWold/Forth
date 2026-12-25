using System.Buffers;
using System.Text;

namespace Forth;

internal class OutputStream(Output output, TextWriter? target) : Stream {
    private readonly Decoder decoder = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetDecoder();
    private Stream? raw;

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length =>
        throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count) =>
        Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> bytes) {
        if (target is null ? output.WriteRaw(bytes) : Direct(bytes)) {
            Check();
            return;
        }

        var chars = ArrayPool<char>.Shared.Rent(bytes.Length + 4);

        try {
            var count = decoder.GetChars(bytes, chars, flush: false);

            if (target is null) {
                output.WriteStandard(chars.AsSpan(0, count));
            }
            else {
                target.Write(chars.AsSpan(0, count));
            }
        }
        finally {
            ArrayPool<char>.Shared.Return(chars);
        }

        Check();
    }

    public override void Flush() {
        output.Flush();
        target?.Flush();
        raw?.Flush();
        Check();
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    private void Check() {
        if (target is null && output.Job is { } job && output.TakeLost(job)) {
            throw new Refusal(Errors.Thrown(Errors.ClosedOutput));
        }
    }

    private bool Direct(ReadOnlySpan<byte> bytes) {
        output.Flush();

        if (!ReferenceEquals(target, Console.Error)) {
            return false;
        }

        target.Flush();

        raw ??= Console.OpenStandardError();
        
        raw.Write(bytes);
        raw.Flush();

        return true;
    }
}
