using System.Diagnostics;

namespace Forth;

internal class Alarm : IDisposable {
    private const double Longest = uint.MaxValue - 1;

    private readonly State state;
    private readonly long deadline;
    private readonly Timer timer;

    public Alarm(State state, long deadline) {
        this.state = state;
        this.deadline = deadline;
        timer = new Timer(_ => Ring(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        Ring();
    }

    public void Dispose() {
        timer.Dispose();
        GC.SuppressFinalize(this);
    }

    private void Ring() {
        var left = Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), deadline);

        if (left <= TimeSpan.Zero) {
            state.Wake();
            return;
        }

        try {
            timer.Change(TimeSpan.FromMilliseconds(Math.Min(Math.Ceiling(left.TotalMilliseconds), Longest)), Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException) {
        }
    }
}
