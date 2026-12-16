namespace Forth;

public class InputChannel(Input input) : Channel {
    public override long Read() =>
        input.ReadCode();

    public override long Peek() =>
        input.PeekCode();
}
