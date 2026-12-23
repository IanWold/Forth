namespace Forth;

internal class Library {
    public Library(int number, string file, string text, Func<Library, LibraryWord[]> words) {
        Number = number;
        File = file;
        Text = text;
        Words = words(this);
    }

    public int Number { get; }
    public string File { get; }
    public string Text { get; }
    public LibraryWord[] Words { get; }

    public Result Call(State state, LibraryWord word) {
        if (Checker.EffectOf(word) is { Known: true } contract) {
            if (state.Stack.Count < contract.Takes) {
                return Errors.Underflow(contract.Takes);
            }

            if (state.Floats.Count < contract.FloatsTaken) {
                return Errors.FloatsUnderflow(contract.FloatsTaken);
            }

            if (state.Bigs.Count < contract.BigsTaken) {
                return Errors.BigsUnderflow(contract.BigsTaken);
            }
        }

        if (state.LibraryTargets.ElementAtOrDefault(Number) is not { } targets) {
            return new Error(Errors.Unsupported, $"{File} isn't loaded.");
        }

        var target = targets[word.Index];
        var job = state.Job;
        var caught = job.Caught;

        job.Caught = null;

        try {
            return target.Action(state) switch {
                Error error => Outside(error.In(target)),
                var result => result,
            };
        }
        finally {
            job.Caught = caught;
        }
    }

    private static Error Outside(Error error) {
        if (error.Located) {
            return error;
        }

        Frame? last = null;

        for (var frame = error.Trace; frame is not null; frame = frame.Inner) {
            if (frame.Body is { Library: not null }) {
                last = frame;
            }
        }

        return last is null ? error : error with { Trace = last.Inner, Dropped = last.Inner is not null && error.Dropped };
    }
}
