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

    public void WriteWrapped(string text) {
        if (writer != Console.Out || Console.IsOutputRedirected) {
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
