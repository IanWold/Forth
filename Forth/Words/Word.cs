global using Instruction = System.Func<Forth.State, Forth.Result>;

namespace Forth;

internal record Word(Instruction Action, bool Immediate = false) {
    private Notes? notes;

    public Instruction Action { get; set; } = Action;
    public bool Immediate { get; set; } = Immediate;
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string? Source { get; set; }
    public Body? Body { get; set; }
    public bool CompileOnly { get; init; }
    public string? File { get; set; }
    public int Line { get; set; }
    public Effect? Effect { get; set; }
    public Verdict? Verdict { get; set; }
    public Lifetime? Lifetime {
        get => notes?.Lifetime;
        set => notes = value is null && Waiting is null ? null : new(value, Waiting);
    }
    public Waiting? Waiting {
        get => notes?.Waiting;
        set => notes = value is null && Lifetime is null ? null : new(Lifetime, value);
    }
    public bool Documented { get; set; }
    public bool Private { get; set; }

    public virtual string Help {
        get {
            var help = Description.Split('\n', 2) switch {
                [var effect, var text] when Documented => $"{$"{Name} {effect}".TrimEnd()}\n{text}",
                [var effect, var text] when Source is not null => $"{Name} {effect}\n\n    {Source}\n{text}",
                [_, _] => $"{Name} {Description}",
                _ => Source ?? $"{Name} has no help yet.",
            };

            if (Lifetime is { } lifetime) {
                help = lifetime.Place(help);
            }

            if (Waiting is { } waiting) {
                help = waiting.Place(help);
            }

            if (Verdict is not { Sentence: var sentence }) {
                return help;
            }

            if (!Documented) {
                return $"{help}\n{sentence}";
            }

            var also = help.LastIndexOf("\nSee also:", StringComparison.Ordinal);

            return also < 0 ? $"{help.TrimEnd()}\n\n{sentence}" : $"{help[..also].TrimEnd()}\n\n{sentence}\n\n{help[(also + 1)..]}";
        }
    }

    public string Label =>
        Name.Length > 0 || Body is null ? Name
        : ReferenceEquals(Body.Owner, this) ? ":NONAME"
        : $"[: in {Body.Owner.Label}";

    public Result Call(State state) => Action(state) switch {
        Error error => error.Within(this, given: true),
        var result => result,
    };

    public Result CallHeld(State state) => Action(state) switch {
        Error error => error.Within(this),
        var result => result,
    };
}
