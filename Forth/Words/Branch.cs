using System.Diagnostics;

namespace Forth;

internal record Branch : Word {
    public Branch(Jump kind, string name) : base(_ => throw new UnreachableException()) {
        Kind = kind;
        Name = name;
        Effect = Effect.Jump;
    }

    public Jump Kind { get; }
    public int Target { get; set; }
}
