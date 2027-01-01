namespace Forth;

internal record Interface : Word {
    public static readonly Interface Reader = Declare(1, "reader", "read-file ( addr u1 fileid -- u2 ior )");
    public static readonly Interface Writer = Declare(2, "writer", "write-file ( addr u fileid -- ior )", "flush-file ( fileid -- ior )");
    public static readonly Interface Closer = Declare(3, "closer", "close-file ( fileid -- ior )");
    public static readonly Interface Seeker = Declare(4, "seeker", "file-position ( fileid -- ud ior )", "reposition-file ( ud fileid -- ior )", "file-size ( fileid -- ud ior )", "resize-file ( ud fileid -- ior )");
    public static readonly Interface FileSystem = Declare(5, "file-system", "fs-open ( addr u fam fs -- fileid ior )", "fs-dir ( addr u fs xt -- ior )", "fs-status ( addr u fs -- flag ior )");
    public static readonly Interface Database = Declare(
        6,
        "database",
        "exec-sql ( addr u db -- )",
        "prepare ( addr u db -- stmt )",
        "close-db ( db -- )",
        "last-rowid ( db -- n )",
        "changes ( db -- n )"
    );
    public static readonly Interface Statement = Declare(
        7,
        "statement",
        "step ( stmt -- flag )",
        "reset-sql ( stmt -- )",
        "finalize ( stmt -- )",
        "bind ( n u stmt -- )",
        "bind$ ( addr1 u1 u2 stmt -- )",
        "bind-bytes ( addr1 u1 u2 stmt -- )",
        "bindf ( u stmt -- ) ( F: r -- )",
        "bind-null ( u stmt -- )",
        "column@ ( u stmt -- n )",
        "column$@ ( u stmt -- addr u2 )",
        "columnf@ ( u stmt -- ) ( F: -- r )",
        "column-type ( u stmt -- n )",
        "column-name ( u stmt -- addr u2 )",
        "#columns ( stmt -- n )"
    );
    public static readonly Interface TimedReader = Declare(8, "timed-reader", "read-within ( addr u1 n fileid -- u2 ior )");
    public static readonly Interface[] BuiltIns = [Reader, Writer, Closer, Seeker, FileSystem, Database, Statement, TimedReader];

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
        Source = $"interface\n{string.Concat(Selectors.Select(selector => $"  {selector.Source}\n"))}end-interface {name}";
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
            var dashes = comment.IndexOf("--", StringComparison.Ordinal);
            var taken = comment[1..dashes].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var left = comment[(dashes + 2)..comment.IndexOf(')')].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var position = Kinds.Of(taken[^1]) is "xt" ? 1 : 0;
            var ior = left is [.., var result] && Kinds.Of(result) is "ior";

            owner.Selectors.Add(new Selector(owner, i, comment, taken[^(position + 1)], position, ior, Contract.Parse(comment) ?? Effect.Unknown) { Name = selectors[i][..space] });
        }

        return owner;
    }

    public static string Join(IEnumerable<string> names) => names.ToList() switch {
        [] => "",
        [var only] => only,
        [.. var first, var last] => $"{string.Join(", ", first)} and {last}",
    };
}
