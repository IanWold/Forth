namespace Forth;

internal record Error(long Code, string Text) {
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
    public (string Text, int Depth)[]? Labels { get; init; }
    public Word? Gone { get; init; }
    public string? Misuse { get; init; }

    public Error Within(ReadOnlySpan<char> context) =>
        Located ? this : Add(context.ToString(), null, null, 0);

    public Error Within(Word word, bool given = false) =>
        Located ? this : Add(word.Name, word, null, 0, given);

    public Error Within(Word[] code, int index) =>
        Located ? this : Add(code[index].Name, code[index], code, index);

    public Error In(Body body) =>
        Trace is { Body: null, Code: { } code } frame && ReferenceEquals(code, body.Code) ? this with { Trace = frame with { Body = body } } : this;

    public Error In(Word word) =>
        word.Body is { } body ? In(body) : this;

    private Error Add(string name, Word? word, Word[]? code, int index, bool given = false) {
        if (Gone is { } gone && ReferenceEquals(word, gone)) {
            return this with { Gone = null };
        }

        var error = word is null ? this : In(word);

        if (!error.Dropped && error.Trace is { } last && code is not null && last.Repeats(code, index)) {
            return error with { Trace = last with { Count = last.Count + 1 } };
        }

        if (error.Trace is { Depth: >= TraceLimit }) {
            return error.Dropped ? error : error with { Dropped = true };
        }

        return error with { Trace = new Frame(name, word, code, index, error.Trace) { Given = given } };
    }

    public Error At(string place, bool included = true) =>
        this with { Place = place, Located = true, Included = included ? [] : null, Opened = null };

    public Error Flatten(string prefix) =>
        this with { Text = $"{prefix}{Chain}", Trace = null, Dropped = false, Labels = null };

    public Error Joined() =>
        Located || Task is not { } task ? this : this with { Trace = new Frame("", null, null, 0, Trace) { Task = task }, Task = null };

    public Error Reworded(string label) =>
        this with { Labels = [(label.EndsWith('.') && !label.EndsWith("..", StringComparison.Ordinal) ? label[..^1] : label, Trace?.Depth ?? 0), .. Labels ?? []] };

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

    public string Headline =>
        Compose(named: true);

    public string Reason =>
        Compose(named: false);

    public string Chain {
        get {
            var frames = Frames();
            var (labels, package) = Parts(frames);
            List<string> parts = [];
            var named = frames.Count > 0 && Named(frames[0]) is not null ? 1 : 0;
            var more = false;
            var next = labels.Count - 1;

            for (var i = 0; i < frames.Count && !more; i++) {
                while (i > 0 && next >= 0 && Labels![next].Depth <= i) {
                    parts.Add(labels[next--]);
                }

                var name = frames[i].Task is not { } task
                    ? Passes(frames, i)
                        ? ""
                        : Named(frames[i]) ?? ""
                    : Repeated(frames, i, task)
                        ? ""
                        : task;

                for (var j = i == 0 ? 1 : 0; j < frames[i].Count && name.Length > 0; j++) {
                    if (named == ChainLimit) {
                        more = true;
                        break;
                    }

                    parts.Add(name);
                    named++;
                }
            }

            while (next >= 0) {
                parts.Add(labels[next--]);
            }

            parts.Reverse();

            return $"{(more ? "... " : "")}{string.Concat(parts.Select(part => $"{part}: "))}{package}{Innermost(frames)}{Text}";
        }
    }

    public string Message {
        get {
            if (Place is { } place) {
                return $"{place}: error: {Headline} [{Code}]";
            }

            var frames = Frames();
            var task = Task is { } name && !Repeated(frames, frames.Count, name) ? $"{name}: " : "";

            return $"{task}{(Located ? Headline : Chain)}";
        }
    }

    public string Where(string? line) {
        var frames = Frames();
        var at = frames.FindIndex(frame => frame.Body is not null && !frame.Private);
        var marker = frames.FindIndex(Math.Max(at, 0), frame => frame.Task is not null);
        var where = at >= 0
            ? frames[at].Calling!.Text["at ".Length..]
            : marker >= 0
                ? frames.Select(Named).FirstOrDefault(name => name is { Length: > 0 }) ?? ""
                : line ?? "";

        return marker >= 0 ? $"{where} in task {frames[marker].Task}".TrimStart() : where;
    }

    public List<string> Lines() =>
        [Message, .. Steps().Select(step => $"  {step.Text}")];

    public List<Step> Steps() {
        List<Step> steps = [];
        var frames = Frames();
        var all = Place is not null;
        var since = 0;

        for (var i = 0; i < frames.Count; i++) {
            var frame = frames[i];

            if (frame.Private) {
                continue;
            }

            if (frame.Task is { } boundary) {
                if (all || steps.Count > since) {
                    steps.Add(new(Step.Task, boundary, null));
                }

                since = steps.Count;
                continue;
            }

            if (i > 0 && frames[i - 1].Code is null && frame.Name.Length > 0 && (all || frame.Word is { File: not null })) {
                steps.Add(frame.Called);
            }

            if (frame.Calling is { } calling && (all || frame.FromFile)) {
                steps.Add(calling with { Times = frame.Count });
            }
        }

        if (Dropped && steps.Count > 0) {
            steps.Add(new(Step.More, null, null));
        }

        foreach (var place in Included ?? []) {
            steps.Add(new(Step.Include, null, place));
        }

        if (all && Task is { } task) {
            steps.Add(new(Step.Task, task, null));
        }

        return steps;
    }

    private string Compose(bool named) {
        var frames = Frames();
        var (labels, package) = Parts(frames);
        var entry = named ? Entry(frames) : -1;
        var outer = entry < 0 ? 0 : (Labels ?? []).Count(label => label.Depth > entry);

        return $"{string.Concat(labels.Take(outer).Select(label => $"{label}: "))}{(entry < 0 ? "" : $"{frames[entry].Name}: ")}{string.Concat(labels.Skip(outer).Select(label => $"{label}: "))}{package}{(named ? Innermost(frames) : "")}{Text}";
    }

    private static int Entry(List<Frame> frames) {
        if (frames.Find(frame => frame.Body is not null)?.Body!.Package is null) {
            return -1;
        }

        var boundary = frames.FindIndex(frame => frame.Task is not null);

        for (var i = 1; i < (boundary < 0 ? frames.Count : boundary); i++) {
            var called = frames[i].Word ?? frames[i - 1].Body?.Owner;

            if (Named(frames[i]) is { } name && called is { Body.Package: { } home } && called.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && frames[i].Body?.Package != home) {
                return i;
            }
        }

        return -1;
    }

    private (List<string> Labels, string Package) Parts(List<Frame> frames) {
        List<string> labels = [];
        string? previous = null;

        foreach (var (label, depth) in Labels ?? []) {
            labels.Add($"{Prefix(depth < frames.Count ? frames[depth].Body?.Package : null)}{label}");
        }

        return (labels, Prefix(frames.Find(frame => frame.Body is not null)?.Body!.Package));

        string Prefix(string? package) {
            var shown = package is not null && package != previous;
            previous = package;

            return shown ? $"{package}: " : "";
        }
    }

    private static bool Repeated(List<Frame> frames, int boundary, string task) {
        for (var i = boundary - 1; i >= 0 && frames[i].Task is null; i--) {
            if (Named(frames[i]) is { } name) {
                return name.Equals(task, StringComparison.OrdinalIgnoreCase);
            }
        }

        return false;
    }

    private static bool Passes(List<Frame> frames, int i) =>
        i > 0 && frames[i - 1].Given;

    private static string Innermost(List<Frame> frames) =>
        frames.Count > 0 && Named(frames[0]) is { } name ? $"{name}: " : "";

    private static string? Named(Frame frame) =>
        frame.Task is not null || frame.Name.Length == 0 || frame.Private || Throws(frame) ? null : frame.Name;

    private static bool Throws(Frame frame) =>
        (frame.Name.Equals("THROW", StringComparison.OrdinalIgnoreCase) || frame.Name.Equals("THROW$", StringComparison.OrdinalIgnoreCase))
        && (frame.Word is null || Words.TryGetBuiltIn(frame.Word.Name, out var builtIn, out _) && ReferenceEquals(builtIn, frame.Word));
}
