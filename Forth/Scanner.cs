using System.Text.RegularExpressions;

namespace Forth;

public class Scanner(string text, long length) {
    private static readonly Dictionary<string, object> Patterns = new(StringComparer.Ordinal);

    private int lineIndex;
    private long line = 1;
    private int lineStart;

    public string Text { get; } = text;
    public long Length { get; } = length;
    public int Index { get; private set; }
    public long Position { get; private set; }

    public static Regex Pattern(string pattern) {
        lock (Patterns) {
            if (Patterns.TryGetValue(pattern, out var found)) {
                return (Regex)found;
            }

            _ = new Regex(pattern);

            if (Patterns.Count >= 64) {
                Patterns.Clear();
            }

            var regex = new Regex($@"\G(?:{pattern})");
            Patterns[pattern] = regex;

            return regex;
        }
    }

    public void Advance(int length) {
        var end = Index + length;

        if (end < Text.Length && char.IsLowSurrogate(Text[end])) {
            end++;
        }

        Position += Cells(Index, end);
        Index = end;
    }

    public void Seek(long position) {
        if (Text.Length == Length) {
            Index = (int)position;
            Position = position;
            
            return;
        }

        for (; Position < position; Position++) {
            Index += char.IsHighSurrogate(Text[Index]) ? 2 : 1;
        }

        for (; Position > position; Position--) {
            Index -= char.IsLowSurrogate(Text[Index - 1]) ? 2 : 1;
        }
    }

    public (long Line, long Column) Locate() {
        if (Index < lineIndex) {
            (lineIndex, line, lineStart) = (0, 1, 0);
        }

        var passed = Text.AsSpan(lineIndex, Index - lineIndex);
        var breaks = passed.Count('\n');

        if (breaks > 0) {
            line += breaks;
            lineStart = lineIndex + passed.LastIndexOf('\n') + 1;
        }

        lineIndex = Index;

        return (line, 1 + Cells(lineStart, Index));
    }

    private long Cells(int start, int end) {
        if (Text.Length == Length) {
            return end - start;
        }

        var cells = 0L;

        for (var i = start; i < end; i++) {
            cells += char.IsLowSurrogate(Text[i]) ? 0 : 1;
        }

        return cells;
    }
}
