namespace Forth;

internal class LibrarySource(Library library) : Source {
    private readonly string[] lines = library.Text.Split('\n');
    private int line;

    public override long Id => -1;
    public override int Line => line;

    public override bool Refill() {
        if (line == lines.Length) {
            return false;
        }

        Load(lines[line++]);

        return true;
    }
}
