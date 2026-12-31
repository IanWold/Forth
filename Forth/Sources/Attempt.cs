namespace Forth;

internal class Attempt(Job job) {
    public Job Job { get; } = job;
    public Attempt? Lead { get; init; }
    public bool Done { get; set; }
    public Result Outcome { get; set; } = Result.Ok;
    public List<string> Recorded { get; } = [];
}
