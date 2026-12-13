using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Forth;

public record JsonNumber(string Text);

public class Json(object? root) {
    public const int MaxDepth = 1000;

    private static readonly object True = true;
    private static readonly object False = false;

    public static Result Parse(ReadOnlySpan<char> text, out object? value) {
        var reader = new Reader(text);
        return reader.TryRead(out value) ? Result.Ok : reader.Problem!;
    }

    public static bool TryWrite(StringBuilder builder, object? value) {
        switch (value) {
            case null:
                builder.Append("null");
                break;

            case bool flag:
                builder.Append(flag ? "true" : "false");
                break;

            case JsonNumber number:
                builder.Append(number.Text);
                break;

            case string text:
                Quote(builder, text);
                break;

            case List<object?> items:
                if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
                    return false;
                }

                builder.Append('[');

                for (var i = 0; i < items.Count; i++) {
                    if (i > 0) {
                        builder.Append(',');
                    }

                    if (!TryWrite(builder, items[i])) {
                        return false;
                    }
                }

                builder.Append(']');
                break;

            case OrderedDictionary<string, object?> members:
                if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
                    return false;
                }

                builder.Append('{');

                for (var i = 0; i < members.Count; i++) {
                    var (key, member) = members.GetAt(i);

                    if (i > 0) {
                        builder.Append(',');
                    }

                    Quote(builder, key);
                    builder.Append(':');

                    if (!TryWrite(builder, member)) {
                        return false;
                    }
                }

                builder.Append('}');
                break;
        }

        return true;
    }

    public static void Quote(StringBuilder builder, ReadOnlySpan<char> text) {
        builder.Append('"');

        foreach (var c in text) {
            switch (c) {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case '\b':
                    builder.Append("\\b");
                    break;
                case '\f':
                    builder.Append("\\f");
                    break;
                case < ' ':
                    builder.Append($"\\u{(int)c:x4}");
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        builder.Append('"');
    }

    public static string Describe(object? value) => value switch {
        null => "null",
        bool flag => flag ? "true" : "false",
        JsonNumber number => number.Text,
        string => "a string",
        List<object?> => "an array",
        _ => "an object",
    };

    public Result Find(ReadOnlySpan<char> path, out object? value) {
        value = root;
        Error? missing = null;
        var i = 0;

        while (i < path.Length) {
            var segment = i;

            if (path[i] == '[' && i + 1 < path.Length && path[i + 1] == '"') {
                var key = new StringBuilder();
                i += 2;

                while (i < path.Length && path[i] != '"') {
                    if (path[i] == '\\' && i + 1 < path.Length) {
                        i++;
                    }

                    key.Append(path[i++]);
                }

                if (i + 1 >= path.Length || path[i + 1] != ']') {
                    return BadPath(path);
                }

                i += 2;
                missing ??= Member(ref value, key.ToString(), path, segment, i);
            }
            else if (path[i] == '[') {
                var start = ++i;
                var index = 0L;

                while (i < path.Length && char.IsAsciiDigit(path[i])) {
                    index = Math.Min(index * 10 + path[i++] - '0', int.MaxValue);
                }

                if (i == start || i >= path.Length || path[i] != ']') {
                    return BadPath(path);
                }

                i++;
                missing ??= Item(ref value, (int)index, path, segment, i);
            }
            else {
                if (i > 0 && path[i++] != '.') {
                    return BadPath(path);
                }

                var start = i;

                while (i < path.Length && path[i] is not ('.' or '[')) {
                    i++;
                }

                if (i == start) {
                    return BadPath(path);
                }

                missing ??= Member(ref value, path[start..i].ToString(), path, segment, i);
            }
        }

        return missing is null ? Result.Ok : missing;
    }

    private static Error? Member(ref object? value, string key, ReadOnlySpan<char> path, int segment, int end) {
        if (value is not OrderedDictionary<string, object?> members) {
            return Missing($"Requires {Where(path[..segment])} to be an object, not {Describe(value)}.");
        }

        return members.TryGetValue(key, out value) ? null : Missing($"Requires {path[..end]} to exist.");
    }

    private static Error? Item(ref object? value, int index, ReadOnlySpan<char> path, int segment, int end) {
        if (value is not List<object?> items) {
            return Missing($"Requires {Where(path[..segment])} to be an array, not {Describe(value)}.");
        }

        if (index >= items.Count) {
            return Missing($"Requires {path[..end]} to exist, but {Where(path[..segment])} has {Items(items.Count)}.");
        }

        value = items[index];
        return null;
    }

    public static string Where(ReadOnlySpan<char> path) =>
        path.IsEmpty ? "the document" : path.ToString();

    private static string Items(int count) =>
        count == 1 ? "1 item" : $"{count} items";

    private static Error BadPath(ReadOnlySpan<char> path) =>
        new(Errors.InvalidJsonPath, $"Requires a path like users[0].name, not {path}.");

    private static Error Missing(string message) =>
        new(Errors.JsonNotFound, message);

    private ref struct Reader(ReadOnlySpan<char> text) {
        private readonly ReadOnlySpan<char> text = text;
        private int position;
        private int depth;

        public Error? Problem { get; private set; }

        public bool TryRead(out object? value) {
            if (text.Length > 0 && text[0] == '\uFEFF') {
                position++;
            }

            SkipSpace();

            if (!TryValue(out value)) {
                return false;
            }

            SkipSpace();

            return position == text.Length || Fail("expected the end of the text");
        }

        private bool TryValue(out object? value) {
            value = null;

            if (position == text.Length) {
                return Fail("expected a value");
            }

            switch (text[position]) {
                case '{':
                    return TryObject(out value);

                case '[':
                    return TryArray(out value);

                case '"':
                    if (!TryString(out var content)) {
                        return false;
                    }

                    value = content;
                    return true;

                case '-' or (>= '0' and <= '9'):
                    return TryNumber(out value);

                case 't' when text[position..].StartsWith("true"):
                    position += 4;
                    value = True;
                    return true;

                case 'f' when text[position..].StartsWith("false"):
                    position += 5;
                    value = False;
                    return true;

                case 'n' when text[position..].StartsWith("null"):
                    position += 4;
                    return true;

                default:
                    return Fail("expected a value");
            }
        }

        private bool TryObject(out object? value) {
            value = null;

            if (!TryEnter()) {
                return false;
            }

            var members = new OrderedDictionary<string, object?>(StringComparer.Ordinal);
            position++;
            
            SkipSpace();

            if (position < text.Length && text[position] == '}') {
                position++;
            }
            else {
                while (true) {
                    if (position == text.Length || text[position] != '"') {
                        return Fail("expected a key in double quotes");
                    }

                    if (!TryString(out var key)) {
                        return false;
                    }

                    SkipSpace();

                    if (position == text.Length || text[position] != ':') {
                        return Fail("expected : after the key");
                    }

                    position++;

                    SkipSpace();

                    if (!TryValue(out var member)) {
                        return false;
                    }

                    members[key] = member;

                    SkipSpace();

                    if (position < text.Length && text[position] == ',') {
                        position++;
                        SkipSpace();
                    }
                    else if (position < text.Length && text[position] == '}') {
                        position++;
                        break;
                    }
                    else {
                        return Fail("expected , or } after the value");
                    }
                }
            }

            depth--;
            value = members;
            return true;
        }

        private bool TryArray(out object? value) {
            value = null;

            if (!TryEnter()) {
                return false;
            }

            var items = new List<object?>();
            position++;

            SkipSpace();

            if (position < text.Length && text[position] == ']') {
                position++;
            }
            else {
                while (true) {
                    if (!TryValue(out var item)) {
                        return false;
                    }

                    items.Add(item);
                    SkipSpace();

                    if (position < text.Length && text[position] == ',') {
                        position++;
                        SkipSpace();
                    }
                    else if (position < text.Length && text[position] == ']') {
                        position++;
                        break;
                    }
                    else {
                        return Fail("expected , or ] after the item");
                    }
                }
            }

            depth--;
            value = items;

            return true;
        }

        private bool TryEnter() {
            if (++depth > MaxDepth) {
                return Fail($"arrays and objects nested more than {MaxDepth} deep");
            }

            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
                Problem = Errors.Overflow();
                return false;
            }

            return true;
        }

        private bool TryString(out string value) {
            value = "";
            var start = ++position;

            while (position < text.Length && text[position] is not ('"' or '\\') and >= ' ') {
                position++;
            }

            if (position < text.Length && text[position] == '"') {
                value = text[start..position++].ToString();
                return true;
            }

            var builder = new StringBuilder().Append(text[start..position]);

            while (position < text.Length) {
                var c = text[position];

                if (c == '"') {
                    position++;
                    value = builder.ToString();
                    return true;
                }

                if (c < ' ') {
                    return Fail("expected an escape such as \\n in place of a control character");
                }

                if (c != '\\') {
                    builder.Append(c);
                    position++;
                    continue;
                }

                if (++position == text.Length) {
                    break;
                }

                switch (text[position]) {
                    case '"' or '\\' or '/':
                        builder.Append(text[position]);
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'f':
                        builder.Append('\f');
                        break;
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'u' when position + 4 < text.Length && ushort.TryParse(text.Slice(position + 1, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code):
                        builder.Append((char)code);
                        position += 4;
                        break;
                    case 'u':
                        return Fail("expected 4 hexadecimal digits after \\u");
                    default:
                        return Fail("expected an escape such as \\n or \\u0041 after \\");
                }

                position++;
            }

            return Fail("expected \" at the end of the string");
        }

        private bool TryNumber(out object? value) {
            value = null;
            var start = position;

            if (text[position] == '-') {
                position++;
            }

            if (position < text.Length && text[position] == '0') {
                position++;
            }
            else if (!TryDigits()) {
                return false;
            }

            if (position < text.Length && text[position] == '.') {
                position++;

                if (!TryDigits()) {
                    return false;
                }
            }

            if (position < text.Length && text[position] is 'e' or 'E') {
                position++;

                if (position < text.Length && text[position] is '+' or '-') {
                    position++;
                }

                if (!TryDigits()) {
                    return false;
                }
            }

            value = new JsonNumber(text[start..position].ToString());

            return true;
        }

        private bool TryDigits() {
            var start = position;

            while (position < text.Length && char.IsAsciiDigit(text[position])) {
                position++;
            }

            return position > start || Fail("expected a digit");
        }

        private void SkipSpace() {
            while (position < text.Length && text[position] is ' ' or '\t' or '\n' or '\r') {
                position++;
            }
        }

        private bool Fail(string expected) {
            var before = text[..position];
            var line = before.Count('\n') + 1;
            var column = position - before.LastIndexOf('\n');

            Problem = new Error(Errors.InvalidJson, $"Invalid JSON at line {line}, column {column}: {expected}.");

            return false;
        }
    }
}

public class JsonWriter {
    public long Length { get; private set; }
    public Stack<char> Open { get; } = new();
    public long Last { get; private set; }
    public long Significant { get; private set; }

    private bool quoted;
    private bool escaped;

    public void Scan(ReadOnlySpan<long> cells) {
        foreach (var cell in cells) {
            if (quoted) {
                if (escaped) {
                    escaped = false;
                }
                else if (cell == '\\') {
                    escaped = true;
                }
                else if (cell == '"') {
                    quoted = false;
                }
            }
            else if (cell == '"') {
                quoted = true;
            }
            else if (cell is '{' or '[') {
                Open.Push((char)cell);
            }
            else if (cell is '}' or ']' && Open.Count > 0) {
                Open.Pop();
            }

            Last = cell;

            if (cell is not (' ' or '\t' or '\n' or '\r')) {
                Significant = cell;
            }
        }

        Length += cells.Length;
    }
}
