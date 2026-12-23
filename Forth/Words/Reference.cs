namespace Forth;

internal record Reference : Word {
    public Reference(Word target, Instruction action, Effect effect) : base(action) {
        Target = target;
        Effect = effect;
    }

    public Word Target { get; }
}
