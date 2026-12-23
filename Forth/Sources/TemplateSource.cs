namespace Forth;

internal class TemplateSource : Source {
    private string[] lines = [];
    private int index;
    private int first;

    public override long Id => -1;
    public override int Line => first + index;

    public void Serve(string code, int line) {
        lines = code.Split('\n');
        index = 0;
        first = line;

        Load(lines[0]);
    }

    public override bool Refill() {
        if (index + 1 >= lines.Length) {
            return false;
        }

        Load(lines[++index]);
        
        return true;
    }
}
