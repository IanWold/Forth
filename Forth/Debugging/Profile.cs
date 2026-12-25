using System.Diagnostics;
using System.Globalization;

namespace Forth;

internal class Profile {
    private class Watched(Word word, Instruction action) {
        public Word Word { get; } = word;
        public Instruction Action { get; } = action;
        public Instruction? Wrapper { get; set; }
        public long Calls { get; set; }
        public long Working { get; set; }
        public long Waiting { get; set; }
    }

    private class Tally {
        public long Waited { get; set; }
        public int[] Depths { get; set; } = new int[16];
    }

    private readonly Dictionary<Word, int> watched = [with(ReferenceEqualityComparer.Instance)];
    private readonly List<Watched> entries = [];
    private readonly Dictionary<Job, Tally> tallies = [with(ReferenceEqualityComparer.Instance)];
    private Job? lastJob;
    private Tally? lastTally;

    public Profile? Outer { get; }

    public Profile(State state) {
        Outer = state.Profile;

        foreach (var word in state.Definitions()) {
            Watch(word);
        }
    }

    public void Define(Word word) {
        Outer?.Define(word);
        Watch(word);
    }

    public void Waited(Job job, long ticks) {
        TallyOf(job).Waited += ticks;
        Outer?.Waited(job, ticks);
    }

    public void Stop() {
        foreach (var (word, index) in watched) {
            if (ReferenceEquals(word.Action, entries[index].Wrapper)) {
                word.Action = entries[index].Action;
            }
        }
    }

    public List<string> Table() {
        var rows = entries.Where(entry => entry.Calls > 0).ToList();

        if (rows.Count == 0) {
            return [];
        }

        rows.Sort((a, b) => a.Working != b.Working ? b.Working.CompareTo(a.Working) : b.Calls.CompareTo(a.Calls));

        var cells = new string[rows.Count, 3];
        var calls = "Calls".Length;
        var times = "Working".Length;

        for (var i = 0; i < rows.Count; i++) {
            cells[i, 0] = rows[i].Calls.ToString(CultureInfo.InvariantCulture);
            cells[i, 1] = Words.Duration((double)rows[i].Working / Stopwatch.Frequency);
            cells[i, 2] = rows[i].Waiting > 0 ? Words.Duration((double)rows[i].Waiting / Stopwatch.Frequency) : "";
            calls = Math.Max(calls, cells[i, 0].Length);
            times = Math.Max(times, Math.Max(cells[i, 1].Length, cells[i, 2].Length));
        }

        List<string> lines = [$"{"Calls".PadLeft(calls)}  {"Working".PadLeft(times)}  {"Waiting".PadLeft(times)}  Word"];

        for (var i = 0; i < rows.Count; i++) {
            lines.Add($"{cells[i, 0].PadLeft(calls)}  {cells[i, 1].PadLeft(times)}  {cells[i, 2].PadLeft(times)}  {rows[i].Word.Label}");
        }

        return lines;
    }

    private Tally TallyOf(Job job) {
        if (ReferenceEquals(job, lastJob)) {
            return lastTally!;
        }

        if (!tallies.TryGetValue(job, out var tally)) {
            tallies[job] = tally = new();
        }

        lastJob = job;
        lastTally = tally;

        return tally;
    }

    private void Watch(Word word) {
        if (watched.ContainsKey(word)) {
            return;
        }

        var index = entries.Count;
        var entry = new Watched(word, word.Action);

        watched[word] = index;
        entries.Add(entry);

        word.Action = entry.Wrapper = state => {
            var tally = TallyOf(state.Job);

            entry.Calls++;

            if (tally.Depths.Length <= index) {
                tally.Depths = [.. tally.Depths, .. new int[Math.Max(index + 1, tally.Depths.Length * 2) - tally.Depths.Length]];
            }

            if (tally.Depths[index]++ > 0) {
                try {
                    return entry.Action(state);
                }
                finally {
                    tally.Depths[index]--;
                }
            }

            var waited = tally.Waited;
            var start = Stopwatch.GetTimestamp();

            try {
                return entry.Action(state);
            }
            finally {
                var waiting = tally.Waited - waited;

                entry.Working += Stopwatch.GetTimestamp() - start - waiting;
                entry.Waiting += waiting;
                tally.Depths[index]--;
            }
        };
    }
}
