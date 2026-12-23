namespace Forth;

internal class UserSource(Func<string?> read) : Source {
    private int line;

    public override long Id => 0;
    public override int Line => line;

    public void Enter(string text) {
        line++;
        Load(text);
    }

    public override bool Refill() {
        if (read() is not string text) {
            return false;
        }

        Enter(text);
        return true;
    }
}
