namespace Forth;

internal static class OutputOptions {
    private const string Json = "--json";
    private const string Markdown = "--markdown";

    public static string[] Parse(string[] arguments, out bool json, out bool markdown) {
        var own = Own(arguments).Where(index => arguments[index] is Json or Markdown).ToHashSet();

        json = own.Any(index => arguments[index] == Json);
        markdown = own.Any(index => arguments[index] == Markdown);

        return [.. arguments.Where((_, index) => !own.Contains(index))];
    }

    public static string? Refusal(string[] arguments, bool json, bool markdown) =>
        json && markdown
            ? "Use --json or --markdown, not both."
            : markdown && !Marked(arguments)
                ? "--markdown works with --help WORD and --words SET."
                : json && arguments is [] or ["--build" or "--get" or "--lsp" or "--mcp" or "--format" or "--debug" or "--profile" or "--watch", ..]
                    ? "--json works with --version, --help, --search, --words, --portability, --test, --check, and running files and code."
                    : null;

    private static bool Marked(string[] arguments) =>
        arguments is ["--help", _] || arguments is ["--words", .. var set] && string.Join(' ', set).Trim().Length > 0;

    private static IEnumerable<int> Own(string[] arguments) {
        var command = arguments.FirstOrDefault(argument => argument is not (Json or Markdown)) ?? "";
        var running = command is "--debug" or "--profile" or "--watch" or "-e" or "-n" || command.Length > 0 && !command.StartsWith('-');

        for (var i = 0; i < arguments.Length; i++) {
            if (running && !arguments[i].StartsWith('-')) {
                yield break;
            }

            if (running && arguments[i] is "-e" or "-n") {
                i++;
                continue;
            }

            yield return i;
        }
    }
}
