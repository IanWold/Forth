namespace Forth;

internal class Testing {
    public long TestsRun { get; set; }
    public long TestsFailed { get; set; }
    public Coverage? Coverage { get; set; }
    public List<TestResult>? Results { get; set; }
    public string? Label { get; set; }
    public (string File, int Line)? Only { get; set; }

    public bool Placing => Results is not null || Only is not null;
}
