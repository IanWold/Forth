using System.Globalization;

namespace Forth;

internal static class McpTools {
    private const string Authority = "This runs the code with your authority, so it can read and write files, run programs and use the network, as a program you run from a shell can.";

    public const string Instructions = "These tools are Ian's Forth's own command line, and each gives the JSON document that ians-forth --json gives for the same command. Look a word up with search_words or describe_word before using it, since Ian's Forth isn't Gforth, and a name from another Forth may be missing or mean something else here. search_words, describe_word, list_words and check_files read without running anything. run_tests and run_code run code with your authority, each in a fresh ians-forth. Paths are absolute or relative to the folder the server started in.";

    public static readonly McpTool[] All = [
        new(
            "search_words",
            "Search words",
            "Finds the words of Ian's Forth whose names or help match text, best first, as ians-forth --json --search TEXT does, and gives the records of the first 20, with each word's stack effect and help, and how many matched in all. Look a word up before using it, since Ian's Forth has words of its own and not every other Forth's, and a name from another Forth may be missing here or mean something else. In a project, it finds the words of the packages that project.fth names too. It runs nothing.",
            Runs: false,
            Input(["text"], ("text", Text("What to look for: a name, part of one, or words from the help, such as \"read a line\"."))),
            Document(
                ("query", Member("string", "The text that was looked for.")),
                ("total", Member("integer", "How many words matched.")),
                ("words", Records("The records of the first 20 words, best first."))
            ),
            arguments => ["--search", (string)arguments["text"]!]
        ),
        new(
            "describe_word",
            "Describe a word",
            "Explains one word of Ian's Forth by its name, in any case, as ians-forth --json --help NAME does: its stack effect, its help with examples, the words to see as well, its word list and set, and whether it's in the Forth 2012 standard. Names such as S\", >R and ['] go in as they are. When the name isn't a word, words is empty and suggestions has up to three names spelled like it. In a project, it knows the words of the packages that project.fth names too. It runs nothing.",
            Runs: false,
            Input(["name"], ("name", Text("The word's name, such as DUP, S\" or JSON-NULL."))),
            Document(
                ("words", Records("The word's record, or nothing when the name isn't a word.")),
                ("suggestions", Records("Up to three words spelled like the name, when it isn't a word."))
            ),
            arguments => ["--help", (string)arguments["name"]!]
        ),
        new(
            "list_words",
            "List words",
            "Lists the word sets of Ian's Forth by layer, with how many words each has, or with set, one set's words with their stack effects and help, as ians-forth --json --words and ians-forth --json --words SET do. A set is named by its heading, in any case, such as Tasks or \"Regular expressions\", or by a package's name. It runs nothing.",
            Runs: false,
            Input([], ("set", Text("A set's heading or a package's name. Without it, the sets are listed."))),
            Document(
                ("sets", Records("The word sets, when no set is given.")),
                ("set", Member(Nullable("object"), "The set, when one is given, or null when it isn't one.")),
                ("words", Records("The records of the set's words.")),
                ("suggestions", Records("Sets named like it, when it isn't one."))
            ),
            arguments => arguments.GetValueOrDefault("set") is string set ? ["--words", set] : ["--words"]
        ),
        new(
            "check_files",
            "Check files",
            "Reports the errors and warnings in Forth files without running them, as ians-forth --json --check FILE... does: unknown words, unclosed definitions and structures, and stack comments that disagree with their code, each with its file, line and column. It reads only the files in the project's folder, or outside a project, in the file's own folder, and runs none of their code. When it couldn't read all of the source, complete is false. Then there may be more to find.",
            Runs: false,
            Input(["files"], ("files", Texts("The files to check."))),
            Document(("complete", Member("boolean", "Whether the check read all of the source. It's false when the check stopped early or skipped a file. It's also false when the check couldn't find or read a file or package."))),
            arguments => ["--check", .. Strings(arguments["files"])]
        ),
        new(
            "run_tests",
            "Run tests",
            $"Runs files of tests, as ians-forth --json --test FILE... does, and gives a record of each T{{ }}T and FOR-ALL that ran, with what it expected and what came, the totals, the memory and files the files left behind, and what they printed in output. A file given as FILE:LINE runs only the test whose T{{ or FOR-ALL is on that line, along with the rest of the file. With cover, it also lists the definitions that the tests didn't run. Each call is a fresh Ian's Forth. {Authority}",
            Runs: true,
            Input(
                ["files"],
                ("files", Texts("The files of tests, each as FILE or FILE:LINE.")),
                ("cover", Flag("Whether to list the definitions that the tests didn't run."))
            ),
            Document(
                ("tests", Records("A record of each test that ran, in the order they ran.")),
                ("totals", Member("object", "How many tests passed and failed.")),
                ("leaks", Records("The memory and files that each file of tests left behind.")),
                ("coverage", Member(Nullable("object"), "With cover, the definitions that ran and the ones that didn't, or null.")),
                ("output", Member("string", "What the tests printed on standard output."))
            ),
            arguments => arguments.GetValueOrDefault("cover") is true
                ? ["--test", "--cover", .. Strings(arguments["files"])]
                : ["--test", .. Strings(arguments["files"])]
        ),
        new(
            "run_code",
            "Run code",
            $"Runs Forth code, as ians-forth --json -e CODE does, or a program with its arguments, as ians-forth --json FILE ARG... does, and gives what it printed in output and its errors and warnings in diagnostics. Each call is a fresh Ian's Forth, so nothing that one call defines is there in the next, and standard input is empty. {Authority}",
            Runs: true,
            With(
                Input(
                    [],
                    ("code", Text("The Forth to run.")),
                    ("file", Text("The program to run.")),
                    ("arguments", Texts("The program's arguments, which it reads with NEXT-ARG. Only with file."))
                ),
                ("oneOf", new List<object?> { Of(("required", new List<object?> { "code" })), Of(("required", new List<object?> { "file" })) }),
                ("dependentRequired", Of(("arguments", new List<object?> { "file" })))
            ),
            Document(("output", Member("string", "What the code printed on standard output."))),
            arguments => arguments.GetValueOrDefault("code") is string code
                ? ["-e", code]
                : [(string)arguments["file"]!, .. Strings(arguments.GetValueOrDefault("arguments"))]
        ),
    ];

    public static OrderedDictionary<string, object?> Of(params (string Key, object? Value)[] members) {
        var dictionary = new OrderedDictionary<string, object?>();

        foreach (var (key, value) in members) {
            dictionary.Add(key, value);
        }

        return dictionary;
    }

    public static JsonNumber Number(long value) =>
        new(value.ToString(CultureInfo.InvariantCulture));

    private static string[] Strings(object? value) =>
        value is List<object?> items ? [.. items.OfType<string>()] : [];

    private static OrderedDictionary<string, object?> Input(string[] required, params (string Name, OrderedDictionary<string, object?> Schema)[] properties) {
        var members = Of();

        foreach (var (name, schema) in properties) {
            members[name] = schema;
        }

        var input = Of(("type", "object"), ("properties", members));

        if (required.Length > 0) {
            input["required"] = new List<object?>(required);
        }

        input["additionalProperties"] = false;

        return input;
    }

    private static OrderedDictionary<string, object?> With(OrderedDictionary<string, object?> schema, params (string Key, object? Value)[] members) {
        foreach (var (key, value) in members) {
            schema[key] = value;
        }

        return schema;
    }

    private static OrderedDictionary<string, object?> Document(params (string Name, OrderedDictionary<string, object?> Schema)[] members) {
        var properties = Of(
            ("format", Member("integer", "The document's format, which is 1.")),
            ("release", Member(Nullable("string"), "The release of Ian's Forth that made it, or null for a build without one."))
        );

        foreach (var (name, schema) in members) {
            properties[name] = schema;
        }

        properties["diagnostics"] = Records("The errors and warnings, each with code, severity, file, line, column, message and trace.");

        return Of(("type", "object"), ("properties", properties), ("required", new List<object?> { "format", "release", "diagnostics" }));
    }

    private static OrderedDictionary<string, object?> Text(string description) =>
        Of(("type", "string"), ("minLength", Number(1)), ("description", description));

    private static OrderedDictionary<string, object?> Texts(string description) =>
        Of(("type", "array"), ("items", Of(("type", "string"))), ("minItems", Number(1)), ("description", description));

    private static OrderedDictionary<string, object?> Flag(string description) =>
        Of(("type", "boolean"), ("default", false), ("description", description));

    private static OrderedDictionary<string, object?> Member(object type, string description) =>
        Of(("type", type), ("description", description));

    private static OrderedDictionary<string, object?> Records(string description) =>
        Of(("type", "array"), ("items", Of(("type", "object"))), ("description", description));

    private static List<object?> Nullable(string type) =>
        [type, "null"];
}
