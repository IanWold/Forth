namespace Forth;

internal class InputFid(Input input) : Fid {
    public override bool CanRead => true;

    public override long Read() =>
        input.ReadCode();

    public override long Peek() =>
        input.PeekCode();
}
