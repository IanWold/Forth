using System.Text;

namespace Forth;

internal class Formatter {
    private const int Unit = 4;
    private const int Shebang = -1;
    private const int Unread = -2;

    private static readonly HashSet<string> Structural = ["-14", "-22", "-29", "-39", "-58"];
    private static readonly HashSet<string> Texts = ["char", "[char]", "parse-name", "include", "require", "c-library", "c-handle", "output", "depends"];
    private static readonly HashSet<string> Names = ["name", "name1", "name2", "forth-name", "local"];

    private readonly Analysis analysis;
    private readonly Document document;
    private readonly string[] lines;
    private readonly int count;
    private readonly (int Start, int End, Mark? Mark)[][] atoms;
    private readonly int[] depths;
    private readonly int[] keeps;
    private readonly int[] cases;
    private readonly (string Reason, int Cause)?[] left;
    private readonly List<(string Opener, int Level, int Line, int Whiles)> frames = [];
    private readonly List<(int First, int Last)> definitions = [];
    private readonly List<int?> anchors = [];
    private int depth;
    private bool compiling;
    private int definition = -1;
    private int defined;
    private string? problem;
    private bool rest;
    private int line;
    private int atom;

    private Formatter(Analysis analysis, Document document) {
        this.analysis = analysis;
        this.document = document;
        lines = document.Lines;
        count = lines.Length > 0 && lines[^1].Length == 0 ? lines.Length - 1 : lines.Length;
        atoms = [.. lines.Select((text, i) => Atoms(text, document.Marks[i]))];
        depths = new int[lines.Length];
        keeps = [.. lines.Select(_ => int.MaxValue)];
        cases = [.. lines.Select(_ => int.MaxValue)];
        left = new (string, int)?[lines.Length];
    }

    public static Formatted Format(Analysis analysis, Document document) =>
        new Formatter(analysis, document).Run();

    private Formatted Run() {
        var stopped = analysis.Diagnostics.Where(diagnostic => diagnostic.File == document.Path && diagnostic.Code == "stopped").Select(diagnostic => diagnostic.Line).DefaultIfEmpty(count).Min();

        for (line = 0; line < count && !rest; line++) {
            if (line >= stopped) {
                Leave(line, count - 1, "checking the program stopped before it", Unread);
                break;
            }

            Walk();
        }

        if (!rest) {
            Finish();
        }

        foreach (var diagnostic in analysis.Diagnostics.Where(diagnostic => diagnostic.File == document.Path && diagnostic.Severity == Severity.Error && diagnostic.Unloaded is null && Structural.Contains(diagnostic.Code) && diagnostic.Line < count)) {
            var (first, last) = definitions.FirstOrDefault(range => range.First <= diagnostic.Line && diagnostic.Line <= range.Last, (First: diagnostic.Line, Last: diagnostic.Line));

            Leave(first, last, $"it has an error: {diagnostic.Message.TrimEnd('.')}", first);
        }

        return Write();
    }

    private void Walk() {
        var text = lines[line];
        var row = atoms[line];
        var open = document.Opens[line];
        var next = document.Opens[line + 1];

        if (line == 0 && text.StartsWith("#!", StringComparison.Ordinal)) {
            left[line] = ("", Shebang);
            return;
        }

        if (open is { } opening && !(opening.Skipping && row is [{ Mark.Word: not null }, ..])) {
            Leave(line, line, Reason(opening), opening.Line);
        }
        else if (next is { Skipping: false } started && started.Line == line) {
            Leave(line, line, Reason(started), started.Line);
        }
        else if (row.Length > 0 && row.All(item => item.Mark is null)) {
            Leave(line, line, "it couldn't be read", line);
        }

        var display = depth;
        var low = depth;
        var leading = true;
        var closes = false;
        var lowered = false;
        var comment =
            row.Length > 0
            && row.All(item => item.Mark is { Role: Role.Comment, Word: null })
            || row is [{ Mark.Word: { } first }, ..] && Highlighter.IsBuiltIn(first) && first.Name.Equals("\\g", StringComparison.OrdinalIgnoreCase);

        for (atom = 0; atom < row.Length && !rest; atom++) {
            var mark = row[atom].Mark;

            if (mark is { Role: Role.Unknown }) {
                keeps[line] = Math.Min(keeps[line], atom);
            }

            if (mark is not { Word: { } word }) {
                leading = false;
                continue;
            }

            var (closed, level, opened) = Step(word);
            var ends = atom > 0 && (Highlighter.IsBuiltIn(word) ? word.Name == ";" : Highlighter.Ends(word));

            closed &= !ends;

            if (closed && leading) {
                display = Math.Min(display, level);
                closes = true;
            }
            else if (closed && opened < line && Highlighter.IsBuiltIn(word) && word.Name.ToLowerInvariant() is "while" or "until" or "+loop") {
                display = Math.Min(display, level);
                lowered = true;
            }

            leading &= closed;
            low = Math.Min(low, Math.Min(depth, display));
        }

        depths[line] = display;

        if (left[line] is null && row.Length > 0 && !comment) {
            var indent = Width(text[..row[0].Start]);
            var anchor = Anchor(display);

            if (!closes && !lowered && anchor is { } at && indent > at) {
                depths[line] = display + 1;
            }
            else if (anchor is null) {
                Anchor(display, indent);
            }
        }

        if (anchors.Count > low + 1) {
            anchors.RemoveRange(low + 1, anchors.Count - low - 1);
        }
    }

    private (bool Closed, int Level, int Opened) Step(Word word) {
        if (!Highlighter.IsBuiltIn(word)) {
            return Own(word);
        }

        var name = word.Name.ToLowerInvariant();

        if (word.CompileOnly && !compiling && (word.Immediate || definition < 0)) {
            Leave(line, line, $"{word.Name} is only valid inside a definition", line);
            return default;
        }

        switch (name) {
            case ":" or ":noname":
                if (definition >= 0 && (!compiling || atom == 0)) {
                    Problem($"{word.Name} starts a definition inside another");
                }
                else if (!compiling) {
                    frames.Add((name, depth, line, 0));
                    definition = frames.Count - 1;
                    defined = line;
                    compiling = true;
                    depth++;
                }

                return default;

            case ";":
                return End();

            case "[":
                compiling = false;
                return default;

            case "]":
                compiling |= definition >= 0;
                return default;

            case "[if]":
                return Open(name);

            case "[else]":
                return Close(name, "[else]", "[if]");

            case "[then]":
                return Close(name, null, "[if]", "[else]");

            case "cs-pick" or "cs-roll" or "cs-drop" when definition >= 0:
                Problem($"it uses {word.Name}, which changes its control structures");
                return default;
        }

        if (compiling && definition >= 0) {
            return name switch {
                "if" or "ahead" or "begin" or "do" or "?do" or "case" or "of" or "[:" => Open(name),
                "else" => Close(name, "else", "if", "else", "ahead", "WHILE-THEN"),
                "then" => Close(name, null, "if", "else", "ahead", "WHILE-THEN"),
                "while" => While(),
                "repeat" => Loop(name, 1, "while"),
                "until" or "again" => Loop(name, 0, "begin", "while"),
                "loop" or "+loop" => Close(name, null, "do", "?do"),
                "endof" => Close(name, null, "of"),
                "endcase" => Close(name, null, "case"),
                ";]" => Close(name, null, "[:"),
                _ => default,
            };
        }

        if (compiling) {
            return default;
        }

        switch (name) {
            case "begin-structure" or "interface" or "begin-implementation" when definition < 0:
                return Open(name);

            case "end-structure" when definition < 0:
                return Close(name, null, "begin-structure");

            case "end-interface" when definition < 0:
                return Close(name, null, "interface");

            case "end-implementation" when definition < 0:
                return Close(name, null, "begin-implementation");

            case "source" or ">in" or "save-input" or "restore-input":
                Leave(line, line, $"it uses {word.Name}, which sees where the line's words are", line);
                return default;

            case "refill":
                Rest($"refill, on line {line + 1}, reads the lines after it");
                return default;

            case "parse" or "word":
                keeps[line] = Math.Min(keeps[line], atom);
                cases[line] = Math.Min(cases[line], atom + 1);
                return default;
        }

        return default;
    }

    private (bool Closed, int Level, int Opened) Own(Word word) {
        analysis.Defined.TryGetValue(word, out var symbol);

        if (word.Immediate && definition >= 0) {
            Problem($"it uses {word.Name}, an immediate word of the program's own");
        }

        if (compiling && Highlighter.Ends(word)) {
            return End();
        }

        if (compiling && !word.Immediate) {
            return default;
        }

        if (symbol is { Refills: true } && !Bounded(word)) {
            Rest($"{word.Name}, on line {line + 1}, reads the lines after it");
        }
        else if (Highlighter.Parsed(word).Length > 0 || symbol is { Reads: true } or { Skips: true } or { Defines: true } or { Parses: true }) {
            Leave(line, line, $"it uses {word.Name}, which reads the text after it", line);
        }
        else if (symbol is { Definer: var definer } && definer.Equals("defer", StringComparison.OrdinalIgnoreCase)) {
            keeps[line] = Math.Min(keeps[line], atom);
        }

        return default;
    }

    private static bool Bounded(Word word) =>
        Highlighter.Parsed(word).Any(item => item.Length > 3 && item.StartsWith("ccc", StringComparison.Ordinal) && item[3] != '<' && !item.Contains(' '));

    private (bool Closed, int Level, int Opened) Open(string opener) {
        frames.Add((opener, depth, line, 0));

        depth++;
        
        return default;
    }

    private (bool Closed, int Level, int Opened) Close(string closer, string? reopen, params string[] openers) {
        if (!Top(openers)) {
            Mismatch(closer);
            return default;
        }

        var (_, Level, Line, _) = frames[^1];

        frames.RemoveAt(frames.Count - 1);

        depth = Level;

        if (reopen is not null) {
            frames.Add((reopen, Level, Line, 0));
            depth++;
        }

        return (true, Level, Line);
    }

    private (bool Closed, int Level, int Opened) While() {
        if (!Top("begin", "while")) {
            Mismatch("while");
            return default;
        }

        var (_, Level, Line, Whiles) = frames[^1];

        frames[^1] = ("while", Level, Line, Whiles + 1);

        return (true, Level, Line);
    }

    private (bool Closed, int Level, int Opened) Loop(string closer, int resolved, params string[] openers) {
        if (!Top(openers)) {
            Mismatch(closer);
            return default;
        }

        var (_, Level, Line, Whiles) = frames[^1];

        frames.RemoveAt(frames.Count - 1);

        depth = Level;

        for (var i = resolved; i < Whiles; i++) {
            frames.Add(("WHILE-THEN", Level, Line, 0));
            depth = Level + 1;
        }

        return (true, Level, Line);
    }

    private (bool Closed, int Level, int Opened) End() {
        if (definition < 0) {
            return default;
        }

        var (_, Level, Line, _) = frames[definition];

        if (frames.Count - 1 != definition) {
            Problem("its control structures don't match");
        }

        frames.RemoveRange(definition, frames.Count - definition);
        definitions.Add((defined, line));

        depth = Level;
        compiling = false;
        definition = -1;

        if (problem is { } reason) {
            Leave(defined, line, reason, defined);
            problem = null;
        }

        return (true, Level, Line);
    }

    private bool Top(params string[] openers) =>
        frames.Count > (definition >= 0 ? definition + 1 : 0) && openers.Contains(frames[^1].Opener);

    private void Mismatch(string closer) {
        if (definition >= 0) {
            Problem("its control structures don't match");
        }
        else {
            Leave(line, line, $"{closer} doesn't match what's open before it", line);
        }
    }

    private void Problem(string reason) =>
        problem ??= reason;

    private void Rest(string reason) {
        Leave(definition >= 0 ? defined : line, count - 1, reason, line);
        rest = true;
    }

    private void Finish() {
        var last = count - 1;

        if (definition >= 0) {
            definitions.Add((defined, last));
            Leave(defined, last, problem ?? "its definition isn't closed", defined);
        }

        foreach (var (Opener, _, Line, _) in frames.Take(definition >= 0 ? definition : frames.Count)) {
            Leave(Line, last, $"{Opener}, on line {Line + 1}, isn't closed", Line);
        }
    }

    private void Leave(int first, int last, string reason, int cause) {
        for (var i = first; i <= last; i++) {
            left[i] ??= (reason, cause);
        }
    }

    private static string Reason(Opening opening) => opening switch {
        { Skipping: true } => $"the {opening.Opener} on line {opening.Line + 1} skips it",
        { Role: Role.Comment } => $"it's a {opening.Opener} comment over several lines",
        { Role: Role.Name } => $"its {opening.Opener} locals go over several lines",
        _ => $"{opening.Opener} reads it as text, up to {opening.Closer}",
    };

    private int? Anchor(int level) =>
        level < anchors.Count ? anchors[level] : null;

    private void Anchor(int level, int indent) {
        while (anchors.Count <= level) {
            anchors.Add(null);
        }

        anchors[level] = indent;
    }

    private Formatted Write() {
        var output = new string?[lines.Length];
        var changes = new List<Change>();
        var blank = false;

        for (var i = 0; i < lines.Length; i++) {
            var text = lines[i];

            if (i >= count || left[i] is not null) {
                output[i] = text;
                blank = false;
                continue;
            }

            if (atoms[i].Length == 0) {
                if (blank) {
                    changes.Add(new(i, 1, "More than one blank line in a row."));
                    continue;
                }

                if (text.Length > 0) {
                    changes.Add(new(i, 1, Trailing(text)));
                }

                output[i] = "";
                blank = true;
                continue;
            }

            blank = false;
            output[i] = Build(i, changes);
        }

        return new(output, changes, Notes());
    }

    private string Build(int i, List<Change> changes) {
        var text = lines[i];
        var row = atoms[i];
        var builder = new StringBuilder(text.Length);
        var indentation = depths[i] * Unit;
        var old = text[..row[0].Start];
        var stacks = StackComments(text, row);
        var (from, to) = Locals(text, row);
        Change? change = old.Length == indentation && !old.Contains('\t') ? null : new(i, 1, Indented(old, indentation));
        Change? lowered = null;

        builder.Append(' ', indentation);

        for (var k = 0; k < row.Length; k++) {
            if (k > 0) {
                var gap = text[row[k - 1].End..row[k].Start];
                var kept = k - 1 >= keeps[i] || row[k - 1].Mark is null || row[k].Mark is null || k - 1 >= from && k <= to;
                var spaced = kept
                    ? gap
                    : stacks.Contains(k - 1)
                        ? "  "
                        : gap.Length >= 3
                            ? "  "
                            : gap;

                if (spaced != gap) {
                    change ??= new(i, row[k - 1].End + 1, stacks.Contains(k - 1) ? $"{Capital(Describe(gap))} after the stack comment, not 2{(gap.Contains('\t') ? " spaces" : "")}." : $"{Capital(Describe(gap))} between words, not 2{(gap.Contains('\t') ? " spaces" : "")}.");
                }

                builder.Append(spaced);
            }

            var token = text[row[k].Start..row[k].End];
            var cased = Cased(i, k, token);

            if (cased != token) {
                lowered ??= new(i, row[k].Start + 1, $"Written {token}, not {cased}.", "lowercase");
            }

            builder.Append(cased);
        }

        if (row[^1].End < text.Length) {
            change ??= new(i, row[^1].End + 1, Trailing(text[row[^1].End..]));
        }

        if (change is not null) {
            changes.Add(change);
        }

        if (lowered is not null) {
            changes.Add(lowered);
        }

        return builder.ToString();
    }

    private string Cased(int i, int k, string token) {
        var row = atoms[i];
        var lower = token.ToLowerInvariant();

        if (k >= cases[i] || lower == token || !lower.Equals(token, StringComparison.OrdinalIgnoreCase)) {
            return token;
        }

        return row[k].Mark switch {
            { Role: Role.Number } => token.StartsWith('\'') ? token : lower,
            { Role: Role.Name, Item: var item } => item is not null && Names.Contains(item) && !Reads(row, k) ? lower : token,
            { Word: not null } or { Role: Role.Plain } => lower,
            _ => token,
        };
    }

    private static bool Reads((int Start, int End, Mark? Mark)[] row, int k) {
        for (var j = k - 1; j >= 0; j--) {
            if (row[j].Mark is { Word: { } word }) {
                return Highlighter.IsBuiltIn(word) && Texts.Contains(word.Name);
            }
        }

        return false;
    }

    private static HashSet<int> StackComments(string text, (int Start, int End, Mark? Mark)[] row) {
        HashSet<int> ends = [];

        for (var k = 0; k < row.Length; k++) {
            if (row[k].Mark is not { Word: { } word } || !Highlighter.IsBuiltIn(word) || word.Name.ToLowerInvariant() is not (":" or ":noname" or "does>" or "[:")) {
                continue;
            }

            var at = word.Name == ":" && k + 1 < row.Length && row[k + 1].Mark is { Role: Role.Name } ? k + 2 : k + 1;
            var last = -1;

            while (at < row.Length && row[at].Mark is { Role: Role.Comment, Word: null } && text[row[at].Start] == '(' && (last >= 0 || text.AsSpan(row[at].Start, row[at].End - row[at].Start).Contains("--", StringComparison.Ordinal))) {
                last = at;
                at++;
            }

            if (last >= 0 && last < row.Length - 1) {
                ends.Add(last);
            }
        }

        return ends;
    }

    private static (int From, int To) Locals(string text, (int Start, int End, Mark? Mark)[] row) {
        for (var k = 0; k < row.Length; k++) {
            if (row[k].Mark is not { Word: { } word } || !Highlighter.IsBuiltIn(word) || word.Name.ToLowerInvariant() is not ("{:" or "locals|")) {
                continue;
            }

            var close = word.Name == "{:" ? ":}" : "|";

            for (var j = k + 1; j < row.Length; j++) {
                if (text.AsSpan(row[j].Start, row[j].End - row[j].Start).SequenceEqual(close)) {
                    return (k, j);
                }
            }

            return (k, row.Length);
        }

        return (int.MaxValue, -1);
    }

    private List<Left> Notes() {
        List<Left> notes = [];

        for (var i = 0; i < count; i++) {
            if (left[i] is not { } reason || reason.Cause == Shebang) {
                continue;
            }

            var last = i;

            while (last + 1 < count && left[last + 1] is { } next && next.Cause != Shebang && next.Reason == reason.Reason) {
                last++;
            }

            notes.Add(new(i, last, reason.Reason));
            i = last;
        }

        return notes;
    }

    private static (int Start, int End, Mark? Mark)[] Atoms(string text, List<Mark> marks) {
        List<(int Start, int End, Mark? Mark)> row = [];
        var at = 0;

        foreach (var mark in marks.OrderBy(mark => mark.Start)) {
            var start = Math.Clamp(mark.Start, 0, text.Length);
            var end = Math.Clamp(mark.End, start, text.Length);

            if (start < at) {
                if (row.Count > 0 && end > at) {
                    row[^1] = (row[^1].Start, end, null);
                    at = end;
                }

                continue;
            }

            Unmarked(text, at, start, row);
            row.Add((start, end, mark));

            at = end;
        }

        Unmarked(text, at, text.Length, row);

        return [.. row];
    }

    private static void Unmarked(string text, int from, int to, List<(int Start, int End, Mark? Mark)> row) {
        var index = from;

        while (index < to) {
            while (index < to && text[index] <= ' ') {
                index++;
            }

            var start = index;

            while (index < to && text[index] > ' ') {
                index++;
            }

            if (index > start) {
                row.Add((start, index, null));
            }
        }
    }

    private static int Width(string indentation) {
        var width = 0;

        foreach (var c in indentation) {
            width = c == '\t' ? (width / 8 + 1) * 8 : width + 1;
        }

        return width;
    }

    private static string Indented(string old, int indentation) =>
        old.All(c => c == ' ')
        ? $"Indented {Spaces(old.Length)}, not {indentation}."
        : $"Indented with {Describe(old)}, not {Spaces(indentation)}.";

    private static string Trailing(string whitespace) =>
        whitespace.Contains('\t') ? "Whitespace at the end of the line." : "Spaces at the end of the line.";

    private static string Describe(string whitespace) =>
        whitespace.All(c => c == ' ')
        ? Spaces(whitespace.Length)
        : whitespace.All(c => c == '\t') ? whitespace.Length == 1
            ? "a tab" : $"{whitespace.Length} tabs"
            : "tabs and spaces";

    private static string Spaces(int count) =>
        count == 1 ? "1 space" : $"{count} spaces";

    private static string Capital(string text) =>
        text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : text;
}
