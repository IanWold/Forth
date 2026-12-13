using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

public record Candidate(string Text, string Note = "", bool Finished = true);

public record Completion(int Start, IReadOnlyList<Candidate> Candidates);

public record Background(string Printed, bool Busy, bool Interrupted);

public record Annotation(IReadOnlyList<Mark> Marks, string Hint);

public partial class LineEditor(ITerminal terminal, Func<string, int, Completion> complete, Func<Background>? idle = null, Func<string, int, Annotation>? annotate = null) {
    private class Menu(int start, string typed, IReadOnlyList<Candidate> candidates) {
        public int Start { get; } = start;
        public string Typed { get; } = typed;
        public IReadOnlyList<Candidate> Candidates { get; } = candidates;
        public int Selected { get; set; } = -1;
        public int First { get; set; }
    }

    private const int MenuRows = 10;
    private const int MenuWidest = 24;

    private readonly List<string> history = [];
    private string line = "";
    private int cursor;
    private int row;
    private Menu? menu;

    public (string Text, Role Role) Prompt { get; set; } = ("", Role.Plain);

    public string Header { get; set; } = "";

    public string? ReadLine(out bool interrupted) {
        line = "";
        cursor = 0;
        row = 0;
        menu = null;
        interrupted = false;

        var browsing = history.Count;
        var draft = "";

        terminal.Begin();

        try {
            terminal.Write(Top());
            Render();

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
                var narrowing = menu is { Selected: < 0 };

                if (menu is not null && Choose(key)) {
                    if (!terminal.KeyAvailable) {
                        Render();
                    }

                    continue;
                }

                var before = line;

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

                if (narrowing && line != before) {
                    var (start, candidates) = complete(line, cursor);
                    menu = candidates.Count > 0 ? new(start, line[start..cursor], candidates) : null;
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

    private void Render(bool final = false) {
        var columns = terminal.Width;
        var gutter = Width(Prompt.Text, 0, Prompt.Text.Length);
        var total = gutter + Width(line, 0, line.Length);
        var at = gutter + Width(line, 0, cursor);
        var colors = terminal.Colors;
        var annotation = annotate?.Invoke(line, final ? -1 : cursor);
        var text = line.Replace('\t', ' ');
        var output = new StringBuilder("\r");

        if (row > 0) {
            output.Append($"\e[{row}A");
        }

        output.Append("\e[J").Append(Theme.Paint(Prompt.Text, Prompt.Role, colors)).Append(colors && annotation is not null ? Highlighter.Paint(text, annotation.Marks) : text);

        if (total > 0 && total % columns == 0) {
            output.Append("\r\n");
        }

        var end = total / columns;
        var footer = final ? [] : Footer(columns - 1 - gutter, terminal.Height - end - 1, annotation?.Hint ?? "", colors);

        foreach (var below in footer) {
            output.Append("\r\n").Append(' ', gutter).Append(below);
        }

        row = at / columns;

        if (end + footer.Count > row) {
            output.Append($"\e[{end + footer.Count - row}A");
        }

        output.Append('\r');

        if (at % columns > 0) {
            output.Append($"\e[{at % columns}C");
        }

        terminal.Write(output.ToString());
    }

    private List<string> Footer(int width, int room, string hint, bool colors) {
        if (room <= 0 || width < 8) {
            return [];
        }

        if (menu is null) {
            return hint.Length > 0 ? [Theme.Paint(Fit(hint, width), Role.Faint, colors)] : [];
        }

        var candidates = menu.Candidates;
        var limit = Math.Min(MenuRows, room);
        var shown = candidates.Count <= limit ? candidates.Count : limit - 1;

        if (shown <= 0) {
            return [];
        }

        if (menu.Selected >= 0 && menu.Selected < menu.First) {
            menu.First = menu.Selected;
        }
        else if (menu.Selected >= menu.First + shown) {
            menu.First = menu.Selected - shown + 1;
        }

        var widest = Math.Min(candidates.Max(candidate => Width(candidate.Text, 0, candidate.Text.Length)), MenuWidest);
        List<string> rows = [];

        for (var i = menu.First; i < menu.First + shown; i++) {
            var candidate = candidates[i];
            var name = $"{(i == menu.Selected ? '›' : ' ')} {candidate.Text}{new string(' ', Math.Max(widest - Width(candidate.Text, 0, candidate.Text.Length), 0))}";
            var entry = Fit($"{name}  {candidate.Note}".TrimEnd(), width);

            rows.Add(i == menu.Selected ? Theme.Paint(entry, Role.Selected, colors)
                : entry.Length > name.Length ? entry[..name.Length] + Theme.Paint(entry[name.Length..], Role.Faint, colors)
                : entry);
        }

        if (shown < candidates.Count) {
            rows.Add(Theme.Paint(Fit($"  {menu.First + 1}-{menu.First + shown} of {candidates.Count}", width), Role.Faint, colors));
        }

        return rows;
    }

    private static string Fit(string text, int width) {
        if (Width(text, 0, text.Length) <= width) {
            return text;
        }

        var end = 0;

        while (Next(text, end) is var next && next < text.Length && Width(text, 0, next) <= width - 3) {
            end = next;
        }

        return $"{text[..end]}...";
    }

    private void MoveToEnd() {
        cursor = line.Length;
        Render(final: true);
    }

    private string? Cancel(out bool interrupted) {
        menu = null;
        MoveToEnd();
        terminal.Write("^C");
        interrupted = true;
        return null;
    }

    private void Interject(string text) {
        var output = new StringBuilder("\r");
        var up = row + HeaderRows();

        if (up > 0) {
            output.Append($"\e[{up}A");
        }

        output.Append("\e[J").Append(text.ReplaceLineEndings("\r\n"));

        if (!text.EndsWith('\n')) {
            output.Append("\r\n");
        }

        output.Append(Top());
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
            Replace(start, Insertion(only));
        }
        else if (common.Length > cursor - start) {
            Replace(start, common);
        }
        else {
            menu = new(start, line[start..cursor], candidates);
        }
    }

    private bool Choose(ConsoleKeyInfo key) {
        var open = menu!;
        var count = open.Candidates.Count;

        switch (key) {
            case { Key: ConsoleKey.Tab, Modifiers: ConsoleModifiers.Shift } or { Key: ConsoleKey.UpArrow } when !terminal.KeyAvailable:
                Select(open.Selected < 0 ? count - 1 : (open.Selected + count - 1) % count);
                return true;

            case { Key: ConsoleKey.Tab } or { KeyChar: '\t' } when !terminal.KeyAvailable && count == 1:
                Replace(open.Start, Insertion(open.Candidates[0]));
                menu = null;
                return true;

            case { Key: ConsoleKey.Tab } or { KeyChar: '\t' } or { Key: ConsoleKey.DownArrow } when !terminal.KeyAvailable:
                Select((open.Selected + 1) % count);
                return true;

            case { Key: ConsoleKey.Enter } or { KeyChar: '\r' or '\n' } when open.Selected >= 0:
                Replace(open.Start, Insertion(open.Candidates[open.Selected]));
                menu = null;
                return true;

            case { Key: ConsoleKey.Escape }:
                Replace(open.Start, open.Typed);
                menu = null;
                return true;

            default:
                menu = null;
                return false;
        }

        void Select(int index) {
            open.Selected = index;
            Replace(open.Start, open.Candidates[index].Text);
        }
    }

    private string Insertion(Candidate candidate) =>
        candidate.Finished && (cursor == line.Length || line[cursor] > ' ') ? $"{candidate.Text} " : candidate.Text;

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

    private string Top() =>
        Header.Length > 0 ? $"\r{Header}\r\n" : "";

    private int HeaderRows() {
        if (Header.Length == 0) {
            return 0;
        }

        var plain = StyleCodes().Replace(Header, "");

        return Math.Max(1, (Width(plain, 0, plain.Length) + terminal.Width - 1) / terminal.Width);
    }

    [GeneratedRegex(@"\e\[[\d;]*m")]
    private static partial Regex StyleCodes();
}
