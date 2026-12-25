namespace Forth;

internal class PipeFid(ProgramStream stream, State state) : StreamFid(stream) {
    public int Status { get; private set; }

    public Fid? Errors { get; } = stream.Errors is { } errors ? new StreamFid(errors) : null;

    public void CloseInput() =>
        stream.CloseInput();

    public void Stop() =>
        stream.Terminate();

    public override void Close() {
        try {
            if (state.Job.Unwinding) {
                stream.Forward();
                stream.Stop();
                Status = stream.Status;
            }
            else {
                Status = stream.Finish();
            }
        }
        finally {
            stream.Dispose();
        }
    }
}
