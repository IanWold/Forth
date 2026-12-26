namespace Forth;

internal record Implementation : Word {
    private Interface[] interfaces = [];
    private Word?[][] methods = [];

    public Implementation(WordList list) : base((Instruction)null!) {
        List = list;
        Action = state => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1);
            }

            state.Stack.Push(state.Memory.Hand(new Instance(this, state.Stack.Pop(), state.Opening())));

            return Result.Ok;
        };
        Effect = new(1, 1);
    }

    public WordList List { get; }
    public IReadOnlyList<Interface> Interfaces => interfaces;
    public bool Removed { get; set; }

    public override string Help => Lifetime?.Place($"{Name} {Description}") ?? $"{Name} {Description}";

    public Word?[]? MethodsOf(Interface owner) {
        var interfaces = this.interfaces;

        for (var i = 0; i < interfaces.Length; i++) {
            if (ReferenceEquals(interfaces[i], owner)) {
                return methods[i];
            }
        }

        return null;
    }

    public void Implement(Interface owner) {
        if (MethodsOf(owner) is not null) {
            return;
        }

        interfaces = [.. interfaces, owner];
        methods = [.. methods, new Word?[owner.Selectors.Count]];
        
        if (!owner.BuiltIn) {
            owner.Implementations.Add(this);
        }

        Describe();
    }

    public bool Claim(Word word) {
        var claimed = false;

        for (var i = 0; i < interfaces.Length; i++) {
            foreach (var selector in interfaces[i].Selectors) {
                if (selector.Name.Equals(word.Name, StringComparison.OrdinalIgnoreCase)) {
                    methods[i][selector.Index] = word;
                    claimed = true;
                }
            }
        }

        return claimed;
    }

    public IEnumerable<(Selector Selector, Word? Method)> Methods() {
        for (var i = 0; i < interfaces.Length; i++) {
            foreach (var selector in interfaces[i].Selectors) {
                yield return (selector, methods[i][selector.Index]);
            }
        }
    }

    public void Describe() {
        Description = interfaces.Length == 0
            ? $"( x -- value )\n\nMakes a value from x, which {Name}'s methods get in place of the value."
            : $"( x -- value )\n\nMakes a value of {Interface.Join(interfaces.Select(owner => owner.Name))} from x, which {Name}'s methods get in place of the value.";

        var release = MethodsOf(Interface.Closer) is not null
            ? "CLOSE-FILE"
            : MethodsOf(Interface.Database) is not null
                ? "CLOSE-DB"
                : MethodsOf(Interface.Statement) is not null
                    ? "FINALIZE"
                    : "FREE";

        Lifetime = Lifetime.Caller("The value", release);
    }

    public void Finish() {
        var defined = List.History.Where((word, i) => !List.History.Skip(i + 1).Any(later => later.Name.Equals(word.Name, StringComparison.OrdinalIgnoreCase)));
        var lines = defined.Select(word => word.Source ?? word.Name).SelectMany(source => source.Split('\n'));

        Source = string.Join('\n', [
            $"BEGIN-IMPLEMENTATION {Name}",
            .. interfaces.Select(owner => $"  {owner.Name} IMPLEMENTATION"),
            .. lines.Select(line => $"  {line}"),
            "END-IMPLEMENTATION",
        ]);
    }
}
