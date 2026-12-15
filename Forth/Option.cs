namespace Forth;

public enum OptionKind {
    Switch,
    Number,
    Duration,
    Text,
}

public class Option(OptionKind kind, string[] forms, string description, string shown, long address) {
    public OptionKind Kind => kind;
    public string[] Forms => forms;
    public string Description => description;
    public string Default => shown;
    public long Address => address;
}
