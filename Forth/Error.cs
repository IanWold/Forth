namespace Forth;

public record Error(long Code, string Text) {
    private const int ChainLimit = 8;
    private const int TraceLimit = 32;

    public bool Located { get; init; }
    public string? Unknown { get; init; }
    public Frame? Trace { get; init; }
    public bool Dropped { get; init; }
    public string? Place { get; init; }
    public string[]? Included { get; init; }
    public string? Task { get; init; }
    public (int Line, int Column)? Opened { get; init; }
    public Bye? Leaving { get; init; }

    public Error Within(ReadOnlySpan<char> context) =>
        Located ? this : Add(context.ToString(), null, null, 0);

    public Error Within(Word word) =>
        Located ? this : Add(word.Name, word, null, 0);

    public Error Within(Word[] code, int index) =>
        Located ? this : Add(code[index].Name, code[index], code, index);

    public Error In(Body body) =>
        Trace is { Body: null, Code: { } code } frame && ReferenceEquals(code, body.Code) ? this with { Trace = frame with { Body = body } } : this;

    public Error In(Word word) =>
        word.Body is { } body ? In(body) : this;

    private Error Add(string name, Word? word, Word[]? code, int index) {
        var error = word is null ? this : In(word);

        if (error.Trace is { } last && code is not null && last.Repeats(code, index)) {
            return error with { Trace = last with { Count = last.Count + 1 } };
        }

        if (error.Trace is { Depth: >= TraceLimit }) {
            return error.Dropped ? error : error with { Dropped = true };
        }

        return error with { Trace = new Frame(name, word, code, index, error.Trace) };
    }

    public Error At(string place, bool included = true) =>
        this with { Place = place, Located = true, Included = included ? [] : null, Opened = null };

    public Error Flatten(string prefix) =>
        this with { Text = $"{prefix}{Chain}", Trace = null, Dropped = false };

    public Error IncludedFrom(string place) =>
        Included is { } included ? this with { Included = [.. included, place] } : this;

    public List<Frame> Frames() {
        List<Frame> frames = [];

        for (var frame = Trace; frame is not null; frame = frame.Inner) {
            frames.Add(frame);
        }

        frames.Reverse();

        return frames;
    }

    public string Chain {
        get {
            List<string> names = [];

            foreach (var frame in Frames()) {
                for (var i = 0; i < frame.Count && names.Count <= ChainLimit && frame.Name.Length > 0; i++) {
                    names.Add(frame.Name);
                }
            }

            var more = names.Count > ChainLimit;

            if (more) {
                names.RemoveAt(ChainLimit);
            }

            names.Reverse();

            return $"{(more ? "... " : "")}{string.Concat(names.Select(name => $"{name}: "))}{Text}";
        }
    }

    public string Message =>
        Place is { } place ? $"{place}: error: {(Trace is not null && Frames()[0].Name is { Length: > 0 } name ? $"{name}: " : "")}{Text} [{Code}]"
        : $"{(Task is { } task ? $"{task}: " : "")}{(Located ? Text : Chain)}";

    public List<string> Lines() {
        List<string> lines = [Message];
        var frames = Frames();
        var all = Place is not null;

        for (var i = 0; i < frames.Count; i++) {
            var frame = frames[i];

            if (i > 0 && frames[i - 1].Code is null && frame.Name.Length > 0 && (all || frame.Word is { File: not null })) {
                lines.Add($"  {frame.Called}");
            }

            if (frame.Calling is { } calling && (all || frame.FromFile)) {
                lines.Add(frame.Count > 1 ? $"  {calling}, {frame.Count} times" : $"  {calling}");
            }
        }

        if (Dropped && lines.Count > 1) {
            lines.Add("  ...");
        }

        foreach (var place in Included ?? []) {
            lines.Add($"  included from {place}");
        }

        if (all && Task is { } task) {
            lines.Add($"  in task {task}");
        }

        return lines;
    }
}
