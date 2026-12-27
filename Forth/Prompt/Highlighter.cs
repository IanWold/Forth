using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

internal static partial class Highlighter {
    [GeneratedRegex("\"(?<item>[^\"]*)\"(?<more>\\s+\\.\\.\\.)?")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"^(?:\S+\s+(?=CONSTANT\s))?\S+\s+\S+\s+(?<effect>\([^)]*\))")]
    private static partial Regex Commented();

    [GeneratedRegex(@"(?:^|\s)(?:POSTPONE|\[COMPILE\])\s+;(?:\s|$)", RegexOptions.IgnoreCase)]
    private static partial Regex Closing();

    public static List<Mark> Scan(State state, string line, int cursor = -1, HashSet<string>? names = null) =>
        Scan(state, line, new Reading(names) { Compiling = state.IsCompiling }, cursor);

    public static List<Mark> Scan(State state, string line, Reading reading, int cursor = -1) {
        List<Mark> marks = [];

        if (reading.Radix == 0) {
            reading.Radix = state.Radix is > 0 and var current ? current : 10;
        }

        var index = reading.Open is { } open ? Resume(line, reading, open, Add) : 0;

        while (Next(line, ref index) is (int start, int end)) {
            var token = line[start..end];
            var flag = reading.Flag;

            reading.Flag = null;
            reading.Skip = null;

            if (reading.IsLocal(token) || state.Compiler.Definition?.TryGetLocal(token, out _) == true || reading.Names.Contains(token)) {
                Add(new(start, end, Role.Plain));
                continue;
            }

            if (!state.TryFind(token, out var word)) {
                var kind = Number.TryParse(token, reading.Radix, out var number, out _);
                var role = kind != NumberKind.None ? Role.Number
                    : end == cursor && Begins(state, token, reading) ? Role.Plain
                    : Role.Unknown;

                reading.Flag = kind == NumberKind.Cell ? (long)number : null;
                Add(new(start, end, role));
                continue;
            }

            var name = IsBuiltIn(word) ? word.Name.ToUpperInvariant() : "";
            var compiling = reading.Compiling;

            if (name == "\\") {
                Add(new(start, line.Length, Role.Comment));
                index = line.Length;
                continue;
            }

            if (name == "(") {
                index = Until(line, end + 1, ')', out var closed);
                Add(new(start, index, Role.Comment));

                if (!closed && reading.Lines) {
                    reading.Open = new("(", Role.Comment, ")", reading.Line, start + 1);
                }

                continue;
            }

            var items = Delimiter(word) is not null ? [] : reading.Parses?.Invoke(word) ?? Parsed(word);

            Add(new(start, end, word.Immediate ? Role.Immediate : Takes(word, items) ? Role.Parsing : Role.Plain, word));

            switch (name) {
                case "{:" or "LOCALS|":
                    var close = name == "{:" ? ":}" : "|";
                    var outputs = false;

                    if (!Locals(line, ref index, reading, close, ref outputs, Add) && reading.Lines) {
                        reading.Open = new(name, Role.Name, close, reading.Line, start + 1, outputs ? 1 : 0);
                    }

                    break;

                case "[DEFINED]" or "[UNDEFINED]":
                    if (Next(line, ref index) is (int at, int after)) {
                        var defined = state.TryFind(line.AsSpan(at, after - at), out _) || reading.Names.Contains(line[at..after]);

                        Add(new(at, after, Role.Name, Item: "name"));
                        reading.Flag = defined == (name == "[DEFINED]") ? -1 : 0;
                    }

                    break;

                case "[IF]":
                    if (reading.Skip ?? flag == 0) {
                        index = Skip(line, index, reading, new("[IF]", Role.Comment, "[THEN]", reading.Line, start + 1, Skipping: true, ToElse: true), Add);
                    }

                    break;

                case "[ELSE]":
                    if (reading.Skip ?? true) {
                        index = Skip(line, index, reading, new("[ELSE]", Role.Comment, "[THEN]", reading.Line, start + 1, Skipping: true), Add);
                    }

                    break;

                case "TRUE":
                    reading.Flag = -1;
                    break;

                case "FALSE":
                    reading.Flag = 0;
                    break;

                case "0=" or "NOT":
                    reading.Flag = flag is { } value ? value == 0 ? -1 : 0 : null;
                    break;

                case "INVERT":
                    reading.Flag = flag is { } bits ? ~bits : null;
                    break;

                case "HEX" when !compiling:
                    reading.Radix = 16;
                    break;

                case "DECIMAL" when !compiling:
                    reading.Radix = 10;
                    break;

                default:
                    if (!compiling || word.Immediate) {
                        index = Items(line, end, word, items, reading, Add);
                    }

                    break;
            }

            switch (name) {
                case ":" or ":NONAME" when !compiling:
                    reading.Compiling = true;
                    reading.Forget();
                    break;

                case ";" when compiling:
                    reading.Compiling = false;
                    reading.Forget();
                    break;

                case "[" when compiling:
                    reading.Compiling = false;
                    break;

                case "]" when !compiling:
                    reading.Compiling = true;
                    break;

                case "[:" when compiling:
                    reading.Enter();
                    break;

                case ";]" when compiling:
                    reading.Leave();
                    break;

                case "DOES>" when compiling:
                    reading.Forget();
                    break;

                case "" when compiling && Ends(word):
                    reading.Compiling = false;
                    reading.Forget();
                    break;
            }
        }

        return marks;

        void Add(Mark mark) {
            if (mark.End <= mark.Start) {
                return;
            }

            marks.Add(mark);
            reading.Marked?.Invoke(mark);
        }
    }

    public static string Paint(string text, IEnumerable<Mark> marks, bool unknown = true) {
        var builder = new StringBuilder();
        var at = 0;

        foreach (var mark in marks) {
            if (mark.Role == Role.Plain || mark.Role == Role.Unknown && !unknown) {
                continue;
            }

            builder.Append(text, at, mark.Start - at).Append(Theme.Paint(text[mark.Start..mark.End], mark.Role));
            at = mark.End;
        }

        return builder.Append(text, at, text.Length - at).ToString();
    }

    public static Func<string, string> Painter(State state) {
        if (!state.Output.IsStyled) {
            return line => line;
        }

        var reading = new Reading { Lines = true };

        return line => Paint(line, Scan(state, line, reading), unknown: false);
    }

    public static bool IsBuiltIn(Word word) =>
        Words.Dictionary.TryGetValue(word.Name, out var builtIn) && ReferenceEquals(builtIn, word);

    public static bool Ends(Word word) =>
        word.Immediate && !IsBuiltIn(word) && word.Source is { } source && Closing().IsMatch(source);

    public static string[] Parsed(Word word) {
        if (word.Name is "[']" or "[CHAR]" && IsBuiltIn(word)) {
            return ["name"];
        }

        var effect = Effect(word).AsSpan();
        effect = effect[..(effect.IndexOf("--") is >= 0 and var dashes ? dashes : effect.Length)];

        if (!effect.Contains('"')) {
            return [];
        }

        return [..
            Quoted().Matches(effect.ToString())
                .Select(match => match.Groups["more"].Success ? $"{match.Groups["item"].Value} ..." : match.Groups["item"].Value)
                .Where(item => item != "text")
        ];
    }

    public static string Effect(Word word) =>
        word.Description.Length > 0 ? FirstLine(word.Description).Trim().ToString()
        : word.Source is { } source && Commented().Match(source) is { Success: true } match ? Contract.Groups(source, match.Groups["effect"].Index)
        : "";

    public static bool Parses(Word word) =>
        Delimiter(word) is not null || Parsed(word).Length > 0 || IsBuiltIn(word) && word.Name.ToUpperInvariant() is "\\" or "(" or "{:" or "LOCALS|";

    private static bool Takes(Word word, string[] items) =>
        Delimiter(word) is null && items.Any(item => item != "digits");

    private static char? Delimiter(Word word) =>
        FirstLine(word.Description).Contains("\"text\"", StringComparison.Ordinal) && IsBuiltIn(word)
            ? word.Name switch {
                [.., '"'] => '"',
                [.., '('] => ')',
                "TESTING" => '\n',
                _ => null,
            }
            : null;

    private static ReadOnlySpan<char> FirstLine(string text) =>
        text.AsSpan(0, text.IndexOf('\n') is >= 0 and var end ? end : text.Length);

    private static int Items(string line, int end, Word word, string[] items, Reading reading, Action<Mark> add) {
        var index = end;

        if (Delimiter(word) is char delimiter) {
            if (delimiter == '\n') {
                add(new(end + 1, line.Length, Role.Comment));
                return line.Length;
            }

            index = Until(line, end + 1, delimiter, out _, escapes: word.Name == "S\\\"");
            add(new(end + 1, index, Role.Text));

            return index;
        }

        for (var i = 0; i < items.Length; i++) {
            var item = items[i];
            var from = index + 1;

            switch (item) {
                case "ccc<eol>" or "...":
                    add(new(from, line.Length, IsBuiltIn(word) ? Role.Comment : Role.Text, Item: item));
                    return line.Length;

                case ['c', 'c', 'c', '<', .. var inner, '>']:
                    index = Until(line, from, inner switch {
                        "quote" => '"',
                        "paren" => ')',
                        "space" or "spaces" => ' ',
                        [var single] => single,
                        _ => '\n',
                    }, out _);
                    add(new(from, index, Role.Text, Item: item));
                    break;

                case ['c', 'c', 'c', .. var closer] when closer.Length > 0 && !closer.Contains(' '):
                    while (Next(line, ref index) is (int start, int stop)) {
                        if (line.AsSpan(start, stop - start).SequenceEqual(closer)) {
                            add(new(from, stop, Role.Text, Item: item));
                            return stop;
                        }
                    }

                    add(new(from, line.Length, Role.Text, Item: item));

                    if (reading.Lines) {
                        reading.Open = new(word.Name, Role.Text, closer, reading.Line, end + 1);
                    }

                    return line.Length;

                case "digits":
                    if (Next(line, ref index) is (int digits, int after)) {
                        add(new(digits, after, Role.Number, Item: item));
                    }

                    break;

                case ['{', .., '}']:
                    var until = i + 1 < items.Length ? items[i + 1] : null;

                    for (var at = index; Next(line, ref at) is (int start, int stop) && line[start..stop] != until; index = at) {
                        add(new(start, stop, Role.Name, Item: item));
                    }

                    break;

                case [.., ' ', '.', '.', '.']:
                    while (Next(line, ref index) is (int start, int stop)) {
                        add(new(start, stop, Role.Name, Item: item[..^4]));
                    }

                    return index;

                default:
                    if (Next(line, ref index) is not (int named, int last)) {
                        return index;
                    }

                    if (reading.Learns) {
                        reading.Names.Add(line[named..last]);
                    }

                    add(new(named, last, Role.Name, Item: item));
                    break;
            }
        }

        return index;
    }

    private static int Resume(string line, Reading reading, Opening open, Action<Mark> add) {
        if (open.Skipping) {
            return Skip(line, 0, reading, open, add);
        }

        var index = 0;

        if (open.Role == Role.Name) {
            var outputs = open.Depth > 0;

            reading.Open = Locals(line, ref index, reading, open.Closer, ref outputs, add) ? null : open with { Depth = outputs ? 1 : 0 };

            return index;
        }

        if (open.Closer == ")") {
            index = Until(line, 0, ')', out var closed);

            if (closed) {
                reading.Open = null;
            }

            add(new(First(line), index, Role.Comment));

            return index;
        }

        while (Next(line, ref index) is (int start, int end)) {
            if (line.AsSpan(start, end - start).SequenceEqual(open.Closer)) {
                reading.Open = null;
                add(new(First(line), end, open.Role));

                return end;
            }
        }

        add(new(First(line), line.Length, open.Role));

        return line.Length;
    }

    private static bool Locals(string line, ref int index, Reading reading, string close, ref bool outputs, Action<Mark> add) {
        while (Next(line, ref index) is (int from, int to)) {
            var local = line[from..to];

            if (local == close) {
                add(new(from, to, Role.Plain));
                return true;
            }

            outputs |= local == "--";

            if (local is not ("|" or "--")) {
                if (!outputs) {
                    reading.AddLocal(local);
                }

                add(new(from, to, Role.Name, Item: "local"));
            }
        }

        return false;
    }

    private static int Skip(string line, int index, Reading reading, Opening opening, Action<Mark> add) {
        var depth = opening.Depth;
        var first = -1;
        var last = -1;

        while (Next(line, ref index) is (int start, int end)) {
            var token = line.AsSpan(start, end - start);
            var ends = token.Equals("[THEN]", StringComparison.OrdinalIgnoreCase) && depth-- == 0
                || token.Equals("[ELSE]", StringComparison.OrdinalIgnoreCase) && depth == 0 && opening.ToElse;

            if (ends) {
                reading.Open = null;

                if (first >= 0) {
                    add(new(first, last, Role.Comment));
                }

                add(new(start, end, Role.Immediate, Words.Dictionary[token.ToString()]));

                return end;
            }

            if (token.Equals("[IF]", StringComparison.OrdinalIgnoreCase)) {
                depth++;
            }

            first = first < 0 ? start : first;
            last = end;
        }

        reading.Open = reading.Lines ? opening with { Depth = depth } : null;

        if (first >= 0) {
            add(new(first, last, Role.Comment));
        }

        return line.Length;
    }

    private static int First(string line) {
        var index = 0;

        while (index < line.Length && line[index] <= ' ') {
            index++;
        }

        return index;
    }

    public static (int Start, int End)? Next(string line, ref int index) {
        while (index < line.Length && line[index] <= ' ') {
            index++;
        }

        if (index >= line.Length) {
            index = line.Length;
            return null;
        }

        var start = index;

        while (index < line.Length && line[index] > ' ') {
            index++;
        }

        return (start, index);
    }

    private static int Until(string line, int from, char delimiter, out bool closed, bool escapes = false) {
        closed = false;

        if (delimiter == '\n') {
            return line.Length;
        }

        for (var i = from; i < line.Length; i++) {
            if (escapes && line[i] == '\\') {
                i++;
            }
            else if (line[i] == delimiter) {
                closed = true;
                return i + 1;
            }
        }

        return line.Length;
    }

    private static bool Begins(State state, string prefix, Reading reading) =>
        state.Order.Any(list => state.Contents(list).Any(word => word.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        || reading.Names.Concat(state.Compiler.Definition?.Locals ?? []).Any(name => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
