namespace Forth;

internal record Waiting(string Sentence) {
    private const string Stopped = "which is where Ctrl+C, TIMEOUT-EXECUTE and KILL can stop it";

    public static Waiting Always { get; } = new($"Other tasks take turns while it waits, {Stopped}.");

    public static Waiting First { get; } = new($"It gives other tasks a turn first, {Stopped}.");

    public static Waiting When(string sentence) =>
        new($"{sentence}\n{Always.Sentence}");

    public string Place(string help) =>
        Lifetime.Place(help, Sentence);
}
