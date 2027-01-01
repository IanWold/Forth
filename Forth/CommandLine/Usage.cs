namespace Forth;

internal static class Usage {
    public static readonly (string Command, string Does)[] Lines = [
        ("ians-forth", "Start a prompt"),
        ("ians-forth FILE...", "Run programs"),
        ("ians-forth FILE ARG...", "Run a program that reads its arguments with next-arg"),
        ("ians-forth -e CODE", "Run code, before, between or after files"),
        ("ians-forth -n CODE", "Run code on each line of standard input"),
        ("ians-forth --debug FILE ARG...", "Run a program, and stop at a prompt where it fails"),
        ("ians-forth --profile FILE ARG...", "Run a program, and then show how long each of its words took"),
        ("ians-forth --watch FILE ARG...", "Run a program again whenever it changes"),
        ("ians-forth --test FILE...", "Run files of tests and count how many passed"),
        ("ians-forth --test --cover FILE...", "Run tests and list the definitions that they didn't run"),
        ("ians-forth --test FILE:LINE", "Run only the test that starts on LINE, and the rest of FILE without its other tests"),
        ("ians-forth --build FILE -o OUT", "Make OUT, a program that runs FILE"),
        ("ians-forth --build", "Make the program that project.fth names"),
        ("ians-forth --build --embed PATTERN", "With either of those, put the files that match PATTERN inside too"),
        ("ians-forth --get", "Get the packages that project.fth names"),
        ("ians-forth --get --check", "Check packages against project.lock, without git or the network"),
        ("ians-forth --get NAME URL TAG", "Get a package, for this project or for scripts outside one"),
        ("ians-forth --check FILE...", "Report unknown words, unclosed structures and warnings, without running anything"),
        ("ians-forth --check --strict FILE...", "Check, and fail if the check stops early or skips a file"),
        ("ians-forth --portability FILE...", "List the words that programs use from outside the Forth 2012 standard, without running anything"),
        ("ians-forth --format FILE...", "Lay out files and folders of Forth by Ian's Forth's conventions, changing spaces, blank lines and the case of words and numbers"),
        ("ians-forth --format", "Lay out every Forth file in the folder that project.fth is in"),
        ("ians-forth --format --check", "With either of those, report what would change, without changing anything"),
        ("ians-forth --lsp", "Run a language server for editors, over standard input and output"),
        ("ians-forth --mcp", "Run an MCP server for coding agents, over standard input and output"),
        ("ians-forth --help WORD", "Explain a word"),
        ("ians-forth --search TEXT", "Find the words whose names or help match TEXT"),
        ("ians-forth --words", "List the word sets"),
        ("ians-forth --words SET", "List the words in a set, with their stack effects"),
        ("ians-forth --version", "Print Ian's Forth's version"),
        ("ians-forth --json ...", "With --version, --help, --search, --words, --portability, --test, --check, or a program to run, print JSON instead of text"),
        ("ians-forth --markdown ...", "With --help WORD or --words SET, print Markdown instead of text"),
    ];

    public static IEnumerable<string> Options =>
        Lines.SelectMany(line => line.Command.Split(' ')).Where(word => word.StartsWith("--", StringComparison.Ordinal)).Distinct();

    public static string Text =>
        $"Usage:\n{string.Join('\n', Lines.Select(line => $"  {line.Command,-37}{line.Does}"))}";

    public static List<object?> Json() =>
        [.. Lines.Select(line => (object?)new OrderedDictionary<string, object?> { ["usage"] = line.Command, ["does"] = line.Does })];
}
