namespace Forth;

internal class WordSet(string heading, string? list = null, Library? library = null) {
    private readonly List<Word> words = [];

    public string Heading { get; } = heading;
    public string? List { get; } = list;
    public IEnumerable<Word> Words => library is null ? words : words.Concat(library.Words);

    public Word this[string name, string description] {
        set {
            value.Name = name;
            value.Description = description;
            words.Add(value);
        }
    }

    public Word this[string name, string description, Lifetime lifetime] {
        set {
            value.Lifetime = lifetime;
            this[name, description] = value;
        }
    }

    public Word this[string name, string description, Waiting waiting] {
        set {
            value.Waiting = waiting;
            this[name, description] = value;
        }
    }

    public Word this[string name, string description, Lifetime lifetime, Waiting waiting] {
        set {
            value.Lifetime = lifetime;
            value.Waiting = waiting;
            this[name, description] = value;
        }
    }
}
