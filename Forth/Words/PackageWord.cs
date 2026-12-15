namespace Forth;

public record PackageWord : Word {
    public PackageWord(WordList list, Instruction action) : base(action) {
        List = list;
    }

    public WordList List { get; }
}
