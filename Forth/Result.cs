namespace Forth;

public readonly union Result(Ok, Error, Bye) {
    public static Result Ok => Forth.Ok.Instance;
    public static Result Bye => Forth.Bye.Instance;
}

public record Ok {
    public static readonly Ok Instance = new();
    private Ok() { }
}

public record Error(long Code, string Message) {
    private const int TraceLimit = 8;

    public bool Located { get; init; }
    public int Trace { get; init; }
    public string? Unknown { get; init; }

    public Error Within(ReadOnlySpan<char> context) => Located || context.IsEmpty || Trace > TraceLimit
        ? this
        : this with { Message = Trace == TraceLimit ? $"... {Message}" : $"{context}: {Message}", Trace = Trace + 1 };
}

public record Bye(int Status) {
    public static readonly Bye Instance = new(0);
}
