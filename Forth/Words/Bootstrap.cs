namespace Forth;

internal static class Bootstrap {
    public static readonly Library[] Order = [Libraries.Statistics, Libraries.Files, Libraries.Formats];

    public static void Run(State state, IReadOnlyList<Library> libraries) {
        var printed = new StringWriter();

        state.Output.Divert(printed);
        state.Memory[State.Warnings] = -2;
        state.LibraryTargets = new Word[]?[libraries.Max(library => library.Number) + 1];

        try {
            foreach (var library in libraries) {
                Load(state, library, printed);
            }
        }
        finally {
            state.Memory[State.Warnings] = -1;
            state.Output.Restore();
        }

        state.Memory.Protect();
    }

    private static void Load(State state, Library library, StringWriter printed) {
        var list = new WordList(0, library.File, []);
        var source = new LibrarySource(library);
        var text = new TextInterpreter(state.Memory, new Compiler(list) { Library = library }) { Source = source };

        text.Sources.Add(source);
        text.Order.AddRange([list, state.Forth]);

        var settings = Settings(state);
        var result = state.Interpret(text, () => Interpret(state));

        if (result is not Ok) {
            throw new InvalidOperationException($"{library.File}:{source.Line}: {(result is Error error ? error.Message : "Ends the program.")}");
        }

        if (Problem(state, library, text, list, settings, printed) is { } problem) {
            throw new InvalidOperationException($"{library.File}: {problem}");
        }

        state.LibraryTargets[library.Number] = [.. library.Words.Select(word => list.History.Last(target => target.Name.Equals(word.Name, StringComparison.OrdinalIgnoreCase)))];

        foreach (var (word, target) in library.Words.Zip(state.LibraryTargets[library.Number]!)) {
            target.Name = word.Name;
        }
    }

    private static long[] Settings(State state) =>
        [.. state.Memory.Span(State.Base, State.UserArea - State.Base), state.Precision, state.ExactFloats ? 1 : 0];

    private static Result Interpret(State state) {
        while (state.Refill()) {
            if (Interpreter.Interpret(state) is not Ok and var result) {
                return result;
            }
        }

        return Result.Ok;
    }

    private static string? Problem(State state, Library library, TextInterpreter text, WordList list, long[] settings, StringWriter printed) {
        if (text.Compiler.IsDefining || text.Compiler.Control.Count > 0 || text.Compiling) {
            return "Has an unclosed definition.";
        }

        if (Depths.Of(state) != default) {
            return "Leaves items on a stack.";
        }

        if (!Settings(state).SequenceEqual(settings)) {
            return "Changes a setting, such as base or precision.";
        }

        if (text.Compiler.Current != list || !text.Order.SequenceEqual([list, state.Forth])) {
            return "Changes the search order.";
        }

        if (state.Unreported is [var warning, ..]) {
            return warning;
        }

        if (printed.GetStringBuilder().Length > 0) {
            return "Prints as it loads.";
        }

        if (state.Scheduler.HasTasks || state.Loaded.Count + state.Included.Count > 0) {
            return "Starts tasks or loads files.";
        }

        return library.Words.FirstOrDefault(word => !list.TryGet(word.Name, out _)) is { } missing ? $"Doesn't define {missing.Name}." : null;
    }
}
