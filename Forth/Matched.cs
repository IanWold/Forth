using System.Text.RegularExpressions;

namespace Forth;

internal record Matched(Match Match, long Address, string Text, long Length) {
    public long Cell(int index) {
        if (Text.Length == Length) {
            return index;
        }

        var cell = (long)index;

        for (var i = 1; i < index; i++) {
            if (char.IsLowSurrogate(Text[i]) && char.IsHighSurrogate(Text[i - 1])) {
                cell--;
            }
        }

        return cell;
    }
}
