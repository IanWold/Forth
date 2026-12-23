namespace Forth;

internal class TextInterpreter(Memory memory, Compiler compiler) {
    public List<Source> Sources { get; } = [];
    public Source Source { get; set; } = null!;
    public Tokenizer Tokens { get; } = new(memory);
    public int TokenStart { get; set; }
    public bool Compiling { get; set; }
    public long In { get; set; }
    public long Blk { get; set; }
    public Compiler Compiler { get; } = compiler;
    public List<WordList> Order { get; } = [];
    public bool SimpleOrder { get; set; }
}
