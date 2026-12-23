using System.Text;

namespace Forth;

internal class XmlElement(string name) {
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
