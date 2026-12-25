namespace Forth;

internal class OutputFid(Output output, TextWriter? target = null) : Fid {
    private Fid? bytes;

    public override bool CanWrite => true;

    public override Fid Beneath =>
        bytes ??= new StreamFid(new OutputStream(output, target));

    public override void Write(ReadOnlySpan<long> text) {
        Span<char> chars = stackalloc char[256];
        var count = 0;

        if (target is not null) {
            output.Flush();
        }

        foreach (var code in text) {
            if (count > chars.Length - 2) {
                Send(chars[..count]);
                count = 0;
            }

            count += ToRune(code).EncodeToUtf16(chars[count..]);
        }

        Send(chars[..count]);
        Check();
    }

    public override void Flush() {
        output.Flush();
        target?.Flush();
        Check();
    }

    private void Check() {
        if (target is null && output.Job is { } job && output.TakeLost(job)) {
            throw new Refusal(Errors.Thrown(Errors.ClosedOutput));
        }
    }

    private void Send(ReadOnlySpan<char> text) {
        if (target is null) {
            output.WriteStandard(text);
        }
        else {
            target.Write(text);
        }
    }
}
