using System.Text;

namespace Forth;

internal class PageContext {
    private const string Spaces = " \t\n\f\r";
    private static readonly string[] Specials = ["script", "style", "textarea", "title"];
    private static readonly string[] Preceders = ["break", "case", "continue", "delete", "do", "else", "finally", "in", "instanceof", "return", "throw", "try", "typeof", "void"];

    private readonly List<int> braces = [];
    private bool charset;

    public Markup Markup { get; private set; }
    public Delimiter Delimiter { get; private set; }
    public UrlPart UrlPart { get; private set; }
    public AttributeKind Kind { get; private set; }
    public string Name { get; private set; } = "";
    public string? Element { get; private set; }
    public bool Divides { get; private set; }

    public Markup ValueStart => Kind switch {
        AttributeKind.Url => Markup.Url,
        AttributeKind.Script => Markup.Script,
        AttributeKind.Style => Markup.Style,
        _ => Markup.Attribute,
    };

    public static AttributeKind KindOf(string name) {
        name = name.ToLowerInvariant();

        if (name.StartsWith("data-", StringComparison.Ordinal)) {
            name = name[5..];
        }
        else if (name.IndexOf(':') is >= 0 and var colon) {
            if (name[..colon] == "xmlns") {
                return AttributeKind.Url;
            }

            name = name[(colon + 1)..];
        }

        return name switch {
            "action" or "archive" or "background" or "cite" or "classid" or "codebase" or "data" or "formaction" or "href" or "icon"
                or "longdesc" or "manifest" or "poster" or "profile" or "src" or "srcset" or "usemap" or "xmlns" => AttributeKind.Url,
            "style" => AttributeKind.Style,
            "srcdoc" => AttributeKind.Page,
            _ when name.StartsWith("on", StringComparison.Ordinal) => AttributeKind.Script,
            _ when name.Contains("src") || name.Contains("uri") || name.Contains("url") => AttributeKind.Url,
            _ => AttributeKind.Plain,
        };
    }

    public void Advance(ReadOnlySpan<char> text) {
        while (!text.IsEmpty) {
            text = text[Step(text)..];
        }
    }

    private int Step(ReadOnlySpan<char> text) {
        if (Delimiter != Delimiter.None) {
            return Value(text);
        }

        if (Element is { } element) {
            var end = EndTag(text, element);

            if (end == 0) {
                Reset(Markup.Text);
                return 0;
            }

            if (end > 0) {
                text = text[..end];
            }
        }

        return Transition(text);
    }

    private int Transition(ReadOnlySpan<char> text) => Markup switch {
        Markup.Text => Text(text),
        Markup.Tag => Tag(text),
        Markup.AttributeName => AttributeName(text),
        Markup.AfterName => AfterName(text),
        Markup.BeforeValue => BeforeValue(text),
        Markup.Url => Url(text),
        Markup.Script => Script(text),
        Markup.ScriptDoubleQuoted or Markup.ScriptSingleQuoted or Markup.ScriptPattern => Quoted(text),
        Markup.ScriptTemplate => Template(text),
        Markup.ScriptBlockComment => Closing(text, "*/", Markup.Script),
        Markup.ScriptLineComment => LineComment(text, "\n\r\u2028\u2029", Markup.Script),
        Markup.Style => Style(text),
        Markup.StyleDoubleQuoted or Markup.StyleSingleQuoted or Markup.StyleDoubleQuotedUrl or Markup.StyleSingleQuotedUrl or Markup.StyleUrl => StyleQuoted(text),
        Markup.StyleBlockComment => Closing(text, "*/", Markup.Style),
        Markup.StyleLineComment => LineComment(text, "\n\f\r", Markup.Style),
        Markup.Comment => Closing(text, "-->", Markup.Text),
        _ => text.Length,
    };

    private int Text(ReadOnlySpan<char> text) {
        for (var from = 0; ;) {
            var open = text[from..].IndexOf('<');

            if (open < 0) {
                return text.Length;
            }

            open += from;

            if (open + 1 == text.Length) {
                return text.Length;
            }

            if (text[open..].StartsWith("<!--")) {
                Markup = Markup.Comment;
                return open + 4;
            }

            var start = open + 1;
            var closing = text[start] == '/';

            if (closing && ++start == text.Length) {
                return text.Length;
            }

            var end = TagName(text, start);

            if (end != start) {
                Reset(Markup.Tag);

                if (!closing) {
                    Element = Special(text[start..end]);
                }

                return end;
            }

            from = start;
        }
    }

    private int Tag(ReadOnlySpan<char> text) {
        var start = Skip(text);

        if (start == text.Length) {
            return text.Length;
        }

        if (text[start] == '>') {
            Markup = Element switch {
                null => Markup.Text,
                "script" => Markup.Script,
                "style" => Markup.Style,
                _ => Markup.Characters,
            };

            return start + 1;
        }

        var end = NameEnd(text, start + 1);

        Name = text[start..end].ToString();
        Kind = KindOf(Name);
        Markup = end == text.Length ? Markup.AttributeName : Markup.AfterName;

        return end;
    }

    private int AttributeName(ReadOnlySpan<char> text) {
        var end = NameEnd(text, 0);

        Name += text[..end].ToString();
        Kind = KindOf(Name);

        if (end != text.Length) {
            Markup = Markup.AfterName;
        }

        return end;
    }

    private int AfterName(ReadOnlySpan<char> text) {
        var start = Skip(text);

        if (start == text.Length) {
            return text.Length;
        }

        if (text[start] != '=') {
            Markup = Markup.Tag;
            return start;
        }

        Markup = Markup.BeforeValue;

        return start + 1;
    }

    private int BeforeValue(ReadOnlySpan<char> text) {
        var start = Skip(text);

        if (start == text.Length) {
            return text.Length;
        }

        Delimiter = text[start] switch {
            '"' => Delimiter.DoubleQuote,
            '\'' => Delimiter.SingleQuote,
            _ => Delimiter.Unquoted,
        };

        Markup = ValueStart;
        UrlPart = UrlPart.Start;
        Divides = false;

        return Delimiter == Delimiter.Unquoted ? start : start + 1;
    }

    private int Value(ReadOnlySpan<char> text) {
        var end = Delimiter switch {
            Delimiter.DoubleQuote => text.IndexOf('"'),
            Delimiter.SingleQuote => text.IndexOf('\''),
            _ => text.IndexOfAny(" \t\n\f\r>"),
        };

        if (end < 0) {
            ReadOnlySpan<char> decoded = Decode(text);

            while (!decoded.IsEmpty) {
                decoded = decoded[Transition(decoded)..];
            }

            return text.Length;
        }

        var quoted = Delimiter != Delimiter.Unquoted;
        var element = Element;

        Reset(Markup.Tag);
        Element = element;

        return quoted ? end + 1 : end;
    }

    private int Url(ReadOnlySpan<char> text) {
        if (text.IndexOfAny('#', '?') >= 0) {
            UrlPart = UrlPart.Query;
        }
        else if (UrlPart == UrlPart.Start && Skip(text) != text.Length) {
            UrlPart = UrlPart.Path;
        }

        return text.Length;
    }

    private int Script(ReadOnlySpan<char> text) {
        var at = text.IndexOfAny("\"'`/{}");

        if (at < 0) {
            Divides = Follows(text);
            return text.Length;
        }

        Divides = Follows(text[..at]);

        var next = at + 1 < text.Length ? text[at + 1] : '\0';

        switch (text[at]) {
            case '"':
                Markup = Markup.ScriptDoubleQuoted;
                break;

            case '\'':
                Markup = Markup.ScriptSingleQuoted;
                break;

            case '`':
                Markup = Markup.ScriptTemplate;
                break;

            case '/' when next == '/':
                Markup = Markup.ScriptLineComment;
                return at + 2;

            case '/' when next == '*':
                Markup = Markup.ScriptBlockComment;
                return at + 2;

            case '/' when Divides:
                Divides = false;
                break;

            case '/':
                Markup = Markup.ScriptPattern;
                charset = false;
                break;

            case '{':
                if (braces.Count > 0) {
                    braces[^1]++;
                }

                Divides = false;
                break;

            default:
                Divides = false;

                if (braces.Count > 0 && --braces[^1] < 0) {
                    braces.RemoveAt(braces.Count - 1);
                    Markup = Markup.ScriptTemplate;
                }

                break;
        }

        return at + 1;
    }

    private bool Follows(ReadOnlySpan<char> code) {
        code = code.TrimEnd(" \t\n\f\r\u2028\u2029");

        if (code.IsEmpty) {
            return Divides;
        }

        var last = code[^1];

        switch (last) {
            case '+' or '-':
                var start = code.Length - 1;

                while (start > 0 && code[start - 1] == last) {
                    start--;
                }

                return (code.Length - start) % 2 == 0;

            case '.':
                return code.Length > 1 && char.IsAsciiDigit(code[^2]);

            case ',' or '<' or '>' or '=' or '*' or '%' or '&' or '|' or '^' or '?' or '!' or '~' or '(' or '[' or ':' or ';' or '{' or '}':
                return false;
        }

        var word = code.Length;

        while (word > 0 && (char.IsAsciiLetterOrDigit(code[word - 1]) || code[word - 1] is '$' or '_' or >= '\u0080')) {
            word--;
        }

        foreach (var preceder in Preceders) {
            if (code[word..].SequenceEqual(preceder)) {
                return false;
            }
        }

        return true;
    }

    private int Quoted(ReadOnlySpan<char> text) {
        var specials = Markup switch {
            Markup.ScriptSingleQuoted => "\\'",
            Markup.ScriptPattern => "\\/[]",
            _ => "\\\"",
        };

        for (var from = 0; from < text.Length;) {
            var at = text[from..].IndexOfAny(specials);

            if (at < 0) {
                break;
            }

            at += from;

            switch (text[at]) {
                case '\\':
                    at++;
                    break;

                case '[':
                    charset = true;
                    break;

                case ']':
                    charset = false;
                    break;

                default:
                    if (!charset) {
                        Markup = Markup.Script;
                        Divides = true;

                        return at + 1;
                    }

                    break;
            }

            from = at + 1;
        }

        return text.Length;
    }

    private int Template(ReadOnlySpan<char> text) {
        for (var from = 0; from < text.Length;) {
            var at = text[from..].IndexOfAny("`\\$");

            if (at < 0) {
                break;
            }

            at += from;

            switch (text[at]) {
                case '\\':
                    at++;
                    break;

                case '$' when at + 1 < text.Length && text[at + 1] == '{':
                    braces.Add(0);
                    Markup = Markup.Script;
                    Divides = false;

                    return at + 2;

                case '`':
                    Markup = Markup.Script;
                    Divides = true;

                    return at + 1;
            }

            from = at + 1;
        }

        return text.Length;
    }

    private int Style(ReadOnlySpan<char> text) {
        for (var from = 0; ;) {
            var at = text[from..].IndexOfAny("(\"'/");

            if (at < 0) {
                return text.Length;
            }

            at += from;

            var next = at + 1 < text.Length ? text[at + 1] : '\0';

            switch (text[at]) {
                case '(' when EndsWithUrl(text[..at].TrimEnd(Spaces)):
                    var start = at + 1 + Skip(text[(at + 1)..]);

                    UrlPart = UrlPart.Start;
                    Markup = start < text.Length && text[start] == '"' ? Markup.StyleDoubleQuotedUrl
                        : start < text.Length && text[start] == '\'' ? Markup.StyleSingleQuotedUrl
                        : Markup.StyleUrl;

                    return Markup == Markup.StyleUrl ? start : start + 1;

                case '/' when next == '/':
                    Markup = Markup.StyleLineComment;
                    return at + 2;

                case '/' when next == '*':
                    Markup = Markup.StyleBlockComment;
                    return at + 2;

                case '"':
                    Markup = Markup.StyleDoubleQuoted;
                    return at + 1;

                case '\'':
                    Markup = Markup.StyleSingleQuoted;
                    return at + 1;
            }

            from = at + 1;
        }
    }

    private int StyleQuoted(ReadOnlySpan<char> text) {
        var ends = Markup switch {
            Markup.StyleDoubleQuoted or Markup.StyleDoubleQuotedUrl => "\\\"",
            Markup.StyleSingleQuoted or Markup.StyleSingleQuotedUrl => "\\'",
            _ => "\\\t\n\f\r )",
        };

        for (var from = 0; from < text.Length;) {
            var at = text[from..].IndexOfAny(ends);

            if (at < 0) {
                break;
            }

            at += from;

            if (text[at] != '\\') {
                if (Markup != Markup.StyleDoubleQuoted && Markup != Markup.StyleSingleQuoted) {
                    Url(text[..at]);
                }

                Markup = Markup.Style;

                return at + 1;
            }

            from = at + 2;
        }

        if (Markup != Markup.StyleDoubleQuoted && Markup != Markup.StyleSingleQuoted) {
            Url(text);
        }

        return text.Length;
    }

    private int Closing(ReadOnlySpan<char> text, string end, Markup next) {
        var at = text.IndexOf(end);

        if (at < 0) {
            return text.Length;
        }

        Markup = next;

        return at + end.Length;
    }

    private int LineComment(ReadOnlySpan<char> text, string ends, Markup next) {
        var at = text.IndexOfAny(ends);

        if (at < 0) {
            return text.Length;
        }

        Markup = next;

        return at;
    }

    private void Reset(Markup markup) {
        Markup = markup;
        Delimiter = Delimiter.None;
        UrlPart = UrlPart.Start;
        Kind = AttributeKind.Plain;
        Name = "";
        Element = null;
        Divides = false;
        charset = false;
        braces.Clear();
    }

    private static int Skip(ReadOnlySpan<char> text) =>
        text.IndexOfAnyExcept(Spaces) is >= 0 and var start ? start : text.Length;

    private static int NameEnd(ReadOnlySpan<char> text, int from) =>
        from >= text.Length
        ? text.Length : text[from..].IndexOfAny(" \t\n\f\r=>") is >= 0 and var end
            ? from + end
            : text.Length;

    private static int TagName(ReadOnlySpan<char> text, int start) {
        if (start == text.Length || !char.IsAsciiLetter(text[start])) {
            return start;
        }

        var end = start + 1;

        while (end < text.Length) {
            if (char.IsAsciiLetterOrDigit(text[end])) {
                end++;
            }
            else if (text[end] is ':' or '-' && end + 1 < text.Length && char.IsAsciiLetterOrDigit(text[end + 1])) {
                end += 2;
            }
            else {
                break;
            }
        }

        return end;
    }

    private static string? Special(ReadOnlySpan<char> name) {
        foreach (var special in Specials) {
            if (name.Equals(special, StringComparison.OrdinalIgnoreCase)) {
                return special;
            }
        }

        return null;
    }

    private static int EndTag(ReadOnlySpan<char> text, string element) {
        for (var from = 0; ;) {
            var at = text[from..].IndexOf("</");

            if (at < 0) {
                return -1;
            }

            at += from;

            var name = text[(at + 2)..];

            if (name.Length > element.Length && name.StartsWith(element, StringComparison.OrdinalIgnoreCase) && name[element.Length] is '>' or '/' or ' ' or '\t' or '\n' or '\f' or '\r') {
                return at;
            }

            from = at + 2;
        }
    }

    private static bool EndsWithUrl(ReadOnlySpan<char> text) =>
        text.EndsWith("url", StringComparison.OrdinalIgnoreCase)
        && (text.Length == 3 || !(char.IsAsciiLetterOrDigit(text[^4]) || text[^4] is '-' or '_' or >= '\u0080'));

    private static string Decode(ReadOnlySpan<char> text) {
        if (!text.Contains('&')) {
            return text.ToString();
        }

        var decoded = new StringBuilder(text.Length);

        for (var i = 0; i < text.Length; i++) {
            if (text[i] == '&' && Entity(text[i..], out var length) is { } value) {
                decoded.Append(value);

                i += length - 1;

                continue;
            }

            decoded.Append(text[i]);
        }

        return decoded.ToString();
    }

    private static string? Entity(ReadOnlySpan<char> text, out int length) {
        length = text.IndexOf(';') + 1;

        if (length < 3) {
            return null;
        }

        var body = text[1..(length - 1)];

        switch (body) {
            case "quot":
                return "\"";
            case "apos":
                return "'";
            case "amp":
                return "&";
            case "lt":
                return "<";
            case "gt":
                return ">";
        }

        if (body.Length < 2 || body[0] != '#' || body.Length > 9) {
            return null;
        }

        var hex = body[1] is 'x' or 'X';
        var code = 0;

        foreach (var digit in body[(hex ? 2 : 1)..]) {
            var value = char.IsAsciiDigit(digit)
                ? digit - '0'
                : hex && char.IsAsciiHexDigit(digit)
                    ? (digit | 0x20) - 'a' + 10
                    : -1;

            if (value < 0) {
                return null;
            }

            code = code * (hex ? 16 : 10) + value;
        }

        return code is > 0 and <= 0x10FFFF and not (>= 0xD800 and <= 0xDFFF) ? char.ConvertFromUtf32(code) : null;
    }
}
