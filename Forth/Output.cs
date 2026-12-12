namespace Forth;

public class Output(TextWriter writer) {
    private readonly TextWriter original = writer;
    private TextWriter target = writer;
    private Position position = Position.LineStart;

    private enum Position {
        Marked,
        LineStart,
        MidLine,
    }

    public bool IsConsole => target == Console.Out && !Console.IsOutputRedirected;
    public bool IsMarked => position == Position.Marked;

    public void Write(ReadOnlySpan<char> text) {
        if (text.IsEmpty) {
            return;
        }

        target.Write(text);
        position = text[^1] == '\n' ? Position.LineStart : Position.MidLine;
    }

    public void WriteLine(string text = "") {
        target.WriteLine(text);
        position = Position.LineStart;
    }

    public void WriteWrapped(string text) {
        if (!IsConsole) {
            WriteLine(text);
            return;
        }

        var width = Console.WindowWidth is > 1 and var columns ? columns - 1 : int.MaxValue;

        foreach (var line in text.ReplaceLineEndings("\n").Split('\n')) {
            var rest = line;

            while (rest.Length > width && !rest.StartsWith(' ') && rest.LastIndexOf(' ', width) is > 0 and var end) {
                WriteLine(rest[..end]);
                rest = rest[(end + 1)..];
            }

            WriteLine(rest);
        }
    }

    public void WriteSpaces(long count) {
        Span<char> spaces = stackalloc char[64];

        spaces.Fill(' ');

        for (; count > 0; count -= spaces.Length) {
            Write(spaces[..(int)Math.Min(count, spaces.Length)]);
        }
    }

    public void Flush() =>
        target.Flush();

    public void Divert(TextWriter to) =>
        target = to;

    public void Restore() =>
        target = original;

    public void Mark() =>
        position = Position.Marked;

    public void EndLine() {
        if (position != Position.LineStart) {
            WriteLine();
        }
    }

    public void MoveTo(int column, int row) {
        if (IsConsole) {
            try {
                Console.SetCursorPosition(column, row);
            }
            catch (ArgumentOutOfRangeException) {
            }
        }

        position = column == 0 ? Position.LineStart : Position.MidLine;
    }

    public void Clear() {
        if (IsConsole) {
            Console.Clear();
        }

        position = Position.LineStart;
    }
}
