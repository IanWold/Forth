namespace Forth;

internal class AppendFid(Func<ReadOnlySpan<long>, Result> append) : Fid {
    public override bool CanWrite => true;

    public override void Write(ReadOnlySpan<long> text) {
        if (append(text) is Error error) {
            throw new IOException(error.Message);
        }
    }
}
