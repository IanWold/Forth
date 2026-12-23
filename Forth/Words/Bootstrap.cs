namespace Forth;

public static class Bootstrap {
    public static readonly Library[] Order = [Libraries.Statistics];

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

        var result = state.Interpret(text, () => Interpret(state));

        if (result is not Ok) {
            throw new InvalidOperationException($"{library.File}:{source.Line}: {(result is Error error ? error.Message : "Ends the program.")}");
        }

        if (Problem(state, library, text, list, printed) is { } problem) {
            throw new InvalidOperationException($"{library.File}: {problem}");
        }

        state.LibraryTargets[library.Number] = [.. library.Words.Select(word => list.History.Last(target => target.Name.Equals(word.Name, StringComparison.OrdinalIgnoreCase)))];
    }

    private static string? Unready(State state, WordList list) {
        foreach (var word in list.History) {
            foreach (var used in word.Body?.Code ?? []) {
                if (used is LibraryWord other && state.LibraryTargets.ElementAtOrDefault(other.Library.Number) is null) {
                    return $"{word.Name} uses {other.Name}, which {other.Library.File} hasn't defined yet.";
                }
            }
        }

        return null;
    }

    private static Result Interpret(State state) {
        while (state.Refill()) {
            if (Interpreter.Interpret(state) is not Ok and var result) {
                return result;
            }
        }

        return Result.Ok;
    }

    private static string? Problem(State state, Library library, TextInterpreter text, WordList list, StringWriter printed) {
        if (text.Compiler.IsDefining || text.Compiler.Control.Count > 0 || text.Compiling) {
            return "Has an unclosed definition.";
        }

        if (state.Stack.Count + state.ReturnStack.Count + state.Floats.Count + state.Bigs.Count + state.Loops.Count > 0) {
            return "Leaves items on a stack.";
        }

        if (state.Memory[State.Base] != 10 || state.Memory[State.Warnings] != -2 || text.Compiler.Current != list || !text.Order.SequenceEqual([list, state.Forth])) {
            return "Changes BASE, WARNINGS or the search order.";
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

        return library.Words.FirstOrDefault(word => !list.TryGet(word.Name, out _)) is { } missing ? $"Doesn't define {missing.Name}." : Unready(state, list);
    }
}
