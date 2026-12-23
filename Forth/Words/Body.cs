namespace Forth;

internal record Body(Word[] Code, int[] Positions, int End, Word Owner, int Origin) {
    public const int Unmapped = int.MinValue;

    public string? Package { get; init; }
    public Library? Library { get; init; }

    public Result Run(State state) =>
        Words.Run(Code, 0, state);

    public Result Placed(Result result) =>
        result is Error error ? error.In(this) : result;
}
