using System.Text;

namespace Forth;

public class Output(TextWriter writer, bool terminal = false) {
    private class Indenter : TextWriter {
        private readonly TextWriter inner;
        private bool lineStart = true;

        public Indenter(TextWriter inner, string margin) {
            this.inner = inner;
            Margin = margin;
            NewLine = inner.NewLine;
        }

        public string Margin { get; }

        public override Encoding Encoding => inner.Encoding;

        public override void Write(char value) {
            if (lineStart && value is not ('\n' or '\r')) {
                inner.Write(Margin);
                lineStart = false;
            }

            inner.Write(value);

            if (value is '\n' or '\r') {
                lineStart = true;
            }
        }

        public override void Flush() =>
            inner.Flush();
    }
    
    private readonly TextWriter original = writer;
    private TextWriter target = writer;
    private Position position = Position.LineStart;
    private Indenter? indenter;
    private bool styled;
    private bool hidden;
    private bool guarded;

    private enum Position {
        Marked,
        LineStart,
        MidLine,
    }

    public bool IsConsole => Direct && original == Console.Out && !Console.IsOutputRedirected;
    public bool IsMarked => position == Position.Marked;
    public bool IsTerminal => Direct && (terminal || IsConsole && Theme.Escapes);
    public bool IsStyled => IsTerminal && Theme.Enabled;
    public string Margin => indenter is not null && target == indenter ? indenter.Margin : "";

    private bool Direct => target == original || target == indenter;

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

    public void WriteWrapped(string text, Func<string, string>? paint = null) {
        if (!IsConsole && paint is null) {
            WriteLine(text);
            return;
        }

        var width = IsConsole && Console.WindowWidth is > 1 and var columns ? Math.Max(columns - 1 - Margin.Length, 20) : int.MaxValue;
        paint ??= line => line;

        foreach (var line in text.ReplaceLineEndings("\n").Split('\n')) {
            var rest = line;

            while (rest.Length > width && !rest.StartsWith(' ') && rest.LastIndexOf(' ', width) is > 0 and var end) {
                WriteLine(paint(rest[..end]));
                rest = rest[(end + 1)..];
            }

            WriteLine(paint(rest));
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
        target = (TextWriter?)indenter ?? original;

    public void Mark() =>
        position = Position.Marked;

    public void Indent(string by) {
        var direct = Direct;

        indenter = by.Length > 0 ? new(original, by) : null;

        if (direct) {
            target = (TextWriter?)indenter ?? original;
        }
    }

    public void EndLine() {
        if (position == Position.MidLine) {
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

        StopIndenting();
        position = column == 0 ? Position.LineStart : Position.MidLine;
    }

    public void Style(string codes) {
        if (IsStyled) {
            target.Write($"\e[{codes}m");

            styled = codes != "0";
            
            Guard();
        }
    }

    public void Control(string sequence, bool moves = false) {
        if (!IsTerminal) {
            return;
        }

        if (moves) {
            StopIndenting();
            position = Position.MidLine;
        }

        target.Write(sequence);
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

        StopIndenting();
        position = Position.LineStart;
    }

    private void StopIndenting() {
        if (target == indenter) {
            target = original;
        }

        indenter = null;
    }
}
