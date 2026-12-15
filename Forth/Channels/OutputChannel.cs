namespace Forth;

public class OutputChannel(Output output, TextWriter? target = null) : Channel {
    public override bool CanWrite => true;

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
    }

    public override void Flush() {
        output.Flush();
        target?.Flush();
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
