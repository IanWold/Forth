namespace Forth;

public class Project(string folder) {
    public const string FileName = "project.fth";

    private static readonly WordList Comments = new(0, "COMMENTS", new(StringComparer.OrdinalIgnoreCase) {
        ["\\"] = Words.Dictionary["\\"],
        ["("] = Words.Dictionary["("],
    });

    public string Folder => folder;
    public string? Main { get; set; }
    public string? Output { get; set; }
    public Release? Needs { get; set; }
    public List<Dependency> Dependencies { get; } = [];

    public static bool IsName(ReadOnlySpan<char> name) {
        if (name.IsEmpty || name[0] == '-') {
            return false;
        }

        foreach (var c in name) {
            if (!char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c != '-') {
                return false;
            }
        }

        return true;
    }

    public static (Project Project, Result Result) Read(State state, Stream stream, string path, string folder, bool bundled = false) {
        var order = state.Order.ToArray();
        var current = state.Current;
        var previous = state.Project;
        var project = state.Project = new Project(folder);

        state.SetOrder([state.WordLists.First(list => list.Name == "PROJECT"), Comments]);

        try {
            return (project, Interpreter.RunFile(state, state.OpenFile(new StreamChannel(stream, binary: false, path)), path, bundled, Interpret));
        }
        finally {
            state.SetOrder(order);
            state.Current = current;
            state.Project = previous;
        }

        static Result Interpret(State state) {
            var tokens = state.Tokens;

            for (var token = tokens.Next(); !token.IsEmpty; token = tokens.Next()) {
                var result = state.TryFind(token, out var word) ? word.Action(state) : new Error(Errors.Undefined, "Only project words can be used here.");

                if (result is not Ok) {
                    return result is Error error ? error.Within(token) : result;
                }
            }

            return Result.Ok;
        }
    }
}

public record Dependency(string Name, string Url, string Tag);

public readonly record struct Release(int Major, int Minor, int Patch, string Label) : IComparable<Release> {
    public static Release? Current { get; } = AppContext.GetData("IansForth.Release") is string { Length: > 0 } text ? Parse(text, tagged: false) : null;

    public static Release? Parse(string text, bool tagged) {
        var span = text.AsSpan();

        if (tagged) {
            if (!span.StartsWith('v')) {
                return null;
            }

            span = span[1..];
        }

        var dash = span.IndexOf('-');
        var label = dash >= 0 ? span[(dash + 1)..].ToString() : "";
        var numbers = (dash >= 0 ? span[..dash] : span).ToString().Split('.');

        if (dash >= 0 && (label.Length == 0 || label.Split('.').Any(part => part.Length == 0 || !part.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')))) {
            return null;
        }

        return numbers is [var major, var minor, var patch] && Number(major) is int a && Number(minor) is int b && Number(patch) is int c
            ? new Release(a, b, c, label)
            : null;

        static int? Number(string part) =>
            part.Length > 0 && part.All(char.IsAsciiDigit) && (part.Length == 1 || part[0] != '0') && int.TryParse(part, out var value) ? value : null;
    }

    public int CompareTo(Release other) {
        var order = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));

        if (order != 0 || Label == other.Label) {
            return order;
        }

        if (Label.Length == 0 || other.Label.Length == 0) {
            return Label.Length == 0 ? 1 : -1;
        }

        var mine = Label.Split('.');
        var theirs = other.Label.Split('.');

        for (var i = 0; i < Math.Min(mine.Length, theirs.Length); i++) {
            var (a, b) = (mine[i], theirs[i]);
            var numbers = (a.All(char.IsAsciiDigit), b.All(char.IsAsciiDigit));
            var part = numbers switch {
                (true, true) => a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b),
                (true, false) => -1,
                (false, true) => 1,
                _ => string.CompareOrdinal(a, b),
            };

            if (part != 0) {
                return part;
            }
        }

        return mine.Length.CompareTo(theirs.Length);
    }

    public static bool operator <(Release left, Release right) => left.CompareTo(right) < 0;

    public static bool operator >(Release left, Release right) => left.CompareTo(right) > 0;

    public override string ToString() =>
        Label.Length > 0 ? $"{Major}.{Minor}.{Patch}-{Label}" : $"{Major}.{Minor}.{Patch}";
}
