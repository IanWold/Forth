namespace Forth;

public class Output(TextWriter writer, bool terminal = false) {
    private static readonly Lazy<bool> Escapes = new(ConsoleTerminal.EnableEscapes);

    private readonly TextWriter original = writer;
    private TextWriter target = writer;
    private Position position = Position.LineStart;
    private bool styled;
    private bool hidden;
    private bool guarded;

    private enum Position {
        Marked,
        LineStart,
        MidLine,
    }

    public bool IsConsole => target == Console.Out && !Console.IsOutputRedirected;
    public bool IsMarked => position == Position.Marked;
    public bool IsTerminal => target == original && (terminal || IsConsole && Escapes.Value);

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

    public void Style(string codes) {
        if (IsTerminal && Environment.GetEnvironmentVariable("NO_COLOR") is null or "") {
            target.Write($"\e[{codes}m");

            styled = codes != "0";
            
            Guard();
        }
    }

    public void Control(string sequence, bool moves = false) {
        if (!IsTerminal) {
            return;
        }

        target.Write(sequence);

        if (moves) {
            position = Position.MidLine;
        }
    }

    public void ShowCursor(bool show) {
        if (IsTerminal) {
            target.Write(show ? "\e[?25h" : "\e[?25l");

            hidden = !show;

            Guard();
        }
    }

    public void RestoreTerminal() {
        if (!styled && !hidden) {
            return;
        }

        original.Write($"{(styled ? "\e[0m" : "")}{(hidden ? "\e[?25h" : "")}");
        original.Flush();

        styled = hidden = false;
    }

    private void Guard() {
        if (!guarded && IsConsole) {
            guarded = true;
            Console.CancelKeyPress += (_, _) => RestoreTerminal();
        }
    }

    public void Clear() {
        if (IsConsole) {
            Console.Clear();
        }

        position = Position.LineStart;
    }
}
