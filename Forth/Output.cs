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

    public void WriteSpaces(long count) {
        Span<char> spaces = stackalloc char[64];
        
        spaces.Fill(' ');

        for (; count > 0; count -= spaces.Length) {
            Write(spaces[..(int)Math.Min(count, spaces.Length)]);
        }
    }

    public void Flush() =>
        writer.Flush();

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
