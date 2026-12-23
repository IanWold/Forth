using System.Text;

namespace Forth;

internal class Escaper(Output output) {
    private const string Unsafe = "ZgotmplZ";
    private const string Hex = "0123456789ABCDEF";

    private readonly StringBuilder pending = new();
    private readonly PageContext page = new();
    private string opening = "";
    private char last = '\n';

    public void Take(ReadOnlySpan<char> text) =>
        pending.Append(text);

    public void Raw(ReadOnlySpan<char> text) {
        Flush(text);

        if (text.IsEmpty) {
            return;
        }

        output.Send(text);
        last = text[^1];

        ReadOnlySpan<char> seen = opening.Length > 0 ? string.Concat(opening, text) : text;

        page.Advance(seen);

        opening = page.Markup is Markup.Text or Markup.Characters && seen.LastIndexOf('<') is >= 0 and var open && seen[(open + 1)..] is "" or "/" or "!" or "!-"
            ? seen[open..].ToString()
            : "";
    }

    public void Flush(ReadOnlySpan<char> next = default) {
        if (pending.Length == 0) {
            return;
        }

        var escaped = Escape(pending.ToString(), !next.IsEmpty && IsIdentifier(next[0]));

        pending.Clear();

        if (escaped.Length == 0) {
            return;
        }

        if (opening.Length > 0 && (char.IsAsciiLetterOrDigit(escaped[0]) || escaped[0] is '/' or '!' or '?' or '-')) {
            escaped = $"&#{(int)escaped[0]};{escaped[1..]}";
        }

        opening = "";
        last = escaped[^1];

        output.Send(escaped);
        page.Advance(escaped);
    }

    private string Escape(string text, bool joined) {
        var markup = page.Markup;
        var delimiter = page.Delimiter;
        var part = page.UrlPart;

        switch (markup) {
            case Markup.Tag or Markup.AfterName:
                return Names(text, "");

            case Markup.AttributeName:
                return Names(text, page.Name);

            case Markup.BeforeValue:
                markup = page.ValueStart;
                delimiter = Delimiter.Unquoted;
                part = UrlPart.Start;
                break;
        }

        var escaped = markup switch {
            Markup.Text or Markup.Characters => Html(text),
            Markup.Attribute => page.Kind == AttributeKind.Page ? Html(text) : text,
            Markup.Url or Markup.StyleUrl or Markup.StyleDoubleQuotedUrl or Markup.StyleSingleQuotedUrl => part switch {
                UrlPart.Start when !IsSafe(text) => $"#{Unsafe}",
                UrlPart.Query => Percent(text, normalize: false),
                _ => Percent(text, normalize: true),
            },
            Markup.Script => Value(text, IsIdentifier(last) || last is '+' or '-', joined),
            Markup.ScriptDoubleQuoted or Markup.ScriptSingleQuoted => Replace(text, Quoted),
            Markup.ScriptTemplate => Replace(text, Templated),
            Markup.ScriptPattern => Replace(text, Patterned),
            Markup.Style => StyleValue(text),
            Markup.StyleDoubleQuoted or Markup.StyleSingleQuoted => Replace(text, Styled),
            _ => "",
        };

        return delimiter switch {
            Delimiter.None => escaped,
            Delimiter.Unquoted => Replace(escaped, Unquoted),
            _ => Html(escaped),
        };
    }

    private static bool IsIdentifier(char c) =>
        char.IsAsciiLetterOrDigit(c) || c is '$' or '_' or >= '\u0080';

    private static string Html(string text) =>
        Replace(text, Entity);

    private static string? Entity(char c) => c switch {
        '&' => "&amp;",
        '<' => "&lt;",
        '>' => "&gt;",
        '"' => "&quot;",
        '\'' => "&#39;",
        '\0' => "\uFFFD",
        _ => null,
    };

    private static string? Unquoted(char c) => c switch {
        '\t' or '\n' or '\v' or '\f' or '\r' or ' ' or '=' or '`' => $"&#{(int)c};",
        _ => Entity(c),
    };

    private static string Names(string text, string prefix) {
        var first = true;

        foreach (var name in text.Split([' ', '\t', '\n', '\f', '\r'])) {
            if (name.Length == 0) {
                first = false;
                continue;
            }

            foreach (var c in name) {
                if (!char.IsAsciiLetterOrDigit(c) && c != '-') {
                    return Unsafe;
                }
            }

            if (PageContext.KindOf(first ? prefix + name : name) != AttributeKind.Plain) {
                return Unsafe;
            }

            first = false;
        }

        return text;
    }

    private static bool IsSafe(string url) {
        var colon = url.IndexOf(':');

        if (colon < 0) {
            return true;
        }

        var scheme = url.AsSpan(0, colon);

        return scheme.Contains('/')
            || scheme.Equals("http", StringComparison.OrdinalIgnoreCase)
            || scheme.Equals("https", StringComparison.OrdinalIgnoreCase)
            || scheme.Equals("mailto", StringComparison.OrdinalIgnoreCase);
    }

    private static string Percent(string text, bool normalize) {
        var bytes = Encoding.UTF8.GetBytes(text);
        var escaped = new StringBuilder(bytes.Length);

        for (var i = 0; i < bytes.Length; i++) {
            var c = (char)bytes[i];
            var kept = char.IsAsciiLetterOrDigit(c) || c is '-' or '.' or '_' or '~'
                || normalize && (
                    c is '!' or '#' or '$' or '&' or '*' or '+' or ',' or '/' or ':' or ';' or '=' or '?' or '@' or '[' or ']'
                    || c == '%' && i + 2 < bytes.Length && char.IsAsciiHexDigit((char)bytes[i + 1]) && char.IsAsciiHexDigit((char)bytes[i + 2])
                );

            if (kept) {
                escaped.Append(c);
            }
            else {
                escaped.Append('%').Append(Hex[c >> 4]).Append(Hex[c & 15]);
            }
        }

        return escaped.ToString();
    }

    private static string Value(string text, bool after, bool before) {
        if (Json.Parse(text, out _) is not Ok) {
            return $"\"{Replace(text, Quoted)}\"";
        }

        var value = Replace(text.Trim(), Embedded);

        return $"{(after ? " " : "")}{value}{(before ? " " : "")}";
    }

    private static string? Embedded(char c) =>
        c is '<' or '>' or '&' or '\u2028' or '\u2029' ? $"\\u{(int)c:x4}" : null;

    private static string? Quoted(char c) => c switch {
        '\t' => "\\t",
        '\n' => "\\n",
        '\r' => "\\r",
        '\f' => "\\f",
        '\b' => "\\b",
        '\\' => "\\\\",
        '/' => "\\/",
        '"' or '\'' or '`' or '&' or '<' or '>' or '+' or '\u2028' or '\u2029' or < ' ' => $"\\u{(int)c:x4}",
        _ => null,
    };

    private static string? Templated(char c) =>
        c is '$' or '{' or '}' ? $"\\u{(int)c:x4}" : Quoted(c);

    private static string? Patterned(char c) =>
        c is '$' or '(' or ')' or '*' or '-' or '.' or '?' or '[' or ']' or '^' or '{' or '|' or '}' ? $"\\{c}" : Quoted(c);

    private static string StyleValue(string text) {
        var identifier = new StringBuilder();

        for (var i = 0; i < text.Length; i++) {
            var c = text[i];

            if (c is '\0' or '"' or '\'' or '(' or ')' or '/' or ';' or '@' or '[' or '\\' or ']' or '`' or '{' or '}' or '<' or '>'
                || c == '-' && i > 0 && text[i - 1] == '-'
            ) {
                return Unsafe;
            }

            if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_') {
                identifier.Append(char.ToLowerInvariant(c));
            }
        }

        var name = identifier.ToString();

        return name.Contains("expression") || name.Contains("mozbinding") ? Unsafe : text;
    }

    private static string? Styled(char c) => c switch {
        '\\' => "\\\\",
        '\0' or '\t' or '\n' or '\f' or '\r' or '"' or '&' or '\'' or '(' or ')' or '+' or '/' or ':' or ';' or '<' or '>' or '{' or '}' => $"\\{(int)c:x} ",
        _ => null,
    };

    private static string Replace(string text, Func<char, string?> replace) {
        StringBuilder? replaced = null;

        for (var i = 0; i < text.Length; i++) {
            if (replace(text[i]) is { } replacement) {
                replaced ??= new StringBuilder(text.Length + 16).Append(text, 0, i);
                replaced.Append(replacement);
            }
            else {
                replaced?.Append(text[i]);
            }
        }

        return replaced?.ToString() ?? text;
    }
}
