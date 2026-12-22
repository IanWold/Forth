namespace Forth;

public class WordSet(string heading, string? list = null) {
    public string Heading { get; } = heading;
    public string? List { get; } = list;
    public List<Word> Words { get; } = [];

    public Word this[string name, string description] {
        set {
            value.Name = name;
            value.Description = description;
            Words.Add(value);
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
