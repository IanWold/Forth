namespace Forth;

internal record Lifetime(LifetimeKind Kind, string Sentence, string? Release = null) {
    public const string Ring = "this task has made eight more short-lived strings, or has ended";

    public static Lifetime Caller(string thing, string release) =>
        new(LifetimeKind.Caller, release is "FREE" or "$FREE" or "NATIVE-FREE"
            ? $"{thing} is yours, and lasts until you give it back with {release}."
            : $"{thing} is yours, and stays open until you close it with {release}.", release);

    public static Lifetime Owner(string thing, string owner, string until) =>
        new(LifetimeKind.Owner, $"{thing} is {owner}, and lasts until {until}.");

    public static Lifetime ShortLived(string thing = "The string", string until = Ring) =>
        new(LifetimeKind.ShortLived, $"{thing} is short-lived, and lasts until {until}.");

    public string Place(string help) =>
        Place(help, Sentence);

    public static string Place(string help, string sentence) {
        var start = help.IndexOf("\n\n", StringComparison.Ordinal);

        if (start < 0) {
            return $"{help.TrimEnd()}\n\n{sentence}";
        }

        var end = help.IndexOf("\n\n", start + 2, StringComparison.Ordinal);

        if (end < 0) {
            end = help.TrimEnd().Length;
        }

        if (help[end - 1] != ':') {
            return help.Insert(end, $"\n{sentence}");
        }

        var last = help.LastIndexOf('\n', end - 1) + 1;

        return help.Insert(last, $"{sentence}\n");
    }
}
