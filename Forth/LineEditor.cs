using System.Globalization;
using System.Text;

namespace Forth;

public record Candidate(string Text, string Note = "", bool Finished = true);

public record Completion(int Start, IReadOnlyList<Candidate> Candidates);

public record Background(string Printed, bool Busy, bool Interrupted);

public class LineEditor(ITerminal terminal, Func<string, int, Completion> complete, Func<Background>? idle = null) {
    private readonly List<string> history = [];
    private string line = "";
    private int cursor;
    private int row;

    public string? ReadLine(out bool interrupted) {
        line = "";
        cursor = 0;
        row = 0;
        interrupted = false;

        var browsing = history.Count;
        var draft = "";

        terminal.Begin();

        try {
            while (true) {
                while (idle is not null && !terminal.KeyAvailable) {
                    var (printed, busy, stopped) = idle();

                    if (printed.Length > 0) {
                        Interject(printed);
                    }

                    if (stopped) {
                        return Cancel(out interrupted);
                    }

                    if (!busy) {
                        break;
                    }
                }

                var key = terminal.ReadKey();

                switch (key) {
                    case { Key: ConsoleKey.Enter } or { KeyChar: '\r' or '\n' }:
                        MoveToEnd();

                        if (!string.IsNullOrWhiteSpace(line) && (history.Count == 0 || history[^1] != line)) {
                            history.Add(line);
                        }

                        return line;

                    case { KeyChar: '\x03' }:
                        return Cancel(out interrupted);

                    case { KeyChar: '\x04' } when line.Length == 0:
                        return null;

                    case { KeyChar: '\x04' } or { Key: ConsoleKey.Delete }:
                        line = line.Remove(cursor, Next(line, cursor) - cursor);
                        break;

                    case { Key: ConsoleKey.Tab } or { KeyChar: '\t' } when !terminal.KeyAvailable:
                        Complete();
                        break;

                    case { Key: ConsoleKey.Backspace } or { KeyChar: '\b' or '\x7f' }:
                        Remove(Previous(line, cursor));
                        break;

                    case { KeyChar: '\x17' }:
                        Remove(WordStart(cursor));
                        break;

                    case { KeyChar: '\x15' }:
                        Remove(0);
                        break;

                    case { KeyChar: '\x0b' }:
                        line = line[..cursor];
                        break;

                    case { Key: ConsoleKey.LeftArrow, Modifiers: ConsoleModifiers.Control }:
                        cursor = WordStart(cursor);
                        break;

                    case { Key: ConsoleKey.RightArrow, Modifiers: ConsoleModifiers.Control }:
                        cursor = WordEnd(cursor);
                        break;

                    case { Key: ConsoleKey.LeftArrow }:
                        cursor = Previous(line, cursor);
                        break;

                    case { Key: ConsoleKey.RightArrow }:
                        cursor = Next(line, cursor);
                        break;

                    case { Key: ConsoleKey.Home } or { KeyChar: '\x01' }:
                        cursor = 0;
                        break;

                    case { Key: ConsoleKey.End } or { KeyChar: '\x05' }:
                        cursor = line.Length;
                        break;

                    case { Key: ConsoleKey.UpArrow } when browsing > 0:
                        if (browsing == history.Count) {
                            draft = line;
                        }

                        Recall(history[--browsing]);
                        break;

                    case { Key: ConsoleKey.DownArrow } when browsing < history.Count:
                        Recall(++browsing == history.Count ? draft : history[browsing]);
                        break;

                    case { Modifiers: var modifiers } when modifiers.HasFlag(ConsoleModifiers.Alt) && !modifiers.HasFlag(ConsoleModifiers.Control):
                        break;

                    case { KeyChar: >= ' ' and not '\x7f' or '\t' }:
                        line = line.Insert(cursor, key.KeyChar.ToString());
                        cursor++;
                        break;
                }

                if (!terminal.KeyAvailable) {
                    Render();
                }
            }
        }
        finally {
            terminal.End();
        }
    }

    public static string[] Point(string line, int start, int columns, bool repeat) {
        start = Math.Clamp(start, 0, line.Length);
        var end = start;

        while (end < line.Length && line[end] > ' ') {
            end++;
        }

        if (line.AsSpan().Trim().Length == end - start) {
            return [];
        }

        var room = Math.Max(columns - 7, 10);
        var from = 0;
        var to = line.Length;

        while (Width(line, from, to) > room) {
            if (Width(line, from, start) > room / 2) {
                from = Next(line, from);
            }
            else {
                to = Previous(line, to);
            }
        }

        var before = from > 0 ? "..." : "";
        var after = to < line.Length ? "..." : "";
        var caret = new string(' ', before.Length + Width(line, from, start)) + new string('^', Math.Max(1, Width(line, start, Math.Min(end, to))));

        return repeat || before.Length > 0 || after.Length > 0 ? [before + line[from..to].Replace('\t', ' ') + after, caret] : [caret];
    }

    public static int Width(string text, int from, int to) {
        var width = 0;

        for (var i = from; i < to; i = Next(text, i)) {
            width += Rune.TryGetRuneAt(text, i, out var rune) && IsWide(rune.Value) ? 2 : 1;
        }

        return width;
    }

    private void Render() {
        var columns = terminal.Width;
        var total = Width(line, 0, line.Length);
        var at = Width(line, 0, cursor);
        var output = new StringBuilder("\r");

        if (row > 0) {
            output.Append($"\e[{row}A");
        }

        output.Append("\e[J").Append(line.Replace('\t', ' '));

        if (total > 0 && total % columns == 0) {
            output.Append("\r\n");
        }

        var end = total / columns;
        row = at / columns;

        if (end > row) {
            output.Append($"\e[{end - row}A");
        }

        output.Append('\r');

        if (at % columns > 0) {
            output.Append($"\e[{at % columns}C");
        }

        terminal.Write(output.ToString());
    }

    private void MoveToEnd() {
        cursor = line.Length;
        Render();
    }

    private string? Cancel(out bool interrupted) {
        MoveToEnd();
        terminal.Write("^C");
        interrupted = true;
        return null;
    }

    private void Interject(string text) {
        var output = new StringBuilder("\r");

        if (row > 0) {
            output.Append($"\e[{row}A");
        }

        output.Append("\e[J").Append(text.ReplaceLineEndings("\r\n"));

        if (!text.EndsWith('\n')) {
            output.Append("\r\n");
        }

        row = 0;
        
        terminal.Write(output.ToString());
        Render();
    }

    private void Complete() {
        var (start, candidates) = complete(line, cursor);

        if (candidates.Count == 0) {
            return;
        }

        var common = candidates[0].Text;

        foreach (var candidate in candidates) {
            var length = 0;
            
            while (length < common.Length && length < candidate.Text.Length && common[length] == candidate.Text[length]) {
                length++;
            }

            common = common[..length];
        }

        if (candidates is [var only]) {
            Replace(start, only.Finished && (cursor == line.Length || line[cursor] > ' ') ? $"{only.Text} " : only.Text);
        }
        else if (common.Length > cursor - start) {
            Replace(start, common);
        }
        else {
            List(candidates);
        }
    }

    private void List(IReadOnlyList<Candidate> candidates) {
        var limit = Math.Max(terminal.Height - 3, 5);
        var shown = candidates.Count > limit ? limit - 1 : candidates.Count;
        var widest = candidates.Take(shown).Max(candidate => candidate.Text.Length);
        var total = Width(line, 0, line.Length);
        var output = new StringBuilder(total > 0 && total % terminal.Width == 0 ? "" : "\r\n");

        foreach (var candidate in candidates.Take(shown)) {
            output.Append($"{candidate.Text.PadRight(widest)}  {candidate.Note}".TrimEnd()).Append("\r\n");
        }

        if (shown < candidates.Count) {
            output.Append($"...and {candidates.Count - shown} more\r\n");
        }

        var position = cursor;

        MoveToEnd();
        terminal.Write(output.ToString());

        row = 0;
        cursor = position;
    }

    private void Replace(int start, string text) {
        line = line[..start] + text + line[cursor..];
        cursor = start + text.Length;
    }

    private void Remove(int start) {
        line = line.Remove(start, cursor - start);
        cursor = start;
    }

    private void Recall(string text) {
        line = text;
        cursor = line.Length;
    }

    private int WordStart(int index) {
        while (index > 0 && line[index - 1] <= ' ') {
            index--;
        }

        while (index > 0 && line[index - 1] > ' ') {
            index--;
        }

        return index;
    }

    private int WordEnd(int index) {
        while (index < line.Length && line[index] <= ' ') {
            index++;
        }

        while (index < line.Length && line[index] > ' ') {
            index++;
        }

        return index;
    }

    private static int Next(string text, int index) =>
        index < text.Length ? index + StringInfo.GetNextTextElementLength(text, index) : index;

    private static int Previous(string text, int index) {
        var previous = 0;

        for (var i = 0; i < index; i = Next(text, i)) {
            previous = i;
        }

        return previous;
    }

    private static bool IsWide(int value) =>
        value is >= 0x1100 and <= 0x115F
            or >= 0x2E80 and <= 0xA4CF and not 0x303F
            or >= 0xAC00 and <= 0xD7A3
            or >= 0xF900 and <= 0xFAFF
            or >= 0xFE30 and <= 0xFE4F
            or >= 0xFF00 and <= 0xFF60
            or >= 0xFFE0 and <= 0xFFE6
            or >= 0x1F300 and <= 0x1F64F
            or >= 0x1F900 and <= 0x1F9FF
            or >= 0x20000 and <= 0x3FFFD;
}
