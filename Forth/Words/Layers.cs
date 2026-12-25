namespace Forth;

internal static class Layers {
    public const string Core = "core-language";
    public const string Library = "standard-library";
    public const string Official = "official-package";
    public const string Package = "package";

    private static readonly HashSet<string> CoreSets = [
        "Stack",
        "Arithmetic",
        "Memory",
        "Output",
        "Compiler",
        "Input source",
        "Strings",
        "Double-cell numbers",
        "Floating point",
        "Structures",
        "Interfaces",
        "Word lists",
        "Tools",
        "Files",
        "Blocks",
        "Keyboard",
        "Tasks",
    ];

    public static string Of(WordSet set) =>
        CoreSets.Contains(set.Heading) ? Core : Library;

    public static string Heading(string layer) => layer switch {
        Core => "Core language",
        Library => "Standard library",
        Official => "Packages that come with Ian's Forth, which need REQUIRE",
        _ => "Packages in this project",
    };
}
