namespace Forth;

internal class Project(string folder) {
    public const string FileName = "project.fth";

    private static readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> Readable = new Dictionary<string, Word>(Words.Lists["PROJECT"], StringComparer.OrdinalIgnoreCase) {
        ["\\"] = Words.Dictionary["\\"],
        ["("] = Words.Dictionary["("],
    }.GetAlternateLookup<ReadOnlySpan<char>>();

    public string Folder => folder;
    public string? Main { get; set; }
    public string? Output { get; set; }
    public Release? Needs { get; set; }
    public (int Line, int Column) NeedsAt { get; set; }
    public List<Dependency> Dependencies { get; } = [];
    public List<string> Embeds { get; } = [];

    public static string? Refusal(string who, Release? needs, Release? running) =>
        needs is { } version && running is { } current && current < version
            ? $"{who} needs Ian's Forth {version} or newer, and this is {current}."
            : null;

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
        var previous = state.Project;
        var project = state.Project = new Project(folder);

        try {
            return (project, Interpreter.RunFile(state, state.OpenFile(Fid.Of(stream, binary: false, path)), path, bundled, Interpret));
        }
        finally {
            state.Project = previous;
        }

        static Result Interpret(State state) {
            var tokens = state.Tokens;

            for (var token = tokens.Next(); !token.IsEmpty; token = tokens.Next()) {
                state.TokenStart = tokens.Start;

                var result = Readable.TryGetValue(token, out var word) ? word.Action(state) : new Error(Errors.Undefined, "Only project words can be used here.");

                if (result is not Ok) {
                    return result is Error error ? error.Within(token) : result;
                }
            }

            return Result.Ok;
        }
    }
}
