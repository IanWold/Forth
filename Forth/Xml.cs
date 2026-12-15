using System.Text;

namespace Forth;

public class XmlElement(string name) {
    public string Name { get; } = name;
    public List<string>? Attributes { get; set; }
    public List<object>? Children { get; set; }

    public string? Attribute(ReadOnlySpan<char> name) {
        if (Attributes is { } attributes) {
            for (var i = 0; i < attributes.Count; i += 2) {
                if (name.SequenceEqual(attributes[i])) {
                    return attributes[i + 1];
                }
            }
        }

        return null;
    }

    public string Text() {
        if (Children is not { } children) {
            return "";
        }

        if (children is [string only]) {
            return only;
        }

        var builder = new StringBuilder();
        var pending = new List<object>();

        for (var i = children.Count - 1; i >= 0; i--) {
            pending.Add(children[i]);
        }

        while (pending.Count > 0) {
            var next = pending[^1];
            pending.RemoveAt(pending.Count - 1);

            if (next is string text) {
                builder.Append(text);
            }
            else if (((XmlElement)next).Children is { } inner) {
                for (var i = inner.Count - 1; i >= 0; i--) {
                    pending.Add(inner[i]);
                }
            }
        }

        return builder.ToString();
    }

    public int Count(string name) {
        var count = 0;

        if (Children is { } children) {
            foreach (var child in children) {
                if (child is XmlElement element && (name == "*" || element.Name == name)) {
                    count++;
                }
            }
        }

        return count;
    }
}

public class Xml(XmlElement root) {
    private XmlElement? lastParent;
    private string? lastName;
    private int lastMatch;
    private int lastChild;

    public static Result Parse(ReadOnlySpan<char> text, out XmlElement? root) {
        var reader = new Reader(text);
        return reader.TryRead(out root) ? Result.Ok : reader.Problem!;
    }

    public Result Find(ReadOnlySpan<char> path, out object value, out int count) {
        var element = root;
        value = root;
        count = 1;
        var i = 0;

        while (i < path.Length) {
            var segment = i;
            string name;

            if (path[i] == '[' && i + 1 < path.Length && path[i + 1] == '"') {
                var quoted = new StringBuilder();
                i += 2;

                while (i < path.Length && path[i] != '"') {
                    if (path[i] == '\\' && i + 1 < path.Length) {
                        i++;
                    }

                    quoted.Append(path[i++]);
                }

                if (i + 1 >= path.Length || path[i + 1] != ']' || quoted.Length == 0) {
                    return BadPath(path);
                }

                i += 2;
                name = quoted.ToString();
            }
            else {
                if (i > 0 && path[i++] != '.') {
                    return BadPath(path);
                }

                if (i < path.Length && path[i] == '@') {
                    if (i + 1 == path.Length) {
                        return BadPath(path);
                    }

                    count = -1;

                    if (element.Attribute(path[(i + 1)..]) is not { } attribute) {
                        return Missing($"Requires {path} to exist.");
                    }

                    value = attribute;

                    return Result.Ok;
                }

                var start = i;

                while (i < path.Length && path[i] is not ('.' or '[' or '@')) {
                    i++;
                }

                if (i == start) {
                    return BadPath(path);
                }

                name = path[start..i].ToString();
            }

            var index = -1;

            if (i < path.Length && path[i] == '[' && i + 1 < path.Length && path[i + 1] != '"') {
                var start = ++i;
                index = 0;

                while (i < path.Length && char.IsAsciiDigit(path[i])) {
                    index = (int)Math.Min(index * 10L + path[i++] - '0', int.MaxValue);
                }

                if (i == start || i >= path.Length || path[i] != ']') {
                    return BadPath(path);
                }

                i++;
            }

            var parent = element;

            if (Child(parent, name, Math.Max(index, 0)) is not { } child) {
                count = 0;
                var found = parent.Count(name);

                return Missing(index < 0 || found == 0 ? $"Requires {path[..i]} to exist." : $"Requires {path[..i]} to exist, but {Where(path[..segment])} has {found} {(name == "*" ? "" : $"{name} ")}{(found == 1 ? "element" : "elements")}.");
            }

            element = child;
            value = child;
            count = index < 0 && i == path.Length ? parent.Count(name) : 1;
        }

        return Result.Ok;
    }

    private XmlElement? Child(XmlElement parent, string name, int index) {
        if (parent.Children is not { } children) {
            return null;
        }

        var resume = ReferenceEquals(parent, lastParent) && name == lastName && index >= lastMatch;
        var match = resume ? lastMatch : 0;

        for (var i = resume ? lastChild : 0; i < children.Count; i++) {
            if (children[i] is XmlElement child && (name == "*" || child.Name == name)) {
                if (match == index) {
                    if (index > 0) {
                        (lastParent, lastName, lastMatch, lastChild) = (parent, name, match, i);
                    }

                    return child;
                }

                match++;
            }
        }

        return null;
    }

    public static string Where(ReadOnlySpan<char> path) =>
        path.IsEmpty ? "the root element" : path.TrimEnd('.').ToString();

    private static Error BadPath(ReadOnlySpan<char> path) =>
        new(Errors.InvalidXmlPath, $"Requires a path like channel.item[0].title or link.@href, not {path}.");

    private static Error Missing(string message) =>
        new(Errors.XmlNotFound, message);

    private ref struct Reader(ReadOnlySpan<char> text) {
        private readonly ReadOnlySpan<char> text = text;
        private int position;

        public Error? Problem { get; private set; }

        public bool TryRead(out XmlElement? root) {
            root = null;

            if (text.Length > 0 && text[0] == '﻿') {
                position++;
            }

            if (!TrySkipMisc(prolog: true)) {
                return false;
            }

            if (position == text.Length || text[position] != '<') {
                return Fail("expected an element");
            }

            if (!TryElements(out root)) {
                return false;
            }

            if (!TrySkipMisc(prolog: false)) {
                return false;
            }

            return position == text.Length || Fail("expected the end of the text");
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

        private bool TryElements(out XmlElement? root) {
            root = null;
            var open = new List<object>();

            while (true) {
                position++;

                if (!TryName(out var name)) {
                    return false;
                }

                var element = new XmlElement(name);

                if (open.Count > 0) {
                    Add((XmlElement)open[^1], element);
                }
                else {
                    root = element;
                }

                if (!TryAttributes(element, out var empty)) {
                    return false;
                }

                if (!empty) {
                    open.Add(element);
                }

                while (open.Count > 0) {
                    var parent = (XmlElement)open[^1];

                    if (!TryText(parent)) {
                        return false;
                    }

                    if (position == text.Length) {
                        return Fail($"expected </{parent.Name}>");
                    }

                    if (Starts("</")) {
                        var tag = position;
                        position += 2;

                        if (text[position..].StartsWith(parent.Name)) {
                            position += parent.Name.Length;
                            SkipSpace();
                        }

                        if (position == text.Length || text[position] != '>') {
                            position = tag;

                            return Fail($"expected </{parent.Name}>");
                        }

                        position++;
                        open.RemoveAt(open.Count - 1);
                    }
                    else if (Starts("<!--")) {
                        if (!TrySkipPast("-->")) {
                            return false;
                        }
                    }
                    else if (Starts("<?")) {
                        if (!TrySkipPast("?>")) {
                            return false;
                        }
                    }
                    else if (Starts("<![CDATA[")) {
                        position += 9;
                        var start = position;

                        if (!TrySkipPast("]]>")) {
                            return false;
                        }

                        var content = text[start..(position - 3)];

                        if (!content.IsEmpty) {
                            Add(parent, content.Contains('\r') ? content.ToString().Replace("\r\n", "\n").Replace('\r', '\n') : content.ToString());
                        }
                    }
                    else if (Starts("<!")) {
                        return Fail("expected an element, a comment or CDATA");
                    }
                    else {
                        break;
                    }
                }

                if (open.Count == 0) {
                    return true;
                }
            }
        }

        private bool TryAttributes(XmlElement element, out bool empty) {
            empty = false;

            while (true) {
                var spaced = SkipSpace();

                if (Starts("/>")) {
                    position += 2;
                    empty = true;

                    return true;
                }

                if (position < text.Length && text[position] == '>') {
                    position++;

                    return true;
                }

                if (!spaced || position == text.Length) {
                    return Fail("expected a space, > or />");
                }

                if (!TryName(out var name)) {
                    return false;
                }

                if (element.Attribute(name) is not null) {
                    return Fail($"expected only one {name} attribute");
                }

                SkipSpace();

                if (position == text.Length || text[position] != '=') {
                    return Fail("expected = after the attribute's name");
                }

                position++;
                SkipSpace();

                if (!TryValue(out var value)) {
                    return false;
                }

                element.Attributes ??= [];
                element.Attributes.Add(name);
                element.Attributes.Add(value);
            }
        }

        private bool TryValue(out string value) {
            value = "";

            if (position == text.Length || text[position] is not ('"' or '\'')) {
                return Fail("expected the attribute's value in quotes");
            }

            var quote = text[position++];
            var start = position;
            StringBuilder? builder = null;

            while (position < text.Length && text[position] != quote) {
                var c = text[position];

                if (c == '<') {
                    return Fail("expected &lt; in place of < in the attribute's value");
                }

                if (c is '&' or '\t' or '\n' or '\r' || c < ' ') {
                    builder ??= new StringBuilder();
                    builder.Append(text[start..position]);

                    if (c == '&') {
                        if (!TryReference(builder)) {
                            return false;
                        }
                    }
                    else if (c < ' ' && c is not ('\t' or '\n' or '\r')) {
                        return Fail("expected a character that XML allows, not a control character");
                    }
                    else {
                        builder.Append(' ');
                        position += c == '\r' && position + 1 < text.Length && text[position + 1] == '\n' ? 2 : 1;
                    }

                    start = position;
                    continue;
                }

                position++;
            }

            if (position == text.Length) {
                return Fail($"expected {quote} at the end of the attribute's value");
            }

            value = builder is null ? text[start..position].ToString() : builder.Append(text[start..position]).ToString();
            position++;

            return true;
        }

        private bool TryText(XmlElement parent) {
            var start = position;
            StringBuilder? builder = null;

            while (position < text.Length && text[position] != '<') {
                var c = text[position];

                if (c is '&' or '\r' || c < ' ' && c is not ('\t' or '\n')) {
                    builder ??= new StringBuilder();
                    builder.Append(text[start..position]);

                    if (c == '&') {
                        if (!TryReference(builder)) {
                            return false;
                        }
                    }
                    else if (c == '\r') {
                        builder.Append('\n');
                        position += position + 1 < text.Length && text[position + 1] == '\n' ? 2 : 1;
                    }
                    else {
                        return Fail("expected a character that XML allows, not a control character");
                    }

                    start = position;
                    continue;
                }

                position++;
            }

            if (builder is not null) {
                Add(parent, builder.Append(text[start..position]).ToString());
            }
            else if (position > start) {
                Add(parent, text[start..position].ToString());
            }

            return true;
        }

        private bool TryReference(StringBuilder builder) {
            var start = ++position;

            if (position < text.Length && text[position] == '#') {
                var hex = ++position < text.Length && text[position] == 'x';
                position += hex ? 1 : 0;
                var digits = position;
                var code = 0;

                while (position < text.Length && (hex ? char.IsAsciiHexDigit(text[position]) : char.IsAsciiDigit(text[position]))) {
                    var digit = text[position++];
                    code = Math.Min(code * (hex ? 16 : 10) + (digit <= '9' ? digit - '0' : (digit | 0x20) - 'a' + 10), 0x110000);
                }

                if (position == digits || position == text.Length || text[position] != ';') {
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

            if (!TryName(out var name) || position == text.Length || text[position] != ';') {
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

            if (position < text.Length && IsNameStart(text[position])) {
                position++;

                while (position < text.Length && (IsNameStart(text[position]) || char.IsAsciiDigit(text[position]) || text[position] is '-' or '.' or '·')) {
                    position++;
                }
            }

            name = text[start..position].ToString();

            return position > start || Fail("expected a name");
        }

        private static bool IsNameStart(char c) =>
            char.IsAsciiLetter(c) || c is '_' or ':' || c >= 'À' && c is not ('×' or '÷') && !char.IsWhiteSpace(c);

        private bool TrySkipDoctype() {
            var depth = 0;
            position += 9;

            while (position < text.Length) {
                var c = text[position];

                if (c is '"' or '\'') {
                    var close = text[(position + 1)..].IndexOf(c);

                    if (close < 0) {
                        break;
                    }

                    position += close + 2;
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

        private bool TrySkipPast(string end) {
            var found = text[position..].IndexOf(end);

            if (found < 0) {
                position = text.Length;

                return Fail($"expected {end}");
            }

            position += found + end.Length;

            return true;
        }

        private readonly bool Starts(string prefix) =>
            text[position..].StartsWith(prefix);

        private bool SkipSpace() {
            var start = position;

            while (position < text.Length && text[position] is ' ' or '\t' or '\n' or '\r') {
                position++;
            }

            return position > start;
        }

        private static void Add(XmlElement parent, object child) {
            parent.Children ??= [];
            parent.Children.Add(child);
        }

        private bool Fail(string expected) {
            var before = text[..position];
            var line = before.Count('\n') + 1;
            var column = 1;

            foreach (var c in before[(before.LastIndexOf('\n') + 1)..]) {
                column += char.IsLowSurrogate(c) ? 0 : 1;
            }

            Problem = new Error(Errors.InvalidXml, $"Invalid XML at line {line}, column {column}: {expected}.");

            return false;
        }
    }
}
