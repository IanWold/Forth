namespace Forth;

internal static class TestLines {
    public static string? Refusal(string text, int chosen) {
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var opened = 0;
        string? closing = null;

        for (var number = 1; number <= lines.Length; number++) {
            var line = lines[number - 1];
            var at = 0;

            while (Next(line, ref at) is { } token) {
                if (closing is not null) {
                    if (token.EndsWith(closing, StringComparison.Ordinal)) {
                        closing = null;
                    }

                    continue;
                }

                switch (token.ToUpperInvariant()) {
                    case "\\" or "TESTING":
                        at = line.Length;
                        break;

                    case "(":
                        closing = Until(line, ref at, ')');
                        break;

                    case ".(":
                        Until(line, ref at, ')');
                        break;

                    case var quoting when quoting.EndsWith('"') && !quoting.StartsWith('"'):
                        Until(line, ref at, '"');
                        break;

                    case "T{" or "FOR-ALL" when number == chosen:
                        return null;

                    case "T{":
                        opened = number;
                        break;

                    case "}T" when opened > 0 && opened < chosen && number >= chosen:
                        return $"No test starts on this line; the test on it starts on line {opened}.";

                    case "}T":
                        opened = 0;
                        break;
                }
            }
        }

        return "No test starts on this line.";
    }

    private static string? Next(string line, ref int at) {
        while (at < line.Length && char.IsWhiteSpace(line[at])) {
            at++;
        }

        var start = at;

        while (at < line.Length && !char.IsWhiteSpace(line[at])) {
            at++;
        }

        return at > start ? line[start..at] : null;
    }

    private static string? Until(string line, ref int at, char delimiter) {
        var end = line.IndexOf(delimiter, Math.Min(at + 1, line.Length));

        if (end < 0) {
            at = line.Length;
            return delimiter.ToString();
        }

        at = end + 1;
        return null;
    }
}
