namespace Forth;

internal record Interface : Word {
    public static readonly Interface Reader = Declare(1, "READER", "READ-FILE ( addr u1 fileid -- u2 ior )");
    public static readonly Interface Writer = Declare(2, "WRITER", "WRITE-FILE ( addr u fileid -- ior )", "FLUSH-FILE ( fileid -- ior )");
    public static readonly Interface Closer = Declare(3, "CLOSER", "CLOSE-FILE ( fileid -- ior )");
    public static readonly Interface Seeker = Declare(4, "SEEKER", "FILE-POSITION ( fileid -- ud ior )", "REPOSITION-FILE ( ud fileid -- ior )", "FILE-SIZE ( fileid -- ud ior )", "RESIZE-FILE ( ud fileid -- ior )");
    public static readonly Interface FileSystem = Declare(5, "FILE-SYSTEM", "FS-OPEN ( addr u fam fs -- fileid ior )", "FS-DIR ( addr u fs xt -- ior )", "FS-STATUS ( addr u fs -- flag ior )");
    public static readonly Interface[] BuiltIns = [Reader, Writer, Closer, Seeker, FileSystem];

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
    public bool BuiltIn { get; private init; }

    public override string Help {
        get {
            if (BuiltIn) {
                return base.Help;
            }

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

    private static Interface Declare(long number, string name, params string[] selectors) {
        var owner = new Interface { Name = name, Address = -number << 32, BuiltIn = true };

        for (var i = 0; i < selectors.Length; i++) {
            var space = selectors[i].IndexOf(' ');
            var comment = selectors[i][(space + 1)..];
            var taken = comment[1..comment.IndexOf("--", StringComparison.Ordinal)].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var position = Kinds.Of(taken[^1]) is "xt" ? 1 : 0;

            owner.Selectors.Add(new Selector(owner, i, comment, taken[^(position + 1)], position, true, Contract.Parse(comment) ?? Effect.Unknown) { Name = selectors[i][..space] });
        }

        return owner;
    }

    public static string Join(IEnumerable<string> names) => names.ToList() switch {
        [] => "",
        [var only] => only,
        [.. var first, var last] => $"{string.Join(", ", first)} and {last}",
    };
}
