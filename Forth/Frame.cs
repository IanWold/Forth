namespace Forth;

internal record Frame(string Name, Word? Word, Word[]? Code, int Index, Frame? Inner) {
    public Body? Body { get; init; }
    public string? Task { get; init; }
    public int Count { get; init; } = 1;
    public bool Given { get; init; }
    public int Depth { get; } = (Inner?.Depth ?? 0) + 1;

    public bool Repeats(Word[] code, int index) =>
        ReferenceEquals(Code, code) && Index == index;

    public Step Called =>
        Word is { } word
            ? Defined(word)
            : Words.TryGetBuiltIn(Name, out _, out _)
                ? new(Step.BuiltIn, Name, null)
                : new(Step.Word, Name, null);

    public Step? Calling =>
        Body is not { Owner: var owner } body
            ? null
            : new(Step.Word, ReferenceEquals(owner.Body, body) ? owner.Label : $"[: in {owner.Label}", Place);

    public bool Private =>
        Word is { Private: true } || Body is { Owner.Private: true };

    public bool FromFile =>
        Body is { Owner.File: not null };

    public string? Place {
        get {
            if (Body is not { Owner: { File: { } file } owner } body) {
                return null;
            }

            var position = Index < body.Positions.Length ? body.Positions[Index] : -1;
            var text = owner.Source ?? "";

            if (position < 0 || position > text.Length || body.Origin == Body.Unmapped) {
                return $"{Words.Shown(file)}:{owner.Line}";
            }

            var before = text.AsSpan(0, position);
            var lines = before.Count('\n');
            var column = lines == 0 ? position - body.Origin : position - before.LastIndexOf('\n') - 1;

            return $"{Words.Shown(file)}:{owner.Line + lines}:{column + 1}";
        }
    }

    private Step Defined(Word word) =>
        Words.TryGetBuiltIn(word.Name, out var builtIn, out _) && ReferenceEquals(builtIn, word)
            ? new(Step.BuiltIn, Name, null)
            : new(Step.Word, Name, word.File is { } file ? $"{Words.Shown(file)}:{word.Line}" : null);
}
