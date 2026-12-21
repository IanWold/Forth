using System.Text;

namespace Forth;

public class Compiler(WordList current) {
    private readonly List<Word> code = [];
    private readonly List<int> positions = [];
    private readonly StringBuilder text = new();

    public Definition? Definition { get; set; }
    public List<Control> Control { get; } = [];
    public Word? Latest { get; set; }
    public WordList Current { get; set; } = current;
    public Interface? Declaring { get; set; }
    public Implementation? Implementing { get; set; }
    public Dictionary<string, Effect>.AlternateLookup<ReadOnlySpan<char>> Declarations { get; } = new Dictionary<string, Effect>().GetAlternateLookup<ReadOnlySpan<char>>();

    public bool IsDefining => Definition is not null;

    public Definition Begin(Word word, bool named) {
        code.Clear();
        positions.Clear();
        text.Clear();

        if (named) {
            text.Append(": ");
        }

        return Definition = new Definition(word, named, code, positions, text);
    }
}
