namespace Forth;

internal record Forgotten : Word {
    public Forgotten(Word word, string marker) : base((Instruction)null!) {
        Name = word.Name;
        Original = word;
        Marker = marker;
        Action = _ => Fail();
    }

    public Word Original { get; }
    public string Marker { get; }

    public Error Fail() =>
        Fail(Original, Marker, this);

    public static Error Fail(Word word, string marker, Word gone) =>
        new(Errors.Forgotten, $"{Describe(word)} was forgotten by {marker}.") { Gone = gone };

    private static string Describe(Word word) =>
        word.Name.Length > 0 || word.Body is null
            ? word.Name
            : ReferenceEquals(word.Body.Owner, word)
                ? "A word made by :NONAME"
                : $"A quotation in {word.Body.Owner.Label}";
}
