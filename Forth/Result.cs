namespace Forth;

public readonly union Result(Ok, Error, Bye) {
    public static Result Ok => Forth.Ok.Instance;
    public static Result Bye => Forth.Bye.Instance;
}

public record Ok {
    public static readonly Ok Instance = new();
    private Ok() { }
}

public record Bye(int Status) {
    public static readonly Bye Instance = new(0);
}
