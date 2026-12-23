namespace Forth;

internal record LibraryWord : Word {
    public LibraryWord(Library library, int index, string name, string description, string text) : base((Instruction)null!) {
        Library = library;
        Index = index;
        Name = name;
        Description = description;
        Text = text;
        Action = state => library.Call(state, this);
    }

    public Library Library { get; }
    public int Index { get; }
    public string Text { get; }
}
