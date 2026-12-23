using System.Diagnostics;

namespace Forth;

internal class Clock {
    public const long Earliest = -62_135_596_800;
    public const long Latest = 253_402_300_799;

    public static readonly long PerMillisecond = Stopwatch.Frequency / 1000;

    public Clock(Job owner, long start) {
        Owner = owner;
        Start = start;
        Origin = Ticks = Stopwatch.GetTimestamp();
    }

    public Job Owner { get; }
    public long Start { get; }
    public long Origin { get; }
    public long Ticks { get; set; }
    public long Limit { get; set; } = long.MaxValue;
    public long Quiet { get; set; } = -1;
    public int Others { get; set; }
    public List<Channel> Channels { get; } = [];

    public static long Now(Clock? clock) =>
        clock?.Ticks ?? Stopwatch.GetTimestamp();

    public static long Later(Clock? clock, long milliseconds) =>
        Now(clock) + Math.Clamp(milliseconds, 0, long.MaxValue / 4 / PerMillisecond) * PerMillisecond;

    public static long Microseconds(Clock? clock) =>
        clock is null
            ? (DateTime.UtcNow - DateTime.UnixEpoch).Ticks / 10
            : clock.Start * 1_000_000 + (long)((Int128)(clock.Ticks - clock.Origin) * 1_000_000 / Stopwatch.Frequency);

    public static long Seconds(Clock? clock, long at) {
        var microseconds = Microseconds(clock) - (long)((Int128)(Now(clock) - at) * 1_000_000 / Stopwatch.Frequency);

        return microseconds / 1_000_000 - (microseconds % 1_000_000 < 0 ? 1 : 0);
    }

    public static long Seconds(Clock? clock) =>
        Seconds(clock, Now(clock));

    public static DateTime Local(Clock? clock) =>
        clock is null
            ? DateTime.Now
            : TimeZoneInfo.ConvertTimeFromUtc(DateTime.UnixEpoch.AddSeconds(Math.Clamp(Seconds(clock), Earliest, Latest)), TimeZoneInfo.Local);

    public void Stop() {
        foreach (var channel in Channels) {
            channel.Close();
        }

        Channels.Clear();
    }
}
