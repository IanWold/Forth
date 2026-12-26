using System.Globalization;
using System.Text;

namespace Forth;

internal class Output(TextWriter writer, bool terminal = false) {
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
    private bool alternate;
    private bool guarded;

    private enum Position {
        Marked,
        LineStart,
        MidLine,
    }

    public Job? Job { get; set; }
    public Job? Lost { get; set; }
    public Action? Losing { get; set; }
    public Stream? Raw { get; init; }
    public TextWriter Writer => original;
    public bool IsConsole => Direct && OnConsole;
    public bool IsStandard => Direct && (Raw is not null || original == Console.Out);
    public bool IsMarked => position == Position.Marked;
    public bool IsTerminal => Direct && (terminal || IsConsole && Theme.Escapes);
    public bool IsStyled => IsTerminal && Theme.Enabled;
    public string Margin => indenter is not null && target == indenter ? indenter.Margin : "";

    private bool Direct => Job?.Redirect is null && (target == original || target == indenter);

    private bool OnConsole => original == Console.Out && !Console.IsOutputRedirected;

    private bool OnTerminal => terminal || OnConsole;

    public static int Columns(int code) =>
        code is >= 0x1100 and <= 0x115F
            or >= 0x2E80 and <= 0xA4CF and not 0x303F
            or >= 0xAC00 and <= 0xD7A3
            or >= 0xF900 and <= 0xFAFF
            or >= 0xFE30 and <= 0xFE4F
            or >= 0xFF00 and <= 0xFF60
            or >= 0xFFE0 and <= 0xFFE6
            or >= 0x1F300 and <= 0x1F64F
            or >= 0x1F900 and <= 0x1F9FF
            or >= 0x20000 and <= 0x3FFFD
            ? 2
            : 1;

    public static int Columns(ReadOnlySpan<char> text) {
        var columns = 0;

        while (!text.IsEmpty) {
            Rune.DecodeFromUtf16(text, out var rune, out _);
            columns += Columns(rune.Value);
            text = text[StringInfo.GetNextTextElementLength(text)..];
        }

        return columns;
    }

    public void Write(ReadOnlySpan<char> text) {
        if (Job?.Escaper is { } escaper) {
            escaper.Take(text);
            return;
        }

        Send(text);
    }

    public void Send(ReadOnlySpan<char> text) {
        if (Job?.Redirect is { } redirect) {
            redirect.Write(text);
            return;
        }

        WriteStandard(text);
    }

    public void WriteStandard(ReadOnlySpan<char> text) {
        if (text.IsEmpty) {
            return;
        }

        target.Write(text);
        position = text[^1] == '\n' ? Position.LineStart : Position.MidLine;
    }

    public bool WriteRaw(ReadOnlySpan<byte> bytes) {
        if (Raw is not { } raw || target != original) {
            return false;
        }

        target.Flush();
        raw.Write(bytes);
        raw.Flush();

        if (!bytes.IsEmpty) {
            position = bytes[^1] == '\n' ? Position.LineStart : Position.MidLine;
        }

        return true;
    }

    public void WriteLine(string text = "") {
        if (Job?.Escaper is { } escaper) {
            escaper.Take(text);
            escaper.Take("\n");
            
            return;
        }

        if (Job?.Redirect is { } redirect) {
            redirect.Write(text);
            redirect.Write("\n");
            return;
        }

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

    public bool Closed { get; private set; }

    public void Lose() {
        Closed = true;
        Lost = Job;
        Losing?.Invoke();
    }

    public bool TakeLost(Job job) {
        if (Lost != job) {
            return false;
        }

        Lost = null;
        return true;
    }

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
        Job?.Escaper?.Flush();

        if (Job?.Redirect is { } redirect) {
            redirect.EndLine();
            return;
        }

        EndStandardLine();
    }

    public void EndStandardLine() {
        if (position == Position.MidLine) {
            target.WriteLine();
            position = Position.LineStart;
        }
    }

    public void EndLastLine() {
        if (OnTerminal) {
            EndLine();
        }
    }

    public void EndLineBefore(TextWriter messages) {
        if (OnTerminal || messages == original) {
            EndStandardLine();
        }

        Flush();
    }

    public void MoveTo(int column, int row) {
        if (Job?.Redirect is not null) {
            return;
        }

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

    public void ShowAlternate(bool show) {
        if (IsTerminal) {
            target.Write(show ? "\e[?1049h" : "\e[?1049l");

            alternate = show;

            Guard();
        }
    }

    public void RestoreTerminal() {
        if (!styled && !hidden && !alternate) {
            return;
        }

        original.Write($"{(styled ? "\e[0m" : "")}{(alternate ? "\e[?1049l" : "")}{(hidden ? "\e[?25h" : "")}");
        original.Flush();

        styled = hidden = alternate = false;
    }

    private void Guard() {
        if (!guarded && IsConsole) {
            guarded = true;
            Console.CancelKeyPress += (_, _) => RestoreTerminal();
        }
    }

    public void Clear() {
        if (Job?.Redirect is not null) {
            return;
        }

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
