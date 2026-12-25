namespace Forth;

internal class WordSet(string heading, string? list = null, Library? library = null) {
    private readonly List<Word> words = [];

    public string Heading { get; } = heading;
    public string? List { get; } = list;
    public Dictionary<string, Lifetime> Lifetimes { get; } = [];
    public Dictionary<string, Waiting> Waits { get; } = [];
    public IEnumerable<Word> Words => library is null ? words : words.Concat(Described(library));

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

    private IEnumerable<Word> Described(Library library) {
        foreach (var name in Lifetimes.Keys.Concat(Waits.Keys)) {
            if (!library.Words.Any(word => word.Name == name)) {
                throw new InvalidOperationException($"{name} has lifetime or waiting metadata in {Heading}, but {library.File} doesn't define it.");
            }
        }

        foreach (var word in library.Words) {
            if (Lifetimes.TryGetValue(word.Name, out var lifetime)) {
                word.Lifetime = lifetime;
            }

            if (Waits.TryGetValue(word.Name, out var waiting)) {
                word.Waiting = waiting;
            }
        }

        return library.Words;
    }
}
