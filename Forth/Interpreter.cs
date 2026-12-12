using System.Runtime.CompilerServices;

namespace Forth;

public class Interpreter {
    private readonly State state;
    private readonly UserSource user;

    public Interpreter(Output output, Input input, IEnumerable<string>? arguments = null) {
        state = new State(output, input, arguments ?? ["ians-forth"]);
        user = new UserSource(() => {
            output.EndLine();
            output.WriteLine(">");
            return input.ReadLine();
        });
        state.Push(user);
    }

    public bool IsDefining => state.IsDefining;

    public string? NextArgument() =>
        state.NextArgument();

    public Result Interpret(string line) {
        user.Enter(line);
        state.Reload();
        return Finish(Guard(() => Interpret(state)));
    }

    public Result Include(string path) {
        var result = Guard(() => Include(state, path));

        if (result is Ok && state.Definition is { } definition) {
            while (definition.Enclosing is { } enclosing) {
                definition = enclosing;
            }

            result = new Error(Errors.ControlMismatch, $"{path}: Unclosed definition of {(definition.Named ? definition.Word.Name : ":NONAME")}.");
        }

        return Finish(result);
    }

    public static Result Interpret(State state) {
        var tokens = state.Tokens;

        for (var token = tokens.Next(); !token.IsEmpty; token = tokens.Next()) {
            state.TokenStart = tokens.Start;
            var result = Execute(state, token);
            if (result is not Ok) {
                return result is Error error ? error.Within(token) : result;
            }
        }

        return Result.Ok;
    }

    public static Result Evaluate(State state, string text, long address) {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            return Errors.Overflow();
        }

        state.Push(new StringSource(text, address));

        try {
            return Interpret(state);
        }
        finally {
            state.Pop();
        }
    }

    public static Result Load(State state, BlockSource source) {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            return Errors.Overflow();
        }

        state.Push(source);

        try {
            var result = Interpret(state);
            return result is Error { Located: false } error
                ? error with { Message = $"Block {source.Block}: {error.Message}", Located = true }
                : result;
        }
        finally {
            state.Pop();
        }
    }

    public static Result Include(State state, string path) {
        if (Resolve(state, path) is not string resolved) {
            return new Error(Errors.MissingFile, $"File not found: {path}");
        }

        FileStream stream;
        try {
            stream = new FileStream(resolved, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}");
        }

        return IncludeFile(state, state.OpenFile(stream), resolved);
    }

    public static Result IncludeFile(State state, long id, string path) {
        if (!state.TryGetFile(id, out var stream)) {
            return new Error(Errors.FileError, "Invalid file.");
        }

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            state.CloseFile(id);
            return Errors.Overflow();
        }

        state.Included.Add(Path.GetFullPath(path));
        var source = new FileSource(id, path, stream);
        state.Push(source);

        try {
            while (state.Refill()) {
                var result = Interpret(state);
                if (result is Error { Located: false } error) {
                    return error with { Message = $"{path}:{source.Line}: {error.Message}", Located = true };
                }

                if (result is not Ok) {
                    return result;
                }
            }

            return Result.Ok;
        }
        catch (IOException exception) {
            return new Error(Errors.FileError, $"Unable to read {path}: {exception.Message}") { Located = true };
        }
        finally {
            state.Pop();
            state.CloseFile(id);
        }
    }

    public static string? Resolve(State state, string path) {
        if (!Path.IsPathRooted(path)) {
            for (var i = state.Sources.Count - 1; i >= 0; i--) {
                if (state.Sources[i] is FileSource file) {
                    var relative = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file.Path)) ?? "", path);
                    if (File.Exists(relative)) {
                        return relative;
                    }

                    break;
                }
            }
        }

        return File.Exists(path) ? path : null;
    }

    private static Result Execute(State state, ReadOnlySpan<char> token) {
        if (state.IsCompiling && state.Definition!.TryGetLocal(token, out var local)) {
            state.Compile(Words.Local(local));
            return Result.Ok;
        }

        if (!state.NumberNames && TryParseInteger(token, out var integer) && state.IsDecimal) {
            return Literal(state, integer);
        }

        if (state.TryFind(token, out var word)) {
            if (word.Immediate || !state.IsCompiling) {
                return word.Action(state);
            }

            state.Compile(word);
            return Result.Ok;
        }

        return Number.TryParse(token, state.Radix, out var number, out var real) switch {
            NumberKind.Cell => Literal(state, (long)number),
            NumberKind.DoubleCell => Literal(state, Words.Literal((long)number, (long)(number >> 64))),
            NumberKind.Float => Literal(state, Words.FloatLiteral(real)),
            _ => new Error(Errors.Undefined, "Unable to recognize word."),
        };
    }

    private static Result Literal(State state, long value) {
        if (state.IsCompiling) {
            state.Compile(Words.Literal(value));
        }
        else {
            state.Stack.Push(value);
        }

        return Result.Ok;
    }

    private static Result Literal(State state, Instruction push) {
        if (!state.IsCompiling) {
            return push(state);
        }

        state.Compile(push);
        return Result.Ok;
    }

    private static bool TryParseInteger(ReadOnlySpan<char> word, out long value) {
        var negative = word.StartsWith('-');
        var digits = negative ? word[1..] : word;
        value = 0;

        if (digits.IsEmpty || digits.Length > 19) {
            return false;
        }

        var magnitude = 0UL;
        foreach (var c in digits) {
            if (!char.IsAsciiDigit(c)) {
                return false;
            }

            magnitude = magnitude * 10 + (uint)(c - '0');
        }

        value = negative ? -(long)magnitude : (long)magnitude;
        return true;
    }

    private Result Guard(Func<Result> run) {
        try {
            return run();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException) {
            while (state.Sources.Count > 1) {
                state.Pop();
            }

            return new Error(Errors.Unsupported, $"Internal error: {exception.Message}");
        }
    }

    private Result Finish(Result result) {
        if (result is Error error) {
            state.Reset(keepStacks: error.Code == Errors.Quit);
        }

        return result;
    }
}
