namespace Forth;

public record Interface : Word {
    public Interface() : base((Instruction)null!) {
        Action = state => {
            state.Stack.Push(Address);
            return Result.Ok;
        };
        Effect = Effect.Push;
    }

    public long Address { get; set; }
    public List<Selector> Selectors { get; } = [];
    public List<Implementation> Implementations { get; } = [];
    public bool Removed { get; set; }

    public override string Help {
        get {
            var names = new List<string>();

            for (var i = Implementations.Count - 1; i >= 0; i--) {
                if (!names.Contains(Implementations[i].Name, StringComparer.OrdinalIgnoreCase)) {
                    names.Insert(0, Implementations[i].Name);
                }
            }

            var implemented = names switch {
                [] => "Nothing implements it yet.",
                [var only] => $"{only} implements it.",
                _ => $"{Join(names)} implement it.",
            };

            return $"{Name} ( -- interface )\n\n    {Source?.Replace("\n", "\n    ")}\n\n{implemented}";
        }
    }

    public void Finish(string name) {
        Source = $"INTERFACE\n{string.Concat(Selectors.Select(selector => $"  {selector.Source}\n"))}END-INTERFACE {name}";
        Description = Selectors switch {
            [] => "( -- interface )\n\nAn interface with no selectors.",
            [var only] => $"( -- interface )\n\nAn interface with the selector {only.Name}.",
            _ => $"( -- interface )\n\nAn interface with the selectors {Join(Selectors.Select(selector => selector.Name))}.",
        };

        foreach (var selector in Selectors) {
            selector.Description = $"{selector.Comment}\n\nA selector of {name}, which runs the {selector.Name} of the implementation that made {selector.Value}.";
        }
    }

    public static string Join(IEnumerable<string> names) => names.ToList() switch {
        [] => "",
        [var only] => only,
        [.. var first, var last] => $"{string.Join(", ", first)} and {last}",
    };
}
