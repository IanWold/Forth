namespace Forth;

internal record Lifetime(LifetimeKind Kind, string Sentence, string? Release = null) {
    public const string Next = "this task runs another word that may make a short-lived string, or ends";

    public static Lifetime Caller(string thing, string release) =>
        new(LifetimeKind.Caller, release is "FREE" or "$FREE" or "NATIVE-FREE"
            ? $"{thing} is yours, and lasts until you give it back with {release}."
            : $"{thing} is yours, and stays open until you close it with {release}.", release);

    public static Lifetime Owner(string thing, string owner, string until) =>
        new(LifetimeKind.Owner, $"{thing} is {owner}, and lasts until {until}.");

    public static Lifetime ShortLived(string thing = "The string", string until = Next) =>
        new(LifetimeKind.ShortLived, $"{thing} is short-lived, and lasts until {until}.");

    public static Lifetime Literal() =>
        new(LifetimeKind.Literal, "Outside a definition, the string lasts until this task has interpreted eight more strings with S\" or S\\\", or has ended.");

    public static Lifetime View(string thing = "The string", string of = "the one it was given") =>
        new(LifetimeKind.View, $"{thing} is part of {of}, and lasts as long as that one does.");

    public static Lifetime Lent(string thing, string release) =>
        new(LifetimeKind.Lent, $"The word borrows the {thing}, which is {release} as the word ends, so it mustn't keep it.");

    public static Lifetime Lent((string Thing, string End) first, (string Thing, string End) second) =>
        new(LifetimeKind.Lent, $"The word borrows the {first.Thing}, which {first.End}, and the {second.Thing}, which {second.End}, so it mustn't keep either.");

    public static Lifetime Registered(string release) =>
        new(LifetimeKind.Registered, $"The scope around it {release} when it ends, unless HAND-OVER, GIVE or DISMISS moves the registration first.");

    public static Lifetime Permanent(string thing = "The string") =>
        new(LifetimeKind.Permanent, $"{thing} lasts as long as the program does.");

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
