namespace Forth;

public readonly union Result(Ok, Error, Leave, Exit, Bye) {
    public static Result Ok => Forth.Ok.Instance;
    public static Result Leave => Forth.Leave.Instance;
    public static Result Exit => Forth.Exit.Instance;
    public static Result Bye => Forth.Bye.Instance;
}

public record Ok {
    public static readonly Ok Instance = new();
    private Ok() { }
}

public record Error(string Message);

public record Leave {
    public static readonly Leave Instance = new();
    private Leave() { }
}

public record Exit {
    public static readonly Exit Instance = new();
    private Exit() { }
}

public record Bye {
    public static readonly Bye Instance = new();
    private Bye() { }
}
