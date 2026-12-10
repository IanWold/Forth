namespace Forth;

public class Output(TextWriter writer) {
    private bool atLineStart = true;

    public void Write(ReadOnlySpan<char> text) {
        if (text.IsEmpty) {
            return;
        }

        writer.Write(text);
        atLineStart = text[^1] == '\n';
    }

    public void WriteLine(string text = "") {
        writer.WriteLine(text);
        atLineStart = true;
    }

    public void EndLine() {
        if (!atLineStart) {
            WriteLine();
        }
    }

    public void MoveTo(int column, int row) {
        if (writer == Console.Out && !Console.IsOutputRedirected) {
            try {
                Console.SetCursorPosition(column, row);
            }
            catch (ArgumentOutOfRangeException) {
            }
        }

        atLineStart = column == 0;
    }

    public void Clear() {
        if (writer == Console.Out && !Console.IsOutputRedirected) {
            Console.Clear();
        }

        atLineStart = true;
    }
}
