using System.Diagnostics;

namespace Forth;

internal class Analysis(string main, State state) {
    public const long Budget = 1_000_000;
    public const int Deepest = 64;

    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly long started = Stopwatch.GetTimestamp();
    private long steps;
    private long checkAt;

    public string Main { get; } = main;
    public State State { get; } = state;
    public Dictionary<string, Document> Documents { get; } = [];
    public List<Diagnostic> Diagnostics { get; } = [];
    public List<Diagnostic> Failures { get; } = [];
    public List<Diagnostic> Unread { get; } = [];
    public List<Symbol> Symbols { get; } = [];
    public Dictionary<Word, Symbol> Defined { get; } = new(ReferenceEqualityComparer.Instance);
    public bool Guessing { get; set; }
    public bool Unsure { get; set; }
    public bool Complete { get; set; } = true;
    public int Tick { get; set; }
    public CancellationToken Cancellation { get; init; }
    public string[] Roots { get; init; } = [];
    public string Area { get; init; } = "";
    public List<Doubt> Doubts { get; } = [];
    public int Depth { get; set; }
    public int Elsewhere { get; set; }
    public int Branches { get; set; }
    public Dictionary<string, Doubt> Conditional { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void Spend(long count) {
        steps += count;

        if (steps < checkAt) {
            return;
        }

        checkAt = steps + 1024;

        if (steps > Budget || Stopwatch.GetElapsedTime(started) > Limit || Cancellation.IsCancellationRequested) {
            throw new OperationCanceledException();
        }
    }

    public bool Reads(string path) {
        var real = Reader.Real(path);
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return Roots.Any(root => real.Equals(root, comparison) || real.StartsWith(Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar, comparison));
    }
}
