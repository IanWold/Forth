namespace Forth;

internal class TextSource(string text) : Source {
    private readonly StringReader reader = new(text);
    private int line;

    public override long Id => 0;
    public override int Line => line;

    public override bool Refill() {
        if (reader.ReadLine() is not string next) {
            return false;
        }

        line++;
        Load(next);
        return true;
    }
}
