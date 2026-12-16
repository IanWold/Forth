namespace Forth;

public class AppendChannel(Func<ReadOnlySpan<long>, Result> append) : Channel {
    public override bool CanWrite => true;

    public override void Write(ReadOnlySpan<long> text) {
        if (append(text) is Error error) {
            throw new IOException(error.Message);
        }
    }
}
