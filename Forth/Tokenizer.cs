namespace Forth;

public ref struct Tokenizer(ReadOnlySpan<char> text) {
    private ReadOnlySpan<char> remaining = text;

    public ReadOnlySpan<char> Current { get; private set; }

    public readonly Tokenizer GetEnumerator() => this;

    public bool MoveNext() {
        var span = remaining;

        var start = 0;
        while (start < span.Length && char.IsWhiteSpace(span[start])) {
            start++;
        }

        if (start == span.Length) {
            remaining = default;
            return false;
        }

        var end = start + 1;
        while (end < span.Length && !char.IsWhiteSpace(span[end])) {
            end++;
        }

        Current = span[start..end];
        remaining = span[end..];

        return true;
    }
}
