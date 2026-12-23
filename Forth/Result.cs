namespace Forth;

internal readonly union Result(Ok, Error, Bye) {
    public static Result Ok => Forth.Ok.Instance;
    public static Result Bye => Forth.Bye.Instance;
}

internal record Ok {
    public static readonly Ok Instance = new();
    private Ok() { }
}

internal record Bye(int Status, bool Given = true) {
    public static readonly Bye Instance = new(0, Given: false);
}
