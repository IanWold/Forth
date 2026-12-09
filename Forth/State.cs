using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Forth;

public class State(Output output, Input input) {
    public const int BufferSize = 256;
    public const int Pad = 0;
    public const int ParseBuffer = Pad + BufferSize;
    public const int HoldBuffer = ParseBuffer + BufferSize;
    public const int HoldEnd = HoldBuffer + BufferSize;
    public const int Base = HoldEnd;
    public const int Reserved = Base + 1;

    private readonly FrozenDictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> builtins = Words.Dictionary.GetAlternateLookup<ReadOnlySpan<char>>();
    private readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> definitions = new Dictionary<string, Word>(StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();
    private readonly List<Word> tokenWords = [];
    private readonly Dictionary<Word, int> wordTokens = [with(ReferenceEqualityComparer.Instance)];

    public Stack<long> Stack { get; } = new();
    public Stack<long> ReturnStack { get; } = new();
    public Stack<double> Floats { get; } = new();
    public Memory Memory { get; } = CreateMemory();
    public Dictionary<string, Word> Definitions => definitions.Dictionary;
    public Tokenizer Tokens { get; } = new();
    public Stack<Block> Blocks { get; } = new();
    public List<long> Loops { get; } = [];
    public Output Output { get; } = output;
    public Input Input { get; } = input;
    public bool InComment { get; set; }
    public Word? Latest { get; private set; }
    public int Hold { get; set; } = HoldEnd;
    public int Precision { get; set; } = 15;

    public bool IsDecimal {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Memory[Base] == 10;
    }

    public int Radix {
        get {
            var value = Memory[Base];
            return value is >= 2 and <= 36 ? (int)value : 0;
        }
    }

    public bool IsDefining => Blocks.Count > 0;
    public bool IsCompiling {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => IsDefining && Blocks.Peek().Opener != "[";
    }

    public bool TryFind(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        (definitions.Dictionary.Count > 0 && definitions.TryGetValue(name, out word)) || builtins.TryGetValue(name, out word);

    public void Define(string name, Word word) =>
        Definitions[name] = Latest = word with { Name = name };

    public long ExecutionToken(Word word) {
        if (!wordTokens.TryGetValue(word, out var token)) {
            tokenWords.Add(word);
            wordTokens[word] = token = tokenWords.Count;
        }

        return token;
    }

    public bool TryGetWord(long token, [MaybeNullWhen(false)] out Word word) {
        var valid = token >= 1 && token <= tokenWords.Count;
        word = valid ? tokenWords[(int)token - 1] : null;
        return valid;
    }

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

    private static Memory CreateMemory() {
        var memory = new Memory(Reserved);
        memory[Base] = 10;
        return memory;
    }
}
