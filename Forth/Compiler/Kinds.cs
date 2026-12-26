namespace Forth;

internal static class Kinds {
    public static readonly string[] All = [
        "x", "xd", "n", "+n", "u", "d", "ud", "flag", "true", "false", "char", "xchar",
        "addr", "a-addr", "xt", "nt", "wid", "ior", "r", "fileid", "fam", "encoding",
        "$addr", "a", "b", "dirid", "fs", "server", "interface", "value",
        "vector", "table", "channel", "scanner", "json", "xml", "lib", "color", "reg",
        "db", "stmt",
    ];

    public static string? Of(ReadOnlySpan<char> item) {
        item = item.TrimEnd('\'').TrimEnd("0123456789");

        foreach (var kind in All) {
            if (item.Equals(kind, StringComparison.OrdinalIgnoreCase)) {
                return kind;
            }
        }

        return null;
    }

    public static int Cells(ReadOnlySpan<char> item) =>
        Of(item) is "d" or "ud" or "xd" ? 2 : 1;
}
