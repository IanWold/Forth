namespace Forth;

internal class Group(Job owner, Group? outer) {
    public Job Owner { get; } = owner;
    public Group? Outer { get; } = outer;
    public HashSet<Job> Members { get; } = [];
    public bool Open { get; set; } = true;
    public bool Waiting { get; set; }
    public bool Interrupted { get; set; }
    public Error? Failure { get; set; }
    public List<Error> Later { get; } = [];
}
