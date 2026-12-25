namespace Forth;

internal static class Contract {
    public static string Groups(string text, int start) {
        var end = text.IndexOf(')', start);

        if (end < 0) {
            return "";
        }

        var groups = text.Substring(start, end + 1 - start);

        while (true) {
            start = end + 1;

            while (start < text.Length && char.IsWhiteSpace(text[start])) {
                start++;
            }

            if (start + 1 >= text.Length || text[start] != '(' || !char.IsWhiteSpace(text[start + 1]) || (end = text.IndexOf(')', start)) < 0) {
                return groups;
            }

            var group = text.Substring(start, end + 1 - start);

            if (Parse(group.AsSpan()) is not null) {
                groups = $"{groups} {group}";
            }
        }
    }

    public static Effect? Parse(ReadOnlySpan<char> text) {
        const int Most = 8;
        Span<int> takes = stackalloc int[2];
        Span<int> leaves = stackalloc int[2 * Most];
        Span<int> alternatives = [1, 1];
        Span<bool> zero = stackalloc bool[Most];
        Span<int> groupTakes = stackalloc int[2];
        Span<int> groupLeaves = stackalloc int[2 * Most];
        Span<bool> groupZero = stackalloc bool[Most];
        var declared = 0;
        var bigs = 0;

        while (text.IndexOf('(') is var start and >= 0) {
            text = text[(start + 1)..];

            var end = text.IndexOf(')');
            if (end < 0) {
                break;
            }

            var group = text[..end];
            text = text[(end + 1)..];

            var dashes = 0;
            var scan = group;

            while (Token(ref scan) is { IsEmpty: false } token) {
                dashes += token is "--" ? 1 : 0;
            }

            if (dashes == 0) {
                continue;
            }

            if (dashes > 1) {
                return null;
            }

            var rest = group;
            var initial = Token(ref group) is [var letter, ':'] ? Stack(letter) : 0;
            var stack = initial;
            var mentioned = 1 << initial;
            var results = false;
            var alternative = 0;
            var groupBigs = 0;

            groupTakes.Clear();
            groupLeaves.Clear();
            groupZero.Clear();

            while (Token(ref rest) is { IsEmpty: false } token) {
                if (token is "--") {
                    results = true;
                    stack = initial;
                    continue;
                }

                if (token is [_, ':']) {
                    stack = Stack(token[0]);
                    mentioned |= 1 << stack;
                    continue;
                }

                if (token is "|") {
                    if (!results || ++alternative == Most) {
                        return Effect.Unknown;
                    }

                    stack = initial;
                    continue;
                }

                if (token[0] == '"') {
                    while (token is not [_, .., '"'] && !rest.IsEmpty) {
                        token = Token(ref rest);
                    }

                    continue;
                }

                if (token.Contains("..", StringComparison.Ordinal) || token is ['i' or 'j' or 'k' or 'I' or 'J' or 'K', '*', 'x' or 'X']) {
                    return Effect.Unknown;
                }

                if (stack > 1) {
                    groupBigs += stack == 2 && !results ? 1 : 0;
                    continue;
                }

                var cells = stack == 0 ? Kinds.Cells(token) : 1;

                if (!results) {
                    groupTakes[stack] += cells;
                }
                else {
                    groupLeaves[2 * alternative + stack] += cells;

                    if (stack == 0) {
                        groupZero[alternative] = token is "0" || token.Equals("false", StringComparison.OrdinalIgnoreCase);
                    }
                }
            }

            for (var each = 0; each < 2; each++) {
                if ((mentioned & ~declared & 1 << each) == 0) {
                    continue;
                }

                takes[each] = groupTakes[each];
                alternatives[each] = alternative + 1;

                for (var i = 0; i <= alternative; i++) {
                    leaves[2 * i + each] = groupLeaves[2 * i + each];

                    if (each == 0) {
                        zero[i] = groupZero[i];
                    }
                }

                declared |= 1 << each;
            }

            if ((mentioned & ~declared & 4) != 0) {
                bigs = groupBigs;
            }

            declared |= mentioned & 12;
        }

        if (declared == 0) {
            return null;
        }

        if (alternatives[0] > 1 && alternatives[1] > 1 && alternatives[0] != alternatives[1]) {
            return Effect.Unknown;
        }

        var floats = (declared & 2) != 0;
        Effect? succeeded = null;
        Effect? failed = null;

        for (var i = 0; i < Math.Max(alternatives[0], alternatives[1]); i++) {
            var cells = leaves[2 * (alternatives[0] > 1 ? i : 0)];
            var reals = leaves[2 * (alternatives[1] > 1 ? i : 0) + 1];
            ref var effect = ref (alternatives[0] > 1 && zero[i] ? ref failed : ref succeeded);

            if (effect is null) {
                effect = new(takes[0], cells, takes[1], reals, floats) { BigsTaken = bigs };
            }
            else if (effect.Leaves != cells || effect.FloatsLeft != reals) {
                return Effect.Unknown;
            }
        }

        return succeeded is null ? failed
            : failed is null || failed.Leaves == succeeded.Leaves && failed.FloatsLeft == succeeded.FloatsLeft ? succeeded
            : new(takes[0], succeeded.Leaves, takes[1], succeeded.FloatsLeft, floats, failed) { BigsTaken = bigs };

        static int Stack(char letter) => char.ToUpperInvariant(letter) switch {
            'S' => 0,
            'F' => 1,
            'B' => 2,
            _ => 3,
        };

        static ReadOnlySpan<char> Token(ref ReadOnlySpan<char> text) {
            text = text.TrimStart(' ');

            var end = text.IndexOf(' ');
            var token = end < 0 ? text : text[..end];

            text = end < 0 ? [] : text[end..];

            return token;
        }
    }
}
