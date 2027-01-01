using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Forth;

internal static class FirstParty {
    private static readonly Dictionary<string, FirstPartyFile> files = FirstPartyPackages.Files.ToDictionary(file => file.Path, StringComparer.Ordinal);

    private static readonly Dictionary<string, (Word Word, string Package)> words = FirstPartyPackages.Words.ToDictionary(
        word => word.Name,
        word => (new Word(_ => Errors.Unknown(word.Name)) { Name = word.Name, Description = word.Description }, word.Package),
        StringComparer.OrdinalIgnoreCase
    );

    public static IEnumerable<FirstPartyFile> Files =>
        FirstPartyPackages.Files;

    public static IEnumerable<(Word Word, string Package)> Words =>
        words.Values;

    public static IEnumerable<(string Heading, string Package, string? List, Word[] Words)> Sets() =>
        FirstPartyPackages.Packages.Select(package => (package.Heading, package.Name, package.List, words.Values.Where(word => word.Package == package.Name).Select(word => word.Word).ToArray()));

    public static string? List(string package) =>
        FirstPartyPackages.Packages.FirstOrDefault(found => found.Name == package)?.List;

    public static void Document(string package, WordList list) {
        foreach (var word in FirstPartyPackages.Words) {
            if (word.Package == package && list.TryGet(word.Name, out var defined) && defined.Description != word.Description) {
                defined.Description = word.Description;
                defined.Documented = true;
            }
        }
    }

    public static bool IsPackage(string name) =>
        files.ContainsKey($"{name}/{name}.fth");

    public static bool IsFile(string path) =>
        files.ContainsKey(path);

    public static string? Text(string path) {
        if (!files.TryGetValue(path, out var file)) {
            return null;
        }

        var lines = Encoding.UTF8.GetString(FirstPartyPackages.Code(file.Number)).Split('\n');

        foreach (var word in FirstPartyPackages.Words) {
            if (word.File == file.Number) {
                var said = word.Help.Split('\n');

                for (var i = 0; i < said.Length; i++) {
                    lines[word.Line + i] = said[i].Length > 0 ? $"\\G {said[i]}" : "\\G";
                }
            }
        }

        return string.Join('\n', lines);
    }

    public static bool TryGetWord(string name, [MaybeNullWhen(false)] out Word word, out string package) {
        if (words.TryGetValue(name, out var found)) {
            (word, package) = found;
            return true;
        }

        (word, package) = (null, "");
        return false;
    }

    public static string Needed(string name, string package) =>
        List(package) is { } list
            ? $"{name} is in the {package} package, so require {package} and also {list} first."
            : $"{name} is in the {package} package, so require {package} first.";

    public static string Help(Word word, string package) {
        var help = word.Help;
        var also = help.LastIndexOf("\nSee also:", StringComparison.Ordinal);
        var needed = Needed(word.Name, package);

        return also < 0
            ? $"{help.TrimEnd()}\n\n{needed}"
            : $"{help[..also].TrimEnd()}\n\n{needed}\n\n{help[(also + 1)..]}";
    }
}
