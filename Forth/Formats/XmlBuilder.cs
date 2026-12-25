using System.Runtime.CompilerServices;

namespace Forth;

internal class XmlBuilder {
    private readonly List<XmlElement> open = [];

    public bool Building => open.Count > 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public XmlElement? Take(XmlToken token, in XmlTokenizer tokens) {
        switch (token) {
            case XmlToken.Start:
                var element = new XmlElement(tokens.Name) { Attributes = tokens.Attributes };

                if (open.Count > 0) {
                    Add(open[^1], element);
                }

                open.Add(element);
                break;
            case XmlToken.Text:
                Add(open[^1], tokens.Text);
                break;
            case XmlToken.End:
                var closed = open[^1];
                open.RemoveAt(open.Count - 1);

                return open.Count == 0 ? closed : null;
        }

        return null;
    }

    private static void Add(XmlElement parent, object child) {
        parent.Children ??= [];
        parent.Children.Add(child);
    }
}
