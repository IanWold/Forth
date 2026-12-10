namespace Forth;

public class WordSet(string heading) {
    public string Heading { get; } = heading;
    public List<Word> Words { get; } = [];

    public Word this[string name, string description] {
        set {
            value.Name = name;
            value.Description = description;
            Words.Add(value);
        }
    }
}
