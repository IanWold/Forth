namespace Forth;

internal class FidReader(Fid text) : TextReader {
    private int low = -1;

    public Fid Bytes => text.Beneath;

    public bool Ready => low >= 0 || text.Ready;

    public override int Peek() {
        if (low >= 0) {
            return low;
        }

        var code = text.Peek();

        return code < 0 ? -1 : code <= char.MaxValue ? (int)code : char.ConvertFromUtf32((int)code)[0];
    }

    public override int Read() {
        if (low >= 0) {
            var next = low;
            low = -1;
            return next;
        }

        var code = text.Read();

        if (code <= char.MaxValue) {
            return code < 0 ? -1 : (int)code;
        }

        var pair = char.ConvertFromUtf32((int)code);
        low = pair[1];

        return pair[0];
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            text.Close();
        }

        base.Dispose(disposing);
    }
}
