using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

internal static partial class ReferencePage {
    [GeneratedRegex(@"^(?:>|#{1,6}(?: |$)|[+*](?: |$)|-$|```|~~~|<[A-Za-z/!?]|[-*_=](?: *[-*_=]){2,} *$|=+ *$)")]
    private static partial Regex Misread();

    [GeneratedRegex(@"^(\d{1,9})([.)])(?= |$)")]
    private static partial Regex Numbered();

    public static string Write(SetRecord set, Func<string, string?> link) {
        var page = new StringBuilder($"# {set.Name}\n");

        if (set.Layer == Layers.Package) {
            page.Append($"\nThese are the words in the {set.Package} package for Ian's Forth, with the help that `ians-forth --help` prints for each one.\n");
            page.Append($"\nA program whose project.fth depends on the package types `require {set.Package}` before using them.\n");
        }
        else {
            page.Append($"\nThese are the words in the {set.Name} word set of Ian's Forth, with the help that `ians-forth --help` prints for each one.\n");

            if (set.Package is null && set.WordList != "forth") {
                page.Append($"\nApart from `{set.WordList}` itself, these words are in the {set.WordList} word list, so type `also {set.WordList}` before using them.\n");
            }

            if (set.Package is { } package) {
                page.Append(set.WordList == package
                    ? $"\nThese words are in the {package} package, which comes with Ian's Forth, so type `require {package}` before using them.\n"
                    : $"\nThese words are in the {package} package, which comes with Ian's Forth, and go in the {set.WordList} word list, so type `require {package}` and `also {set.WordList}` before using them.\n"
                );
            }
        }

        foreach (var record in set.Words) {
            page.Append('\n').Append(Entry(record, record.Written, link));
        }

        return page.ToString();
    }

    public static string Entry(WordRecord record, string help, Func<string, string?> link) {
        var header = record.Word is { Documented: false, Source: { } source } && help.StartsWith(source.TrimEnd(), StringComparison.Ordinal)
            ? source.TrimEnd()
            : help.Split("\n\n")[0];
        var entry = new StringBuilder($"## `{record.Line1}`\n\n{record.From}\n");

        foreach (var block in help[header.Length..].Split("\n\n").Skip(1)) {
            var lines = block.Split('\n');

            entry.Append('\n').Append(block switch {
                ['-', ' ', ..] => block,
                _ when block.StartsWith("    ", StringComparison.Ordinal) => $"```forth\n{string.Join('\n', lines.Select(line => line[4..]))}\n```",
                _ when block.StartsWith("See also", StringComparison.Ordinal) => $"See also: {string.Join(", ", block[10..].Split(", ").Select(name => Linked(name, link)))}",
                _ => string.Join('\n', lines.Select(line => Numbered().Replace(Misread().IsMatch(line) ? $"\\{line}" : line, "$1\\$2"))),
            }).Append('\n');
        }

        return entry.ToString();
    }

    private static string Linked(string name, Func<string, string?> link) =>
        link(name) is { } target ? $"[`{name}`]({target})" : $"`{name}`";
}
