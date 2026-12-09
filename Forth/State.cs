using System.Diagnostics.CodeAnalysis;

namespace Forth;

public class State(Output output) {
    public Stack<double> Stack { get; } = new();
    public Stack<double> ReturnStack { get; } = new();
    public List<double> Memory { get; } = [];
    public Dictionary<string, Word> Definitions { get; } = [with(StringComparer.OrdinalIgnoreCase)];
    public Tokenizer Tokens { get; } = new();
    public Stack<Block> Blocks { get; } = new();
    public List<double> Loops { get; } = [];
    public Output Output { get; } = output;
    public bool InComment { get; set; }
    public Word? Latest { get; private set; }

    public bool IsCompiling => Blocks.Count > 0;

    public void Define(string name, Word word) =>
        Definitions[name] = Latest = word with { Name = name };

    public void Compile(Instruction instruction) =>
        Blocks.Peek().Code.Add(instruction);

    public bool TryClose(string opener, [MaybeNullWhen(false)] out Block block) {
        block = Blocks.Peek().Opener == opener ? Blocks.Pop() : null;
        return block is not null;
    }

    public void SkipComment() {
        Tokens.ReadUntil(')', out var closed);
        InComment = !closed;
    }
}
