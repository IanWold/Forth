namespace Forth;

public class Library {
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

    public Result Call(State state, int index, int cells, int floats, int bigs) {
        if (state.Stack.Count < cells) {
            return Errors.Underflow(cells);
        }

        if (state.Floats.Count < floats) {
            return Errors.FloatsUnderflow(floats);
        }

        if (state.Bigs.Count < bigs) {
            return Errors.BigsUnderflow(bigs);
        }

        if (state.Forwards[Number] is not { } targets) {
            if (Load(state) is Error failed) {
                return failed;
            }

            targets = state.Forwards[Number]!;
        }

        var job = state.Job;
        var caught = job.Caught;

        job.Caught = null;

        var result = targets[index].Action(state);

        job.Caught = caught;

        return result is Error error ? Inside(state, error) : result;
    }

    private static Error Inside(State state, Error error) {
        if (error.Located) {
            return error;
        }

        Frame? last = null;

        for (var frame = error.Trace; frame is not null; frame = frame.Inner) {
            if (frame.Code is { } code && state.LibraryCode.Contains(code)) {
                last = frame;
            }
        }

        return last is null ? error : error with { Trace = last.Inner, Dropped = last.Inner is not null && error.Dropped };
    }

    private Result Load(State state) {
        var list = new WordList(0, File, []);
        var text = new TextInterpreter(state.Memory, new Compiler(list) { Library = this });
        var source = new StringSource(Text, 0);
        var job = state.Job;
        var seals = job.Seals;
        var scope = job.Scope;
        var stack = state.Stack;
        var radix = state.Memory[State.Base];
        var warnings = state.Memory[State.Warnings];
        var here = state.Memory.Here;

        Seal[] sealing = [.. state.WordLists.Take(state.BuiltInLists).Select(builtIn => new Seal(builtIn.History.Count))];

        text.Sources.Add(source);
        text.Source = source;

        text.Order.AddRange([list, state.Forth]);

        job.Seals = sealing;
        job.Scope = null;

        state.Seal(sealing);

        state.Stack = new();
        state.Memory[State.Base] = 10;
        state.Memory[State.Warnings] = 0;
        state.Depth++;

        Result result;

        try {
            result = state.Interpret(text, () => Interpreter.Interpret(state));

            if (result is Ok && (text.Compiler.IsDefining || state.Stack.Count > 0)) {
                result = Errors.Mismatch($"{File} has to end with every definition closed and the stack empty.");
            }
        }
        finally {
            if (seals is not null) {
                for (var i = 0; i < seals.Length; i++) {
                    seals[i].Absorb(sealing[i]);
                }
            }

            job.Seals = seals;
            job.Scope = scope;

            state.Seal(seals);
            
            state.Stack = stack;
            state.Memory[State.Base] = radix;
            state.Memory[State.Warnings] = warnings;
            state.Depth--;
        }

        if (result is not Ok) {
            return result;
        }

        var targets = new Word[Words.Length];

        for (var i = 0; i < Words.Length; i++) {
            if (!list.TryGet(Words[i].Name, out var target)) {
                return new Error(Errors.Undefined, $"{File} doesn't define {Words[i].Name}.");
            }

            targets[i] = target;
        }

        state.Forwards[Number] = targets;
        state.ForwardsFrom[Number] = here;

        return Result.Ok;
    }
}
