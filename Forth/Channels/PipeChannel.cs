namespace Forth;

public class PipeChannel(ProgramStream stream, bool binary, Output? echo) : StreamChannel(stream, binary) {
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
