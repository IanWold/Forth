using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

public record Mark(int Start, int End, Role Role, Word? Word = null);

public static partial class Highlighter {
    [GeneratedRegex("\"(?<item>[^\"]*)\"")]
    private static partial Regex Quoted();
    
    public static List<Mark> Scan(State state, string line, int cursor = -1, HashSet<string>? names = null) {
        List<Mark> marks = [];
        names ??= [with(StringComparer.OrdinalIgnoreCase)];
        var radix = state.Radix is > 0 and var current ? current : 10;
        var index = 0;

        while (Next(line, ref index) is (int start, int end)) {
            var token = line[start..end];

            if (names.Contains(token) || state.Definition?.TryGetLocal(token, out _) == true) {
                marks.Add(new(start, end, Role.Plain));
                continue;
            }

            if (!state.TryFind(token, out var word)) {
                var role = Number.TryParse(token, radix, out _, out _) != NumberKind.None ? Role.Number
                    : end == cursor && Begins(state, token, names) ? Role.Plain
                    : Role.Unknown;

                marks.Add(new(start, end, role));
                continue;
            }

            var parsed = Parsed(word);
            var takesName = word.Name is not [.., '"' or '('] && parsed.Any(item => item != "digits");

            marks.Add(new(start, end, word.Immediate ? Role.Immediate : takesName ? Role.Parsing : Role.Plain, word));

            switch (word.Name) {
                case "HEX":
                    radix = 16;
                    break;

                case "DECIMAL":
                    radix = 10;
                    break;

                case "\\":
                    marks[^1] = new(start, line.Length, Role.Comment);
                    index = line.Length;
                    break;

                case "(":
                    index = Until(line, end, ')');
                    marks[^1] = new(start, index, Role.Comment);
                    break;

                case "{:" or "LOCALS|":
                    var close = word.Name == "{:" ? ":}" : "|";

                    while (Next(line, ref index) is (int from, int to)) {
                        var local = line[from..to];

                        if (local == close) {
                            marks.Add(new(from, to, Role.Plain));
                            break;
                        }

                        if (local is not ("|" or "--")) {
                            names.Add(local);
                            marks.Add(new(from, to, Role.Name));
                        }
                    }

                    break;

                case [.., '"' or '(']:
                    index = Until(line, end, word.Name[^1] == '(' ? ')' : '"', escapes: word.Name == "S\\\"");

                    if (index > end + 1) {
                        marks.Add(new(end + 1, index, Role.Text));
                    }

                    break;

                default:
                    foreach (var item in parsed) {
                        if (Next(line, ref index) is not (int from, int to)) {
                            break;
                        }

                        if (item == "digits") {
                            marks.Add(new(from, to, Role.Number));
                            continue;
                        }

                        names.Add(line[from..to]);
                        marks.Add(new(from, to, Role.Name));
                    }

                    break;
            }
        }

        return marks;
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

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        return line => Paint(line, Scan(state, line, names: names), unknown: false);
    }

    private static (int Start, int End)? Next(string line, ref int index) {
        while (index < line.Length && line[index] <= ' ') {
            index++;
        }

        if (index == line.Length) {
            return null;
        }

        var start = index;

        while (index < line.Length && line[index] > ' ') {
            index++;
        }

        return (start, index);
    }

    private static int Until(string line, int end, char delimiter, bool escapes = false) {
        for (var i = end + 1; i < line.Length; i++) {
            if (escapes && line[i] == '\\') {
                i++;
            }
            else if (line[i] == delimiter) {
                return i + 1;
            }
        }

        return line.Length;
    }

    private static string[] Parsed(Word word) {
        if (word.Name is "[']" or "[CHAR]") {
            return ["name"];
        }

        var effect = word.Description.AsSpan();
        effect = effect[..(effect.IndexOf('\n') is >= 0 and var newline ? newline : effect.Length)];
        effect = effect[..(effect.IndexOf("--") is >= 0 and var dashes ? dashes : effect.Length)];

        return [.. Quoted().Matches(effect.ToString()).Select(match => match.Groups["item"].Value).Where(item => item != "text")];
    }

    private static bool Begins(State state, string prefix, HashSet<string> names) =>
        state.Order.Any(list => state.Contents(list).Any(word => word.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
        || names.Concat(state.Definition?.Locals ?? []).Any(name => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}
