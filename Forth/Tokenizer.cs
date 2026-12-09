using System.Runtime.CompilerServices;

namespace Forth;

public class Tokenizer {
    private string text = "";
    private int position;

    public void Reset(string line) {
        text = line;
        position = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<char> Next() {
        var span = text.AsSpan(position);

        var start = 0;
        while (start < span.Length && char.IsWhiteSpace(span[start])) {
            start++;
        }

        var end = start;
        while (end < span.Length && !char.IsWhiteSpace(span[end])) {
            end++;
        }

        position += Math.Min(end + 1, span.Length);
        return span[start..end];
    }

    public ReadOnlySpan<char> Next(char delimiter) {
        while (position < text.Length && text[position] == delimiter) {
            position++;
        }

        return ReadUntil(delimiter, out _);
    }

    public ReadOnlySpan<char> ReadUntil(char delimiter, char escape, out bool found) {
        var rest = text.AsSpan(position);

        for (var i = 0; i < rest.Length; i++) {
            if (rest[i] == escape) {
                i++;
            }
            else if (rest[i] == delimiter) {
                found = true;
                position += i + 1;
                return rest[..i];
            }
        }

        found = false;
        position = text.Length;
        return rest;
    }

    public ReadOnlySpan<char> ReadUntil(char delimiter, out bool found) {
        var rest = text.AsSpan(position);
        var end = rest.IndexOf(delimiter);
        found = end >= 0;

        if (found) {
            position += end + 1;
            return rest[..end];
        }

        position = text.Length;
        return rest;
    }

    public void SkipLine() =>
        position = text.Length;
}
