namespace Forth;

internal class PipeFid(ProgramStream stream, Output? echo) : StreamFid(stream) {
    public int Status { get; private set; }

    public void CloseInput() =>
        stream.CloseInput();

    public override void Close() {
        try {
            stream.CloseInput();

            echo?.Write(stream.Drain());

            Status = stream.Finish();
        }
        finally {
            stream.Dispose();
        }
    }
}
