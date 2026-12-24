namespace Forth;

internal class InputFid(Input input) : Fid {
    private Fid? bytes;
    private bool returned;

    public override bool CanRead => true;

    public override bool Ready => input.Ready ?? false;

    public override bool Returned {
        get => returned;
        set => returned = value;
    }

    public override Fid Beneath =>
        input.Bytes ?? (bytes ??= new StreamFid(new InputStream(input)));

    public override long Read() {
        Resume();

        return input.ReadCode();
    }

    public override long Peek() {
        Resume();

        return input.PeekCode();
    }

    public override int Read(Span<long> output) {
        Resume();

        var count = 0;

        while (count < output.Length && (count == 0 || (input.Ready ?? output[count - 1] != '\n'))) {
            var code = input.ReadCode();

            if (code < 0) {
                break;
            }

            output[count++] = code;
        }

        return count;
    }

    private void Resume() {
        if (returned) {
            returned = false;

            if (input.PeekCode() == '\n') {
                input.ReadCode();
            }
        }
    }
}
