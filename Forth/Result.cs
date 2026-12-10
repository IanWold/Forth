namespace Forth;

public readonly union Result(Ok, Error, Branch, Bye) {
    public static Result Ok => Forth.Ok.Instance;
    public static Result Bye => Forth.Bye.Instance;
}

public sealed record Ok {
    public static readonly Ok Instance = new();
    private Ok() { }
}

public sealed record Error(long Code, string Message) {
    private const int TraceLimit = 8;

    public bool Located { get; init; }
    public int Trace { get; init; }

    public Error Within(ReadOnlySpan<char> context) => Located || context.IsEmpty || Trace > TraceLimit
        ? this
        : this with { Message = Trace == TraceLimit ? $"... {Message}" : $"{context}: {Message}", Trace = Trace + 1 };
}

public sealed class Branch {
    public int Target { get; set; }
}

public sealed record Bye {
    public static readonly Bye Instance = new();
    private Bye() { }
}
