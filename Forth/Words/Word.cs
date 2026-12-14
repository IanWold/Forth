global using Instruction = System.Func<Forth.State, Forth.Result>;

using System.Diagnostics;

namespace Forth;

public record Word(Instruction Action, bool Immediate = false) {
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

    public string Help => Description.Split('\n', 2) switch {
        [var effect, var text] when Source is not null => $"{Name} {effect}\n\n    {Source}\n{text}",
        [_, _] => $"{Name} {Description}",
        _ => Source ?? $"{Name} has no help yet.",
    };

    public string Label =>
        Name.Length > 0 || Body is null ? Name
        : ReferenceEquals(Body.Owner, this) ? ":NONAME"
        : $"[: in {Body.Owner.Label}";

    public Result Call(State state) => Action(state) switch {
        Error error => error.Within(Name),
        var result => result,
    };
}

public record Body(Word[] Code, int[] Positions, int End, Word Owner) {
    public Result Run(State state) =>
        Words.Run(Code, 0, state);
}

public enum Jump {
    Always,
    Unless,
    Of,
    QuestionDo,
    Loop,
    PlusLoop,
    Leave,
}

public record Branch : Word {
    public Branch(Jump kind, string name) : base(_ => throw new UnreachableException()) {
        Kind = kind;
        Name = name;
        Effect = Effect.Jump;
    }

    public Jump Kind { get; }
    public int Target { get; set; }
}

public record Reference : Word {
    public Reference(Word target, Instruction action, Effect effect) : base(action) {
        Target = target;
        Effect = effect;
    }

    public Word Target { get; }
}

public record PackageWord : Word {
    public PackageWord(WordList list, Instruction action) : base(action) {
        List = list;
    }

    public WordList List { get; }
}

public abstract record Data(long Address, Instruction Action) : Word(Action);

public record Created(long Address) : Data(Address, state => {
    state.Stack.Push(Address);
    return Result.Ok;
});

public record Value(long Address) : Data(Address, state => {
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});

public record FloatValue(long Address) : Data(Address, state => {
    state.Floats.Push(BitConverter.Int64BitsToDouble(state.Memory[Address]));
    return Result.Ok;
});

public record DoubleValue(long Address) : Data(Address, state => {
    state.Stack.Push(state.Memory[Address + 1]);
    state.Stack.Push(state.Memory[Address]);
    return Result.Ok;
});

public record Deferred(long Address) : Data(Address, state =>
    state.TryGetWord(state.Memory[Address], out var word) ? word.Call(state) : new Error(Errors.Unset, "Requires an action set with IS."));
