namespace Forth;

public record LibraryWord : Word {
    public LibraryWord(Library library, int index, string name, string description, string text, int cells, int floats, int bigs) : base(state => library.Call(state, index, cells, floats, bigs)) {
        Library = library;
        Name = name;
        Description = description;
        Text = text;
    }

    public Library Library { get; }
    public string Text { get; }
}
