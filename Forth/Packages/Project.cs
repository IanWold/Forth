using System.Diagnostics;

namespace Forth;

internal class Project(string folder) {
    public const string FileName = "project.fth";

    private static readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> Lookup = new Dictionary<string, Word>(Words.Lists["PROJECT"], StringComparer.OrdinalIgnoreCase) {
        ["\\"] = Words.Dictionary["\\"],
        ["("] = Words.Dictionary["("],
    }.GetAlternateLookup<ReadOnlySpan<char>>();

    public static IEnumerable<Word> Readable => Lookup.Dictionary.Values;

    public string Folder => folder;
    public string? Main { get; set; }
    public string? Output { get; set; }
    public Release? Needs { get; set; }
    public (int Line, int Column) NeedsAt { get; set; }
    public List<Dependency> Dependencies { get; } = [];
    public List<string> Embeds { get; } = [];
    public List<Statement> Statements { get; } = [];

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

    public static Word Directive(string name) {
        var directive = name switch {
            "DEPENDS" => new Directive(
                "a name, a URL and a tag",
                repeats: true,
                [
                    (project, package) =>
                        !IsName(package)
                            ? $"{package} isn't a package name, which has only lowercase letters, digits and hyphens."
                            : project.Statements.Find(statement => statement.Directive == "DEPENDS" && statement.Arguments[0] == package) is { } named
                                ? $"Line {named.Line} already has DEPENDS {package}."
                                : null,
                    null,
                    (_, tag) => Release.Parse(tag, tagged: true) is null ? $"{tag} isn't a tag such as v1.2.0." : null,
                ],
                (project, statement) => project.Dependencies.Add(new(statement.Arguments[0], statement.Arguments[1], statement.Arguments[2]))
            ),

            "MAIN" => new Directive("a file name", repeats: false, [null], (project, statement) => project.Main = statement.Arguments[0]),
            "OUTPUT" => new Directive("a name", repeats: false, [null], (project, statement) => project.Output = statement.Arguments[0]),
            "EMBED" => new Directive("a pattern", repeats: true, [null], (project, statement) => project.Embeds.Add(statement.Arguments[0])),

            "IANS-FORTH" => new Directive(
                "a version",
                repeats: false,
                [(_, version) => Release.Parse(version, tagged: version.StartsWith('v')) is null ? $"{version} isn't a version such as 0.9.0." : null],
                (project, statement) => {
                    project.Needs = Release.Parse(statement.Arguments[0], tagged: statement.Arguments[0].StartsWith('v'));
                    project.NeedsAt = (statement.Line, statement.Column);
                }
            ),

            _ => throw new UnreachableException(),
        };

        return new(state => Direct(state, name, directive));
    }

    private static Result Direct(State state, string name, Directive directive) {
        (int Line, int Column) at = state.Reading() is ({ } file, var column) ? (file.Line, column) : default;
        var parts = new string[directive.Checks.Length];
        var columns = new int[parts.Length];

        for (var i = 0; i < parts.Length; i++) {
            var token = state.Tokens.Next();

            if (token.IsEmpty) {
                return Errors.Argument($"Requires {directive.Needs}.");
            }

            parts[i] = token.ToString();
            columns[i] = state.Tokens.Start + 1;
        }

        var project = state.Project ?? new Project(WorkingFolder.Current ?? "");

        if (!directive.Repeats && project.Statements.Find(statement => statement.Directive == name) is { } given) {
            return Errors.Argument($"Line {given.Line} already has {name}.");
        }

        for (var i = 0; i < parts.Length; i++) {
            if (directive.Checks[i]?.Invoke(project, parts[i]) is { } problem) {
                state.TokenStart = columns[i] - 1;
                return Errors.Argument(problem);
            }
        }

        var statement = new Statement(name, at.Line, at.Column, parts, columns);

        directive.Apply(project, statement);
        project.Statements.Add(statement);

        return Result.Ok;
    }

    public static (Project Project, Result Result) Read(State state, Stream stream, string path, string folder, bool bundled = false, Action<Error>? problem = null) {
        Result Interpret(State state) {
            var tokens = state.Tokens;
            var stray = false;

            for (var token = tokens.Next(); !token.IsEmpty; token = tokens.Next()) {
                state.TokenStart = tokens.Start;

                var known = Lookup.TryGetValue(token, out var word);

                if (stray && !known) {
                    continue;
                }

                stray = !known;

                var result = known ? word!.Action(state) : new Error(Errors.Undefined, "Only project words can be used here.");

                if (result is Ok) {
                    continue;
                }

                if (result is not Error error) {
                    return result;
                }

                if (problem is null) {
                    return error.Within(token);
                }

                problem(error.Within(token) with { Opened = error.Opened ?? (state.Source.Line, state.TokenStart + 1) });
            }

            return Result.Ok;
        }

        var previous = state.Project;
        var project = state.Project = new Project(folder);

        try {
            return (project, Interpreter.RunFile(state, state.OpenFile(Fid.Of(stream, binary: false, path)), path, bundled, Interpret));
        }
        finally {
            state.Project = previous;
        }
    }
}
