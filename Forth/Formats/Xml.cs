namespace Forth;

internal class Xml(XmlElement root) {
    public const int MaxDepth = 1000;
    public const int MaxAttributes = 10000;

    private XmlElement? lastParent;
    private string? lastName;
    private int lastMatch;
    private int lastChild;

    public static Result Parse(ReadOnlySpan<char> text, out XmlElement? root) {
        root = null;
        var tokens = new XmlTokenizer(text);
        var builder = new XmlBuilder();

        while (tokens.TryNext(out var token)) {
            if (token == XmlToken.Done) {
                return Result.Ok;
            }

            if (builder.Take(token, tokens) is { } element) {
                root = element;
            }
        }

        return tokens.Problem!;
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
                var start = i + 2;
                var close = path[start..].IndexOf('"');

                if (close <= 0 || start + close + 1 >= path.Length || path[start + close + 1] != ']') {
                    return BadPath(path);
                }

                name = path.Slice(start, close).ToString();
                i = start + close + 2;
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

    public static Result Steps(ReadOnlySpan<char> path, out List<string> steps) {
        steps = [];
        var i = 0;

        while (i < path.Length) {
            if (path[i] == '[' && i + 1 < path.Length && path[i + 1] == '"') {
                var start = i + 2;
                var close = path[start..].IndexOf('"');

                if (close <= 0 || start + close + 1 >= path.Length || path[start + close + 1] != ']') {
                    return BadSteps(path);
                }

                steps.Add(path.Slice(start, close).ToString());
                i = start + close + 2;
                continue;
            }

            if (i > 0 && path[i++] != '.') {
                return BadSteps(path);
            }

            var begin = i;

            while (i < path.Length && path[i] is not ('.' or '[' or '@')) {
                i++;
            }

            if (i == begin) {
                return BadSteps(path);
            }

            steps.Add(path[begin..i].ToString());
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

    private static Error BadSteps(ReadOnlySpan<char> path) =>
        new(Errors.InvalidXmlPath, $"Requires a path like channel.item, without an index or an attribute, not {path}.");

    private static Error Missing(string message) =>
        new(Errors.XmlNotFound, message);
}
