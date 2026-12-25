using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;

namespace Forth;

internal ref struct XmlTokenizer {
    private static readonly SearchValues<char> InText = Stops("<&>", "\t\n");
    private static readonly SearchValues<char> InDoubleQuotes = Stops("\"<&", "");
    private static readonly SearchValues<char> InSingleQuotes = Stops("'<&", "");

    private readonly XmlSource? source;
    private readonly List<string> open = [];
    private ReadOnlySpan<char> text;
    private int position;
    private bool begun;
    private string? closing;
    private bool ending;
    private bool starting;
    private StringBuilder? run;
    private bool running;
    private int pieceStart = -1;
    private int pieceEnd;
    private StringBuilder? values;

    public XmlTokenizer(ReadOnlySpan<char> text) {
        this.text = text;
    }

    public XmlTokenizer(XmlSource source) {
        this.source = source;
        text = source.Text;
    }

    public string Name { get; private set; } = "";
    public List<string>? Attributes { get; private set; }
    public string Text { get; private set; } = "";
    public bool Starved { get; private set; }
    public Error? Problem { get; private set; }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryNext(out XmlToken token) {
        if (closing is not null) {
            Name = closing;
            closing = null;
            token = XmlToken.End;

            return true;
        }

        return TryAdvance(out token);
    }

    private bool TryAdvance(out XmlToken token) {
        token = XmlToken.Done;

        if (source is not null) {
            position = source.Settle(position);
            text = source.Text;
            source.Start = position;
        }

        if (!begun) {
            begun = true;

            if (Have() && text[position] == '\uFEFF') {
                position++;
            }

            if (!TrySkipMisc(prolog: true)) {
                return false;
            }

            if (!Have() || text[position] != '<') {
                return Fail("expected an element");
            }

            return TryStart(out token);
        }

        if (open.Count == 0) {
            if (!TrySkipMisc(prolog: false)) {
                return false;
            }

            return !Have() || Fail("expected the end of the text");
        }

        return TryContent(out token);
    }

    private bool TryContent(out XmlToken token) {
        if (ending) {
            ending = false;

            return TryEnd(out token);
        }

        if (starting) {
            starting = false;

            return TryStart(out token);
        }

        token = XmlToken.Text;
        running = false;
        pieceStart = -1;

        while (true) {
            if (!TryText()) {
                return false;
            }

            if (!Have()) {
                return Fail($"expected </{open[^1]}>");
            }

            switch (Reaches(position + 1) ? text[position + 1] : '\0') {
                case '/':
                    if (TakeRun()) {
                        ending = true;

                        return true;
                    }

                    return TryEnd(out token);
                case '?':
                    if (!TrySkipPast("?>")) {
                        return false;
                    }

                    break;
                case '!':
                    if (Starts("<!--")) {
                        if (!TrySkipPast("-->")) {
                            return false;
                        }
                    }
                    else if (Starts("<![CDATA[")) {
                        if (!TryCData()) {
                            return false;
                        }
                    }
                    else {
                        return Fail("expected an element, a comment or CDATA");
                    }

                    break;
                default:
                    if (TakeRun()) {
                        starting = true;

                        return true;
                    }

                    return TryStart(out token);
            }
        }
    }

    private bool TryCData() {
        position += 9;
        var start = position;

        if (!TrySkipPast("]]>")) {
            return false;
        }

        var content = text[start..(position - 3)];

        if (content.Contains('\r')) {
            Run().Append(content.ToString().Replace("\r\n", "\n").Replace('\r', '\n'));
        }
        else {
            Piece(start, position - 3);
        }

        return true;
    }

    private bool TryEnd(out XmlToken token) {
        token = XmlToken.End;
        var parent = open[^1];
        var tag = position;
        position += 2;

        if (Starts(parent)) {
            position += parent.Length;
            SkipSpace();
        }

        if (!Have() || text[position] != '>') {
            position = tag;

            return Fail($"expected </{parent}>");
        }

        position++;
        open.RemoveAt(open.Count - 1);
        Name = parent;

        return true;
    }

    private bool TryStart(out XmlToken token) {
        token = XmlToken.Start;
        var opening = position++;

        if (!TryName(out var name)) {
            return false;
        }

        if (!TryAttributes(out var empty)) {
            return false;
        }

        if (empty) {
            closing = name;
        }
        else {
            if (open.Count == Xml.MaxDepth) {
                position = opening;

                return Fail($"expected elements nested at most {Xml.MaxDepth} deep");
            }

            open.Add(name);
        }

        Name = name;

        return true;
    }

    private bool TakeRun() {
        if (running ? run!.Length == 0 : pieceStart < 0) {
            return false;
        }

        Text = running ? run!.ToString() : text[pieceStart..pieceEnd].ToString();
        running = false;
        pieceStart = -1;

        return true;
    }

    private void Piece(int start, int end) {
        if (end == start) {
            return;
        }

        if (!running && pieceStart < 0) {
            (pieceStart, pieceEnd) = (start, end);
        }
        else {
            Run().Append(text[start..end]);
        }
    }

    private StringBuilder Run() {
        if (!running) {
            run ??= new StringBuilder();
            run.Clear();
            running = true;

            if (pieceStart >= 0) {
                run.Append(text[pieceStart..pieceEnd]);
                pieceStart = -1;
            }
        }

        return run!;
    }

    private bool TrySkipMisc(bool prolog) {
        while (true) {
            SkipSpace();

            if (Starts("<!--")) {
                if (!TrySkipPast("-->")) {
                    return false;
                }
            }
            else if (Starts("<?")) {
                if (!TrySkipPast("?>")) {
                    return false;
                }
            }
            else if (prolog && Starts("<!DOCTYPE")) {
                if (!TrySkipDoctype()) {
                    return false;
                }
            }
            else {
                return true;
            }
        }
    }

    private bool TryAttributes(out bool empty) {
        empty = false;
        List<string>? written = null;
        HashSet<string>? seen = null;
        Attributes = null;

        while (true) {
            var spaced = SkipSpace();

            if (Starts("/>")) {
                position += 2;
                empty = true;

                return true;
            }

            if (Have() && text[position] == '>') {
                position++;

                return true;
            }

            if (!spaced || !Have()) {
                return Fail("expected a space, > or />");
            }

            var count = written is null ? 0 : written.Count / 2;

            if (count == Xml.MaxAttributes) {
                return Fail($"expected at most {Xml.MaxAttributes} attributes on an element");
            }

            if (!TryName(out var name)) {
                return false;
            }

            if (written is not null && count >= 8 && seen is null) {
                seen = new HashSet<string>(count * 2, StringComparer.Ordinal);

                for (var i = 0; i < written.Count; i += 2) {
                    seen.Add(written[i]);
                }
            }

            if (seen is not null ? !seen.Add(name) : Written(written, name)) {
                return Fail($"expected only one {name} attribute");
            }

            SkipSpace();

            if (!Have() || text[position] != '=') {
                return Fail("expected = after the attribute's name");
            }

            position++;
            SkipSpace();

            if (!TryValue(out var value)) {
                return false;
            }

            Attributes = written ??= [];
            written.Add(name);
            written.Add(value);
        }
    }

    private static bool Written(List<string>? written, string name) {
        if (written is not null) {
            for (var i = 0; i < written.Count; i += 2) {
                if (written[i] == name) {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryValue(out string value) {
        value = "";

        if (!Have() || text[position] is not ('"' or '\'')) {
            return Fail("expected the attribute's value in quotes");
        }

        var quote = text[position++];
        var stops = quote == '"' ? InDoubleQuotes : InSingleQuotes;
        var start = position;
        var built = false;

        while (true) {
            var found = text[position..].IndexOfAny(stops);

            if (found < 0) {
                position = text.Length;

                if (!More()) {
                    break;
                }

                continue;
            }

            position += found;
            var c = text[position];

            if (c == quote) {
                break;
            }

            if (c == '<') {
                return Fail("expected &lt; in place of < in the attribute's value");
            }

            if (c is '&' or '\t' or '\n' or '\r' || c < ' ') {
                if (!built) {
                    values ??= new StringBuilder();
                    values.Clear();
                    built = true;
                }

                values!.Append(text[start..position]);

                if (c == '&') {
                    if (!TryReference(values)) {
                        return false;
                    }
                }
                else if (c < ' ' && c is not ('\t' or '\n' or '\r')) {
                    return Fail("expected a character that XML allows, not a control character");
                }
                else {
                    values.Append(' ');
                    position += c == '\r' && Follows(position + 1, '\n') ? 2 : 1;
                }

                start = position;
                continue;
            }

            position++;
        }

        if (!Have()) {
            return Fail($"expected {quote} at the end of the attribute's value");
        }

        value = built
            ? values!.Append(text[start..position]).ToString()
            : text[start..position].ToString();
        position++;

        return true;
    }

    private bool TryText() {
        var start = position;

        if (start < text.Length && text[start] == '<') {
            return true;
        }

        while (true) {
            var found = Stop(text, position);

            if (found < 0) {
                position = text.Length;

                if (!More()) {
                    Piece(start, position);

                    return true;
                }

                continue;
            }

            position += found;
            var c = text[position];

            if (c == '<') {
                Piece(start, position);

                return true;
            }

            if (c == '>') {
                if (position >= start + 2 && text[position - 1] == ']' && text[position - 2] == ']') {
                    position -= 2;

                    return Fail("expected ]]&gt; in place of ]]> in text, since ]]> only ends CDATA");
                }

                position++;
                continue;
            }

            Piece(start, position);

            if (c == '&') {
                if (!TryReference(Run())) {
                    return false;
                }
            }
            else if (c == '\r') {
                Run().Append('\n');
                position += Follows(position + 1, '\n') ? 2 : 1;
            }
            else {
                return Fail("expected a character that XML allows, not a control character");
            }

            start = position;
        }
    }

    private static int Stop(ReadOnlySpan<char> text, int from) {
        var end = Math.Min(text.Length, from + 16);

        for (var i = from; i < end; i++) {
            var c = text[i];

            if (c is '<' or '&' or '>' || c < ' ' && c is not ('\t' or '\n')) {
                return i - from;
            }
        }

        if (end == text.Length) {
            return -1;
        }

        var found = text[end..].IndexOfAny(InText);

        return found < 0 ? -1 : end - from + found;
    }

    private bool TryReference(StringBuilder builder) {
        var start = ++position;

        if (Have() && text[position] == '#') {
            position++;
            var hex = Have() && text[position] == 'x';
            position += hex ? 1 : 0;
            var digits = position;
            var code = 0;

            while (Have() && (hex ? char.IsAsciiHexDigit(text[position]) : char.IsAsciiDigit(text[position]))) {
                var digit = text[position++];
                code = Math.Min(code * (hex ? 16 : 10) + (digit <= '9' ? digit - '0' : (digit | 0x20) - 'a' + 10), 0x110000);
            }

            if (position == digits || !Have() || text[position] != ';') {
                return Fail(hex ? "expected hexadecimal digits and ; after &#x" : "expected digits and ; after &#");
            }

            if (!Rune.TryCreate(code, out var rune) || code < ' ' && code is not ('\t' or '\n' or '\r') || code is 0xFFFE or 0xFFFF) {
                position = start - 1;

                return Fail("expected a reference to a character that XML allows");
            }

            position++;
            builder.Append(rune.ToString());

            return true;
        }

        if (!TryName(out var name) || !Have() || text[position] != ';') {
            position = start - 1;

            return Fail("expected a reference such as &amp; or &#38; after &");
        }

        position++;

        switch (name) {
            case "lt":
                builder.Append('<');
                break;
            case "gt":
                builder.Append('>');
                break;
            case "amp":
                builder.Append('&');
                break;
            case "quot":
                builder.Append('"');
                break;
            case "apos":
                builder.Append('\'');
                break;
            default:
                builder.Append('&').Append(name).Append(';');
                break;
        }

        return true;
    }

    private bool TryName(out string name) {
        var start = position;

        if (Have() && IsNameStart(text[position])) {
            position++;

            while (true) {
                var span = text;
                var at = position;

                while (at < span.Length && (IsNameStart(span[at]) || char.IsAsciiDigit(span[at]) || span[at] is '-' or '.' or '·')) {
                    at++;
                }

                position = at;

                if (at < span.Length || !More()) {
                    break;
                }
            }
        }

        name = text[start..position].ToString();

        return position > start || Fail("expected a name");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsNameStart(char c) =>
        char.IsAsciiLetter(c) || c is '_' or ':' || c >= 'À' && IsWideNameStart(c);

    private static bool IsWideNameStart(char c) =>
        c is not ('×' or '÷') && !char.IsWhiteSpace(c);

    private bool TrySkipDoctype() {
        var depth = 0;
        position += 9;

        while (Have()) {
            var c = text[position];

            if (c is '"' or '\'') {
                var close = Find(position + 1, c);

                if (close < 0) {
                    break;
                }

                position = close + 1;
                continue;
            }

            if (Starts("<!--")) {
                if (!TrySkipPast("-->")) {
                    return false;
                }

                continue;
            }

            if (c == '>' && depth == 0) {
                position++;

                return true;
            }

            depth += c == '[' ? 1 : c == ']' ? -1 : 0;
            position++;
        }

        return Fail("expected > at the end of the DOCTYPE");
    }

    private int Find(int from, char c) {
        while (true) {
            var found = text[from..].IndexOf(c);

            if (found >= 0) {
                return from + found;
            }

            from = text.Length;

            if (!More()) {
                return -1;
            }
        }
    }

    private bool TrySkipPast(string end) {
        var from = position;

        while (true) {
            var found = text[from..].IndexOf(end);

            if (found >= 0) {
                position = from + found + end.Length;

                return true;
            }

            from = Math.Max(position, text.Length - end.Length + 1);

            if (!More()) {
                position = text.Length;

                return Fail($"expected {end}");
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Starts(string prefix) =>
        text.Length - position >= prefix.Length
            ? text.Slice(position, prefix.Length).SequenceEqual(prefix)
            : StartsAtEnd(prefix);

    private bool StartsAtEnd(string prefix) {
        for (var i = 0; i < prefix.Length; i++) {
            if (position + i == text.Length && !More()) {
                return false;
            }

            if (text[position + i] != prefix[i]) {
                return false;
            }
        }

        return true;
    }

    private bool Follows(int at, char c) =>
        Reaches(at) && text[at] == c;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Reaches(int at) =>
        at < text.Length || ReachesAtEnd(at);

    private bool ReachesAtEnd(int at) {
        while (at >= text.Length) {
            if (!More()) {
                return false;
            }
        }

        return true;
    }

    private bool SkipSpace() {
        var start = position;

        while (true) {
            var span = text;
            var at = position;

            while (at < span.Length && span[at] is ' ' or '\t' or '\n' or '\r') {
                at++;
            }

            position = at;

            if (at < span.Length || !More()) {
                return position > start;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Have() =>
        position < text.Length || More();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private bool More() {
        if (source is null || !source.More()) {
            Starved = true;

            return false;
        }

        text = source.Text;

        return true;
    }

    private bool Fail(string expected) {
        if (source is not null && Starved) {
            var (line, column) = Where(text, source.Lines, source.Columns);
            var inside = open.Count > 0 ? $", inside <{open[^1]}>" : "";

            Problem = new Error(Errors.EndOfFile, $"Requires the rest of the XML, but the file ends at line {line}, column {column}{inside}.");
        }
        else {
            var (line, column) = Where(text[..position], source?.Lines ?? 0, source?.Columns ?? 0);

            Problem = new Error(Errors.InvalidXml, $"Invalid XML at line {line}, column {column}: {expected}.");
        }

        return false;
    }

    private static SearchValues<char> Stops(string marks, string allowed) {
        var stops = new StringBuilder(marks);

        for (var c = '\0'; c < ' '; c++) {
            if (!allowed.Contains(c)) {
                stops.Append(c);
            }
        }

        return SearchValues.Create(stops.ToString());
    }

    public static (int Line, int Column) Where(ReadOnlySpan<char> before, int lines, int columns) {
        var newline = before.LastIndexOf('\n');

        return (lines + before.Count('\n') + 1, (newline < 0 ? columns : 0) + 1 + Width(before[(newline + 1)..]));
    }

    public static int Width(ReadOnlySpan<char> text) {
        var width = 0;

        foreach (var c in text) {
            width += char.IsLowSurrogate(c) ? 0 : 1;
        }

        return width;
    }
}
