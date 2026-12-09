using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace Forth;

public class Interpreter {
    private readonly State state;
    private readonly FrozenDictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> builtins = Words.Dictionary.GetAlternateLookup<ReadOnlySpan<char>>();
    private readonly Dictionary<string, Word>.AlternateLookup<ReadOnlySpan<char>> definitions;
    private readonly bool multiLineComments;

    public Interpreter(Output output, bool multiLineComments) {
        state = new State(output);
        this.multiLineComments = multiLineComments;
        definitions = state.Definitions.GetAlternateLookup<ReadOnlySpan<char>>();
    }

    public bool IsCompiling => state.IsCompiling;

    public Result Interpret(string line) {
        var tokens = state.Tokens;
        tokens.Reset(line);

        if (state.InComment) {
            state.SkipComment();
        }

        for (var token = tokens.Next(); !token.IsEmpty; token = tokens.Next()) {
            switch (Execute(token)) {
                case Error(var message):
                    state.Blocks.Clear();
                    state.ReturnStack.Clear();
                    return new Error($"{token}: {message}");
                case Bye:
                    return Result.Bye;
            }
        }

        if (!multiLineComments) {
            state.InComment = false;
        }

        return Result.Ok;
    }

    public Result EndOfFile() {
        if (state.InComment) {
            state.InComment = false;
            return new Error("Unclosed comment.");
        }

        if (state.IsCompiling) {
            var name = state.Blocks.OfType<Definition>().Single().Name;
            state.Blocks.Clear();
            return new Error($"Unclosed definition of {name}.");
        }

        return Result.Ok;
    }

    private Result Execute(ReadOnlySpan<char> token) {
        if (TryParseInteger(token, out var integer)) {
            return Literal(integer);
        }

        if (TryFind(token, out var word)) {
            if (word.Immediate || !state.IsCompiling) {
                return word.Action(state);
            }

            state.Compile(Call(word));
            return Result.Ok;
        }

        if (double.TryParse(token, out var value)) {
            return Literal(value);
        }

        return new Error("Unable to recognize word.");
    }

    private bool TryFind(ReadOnlySpan<char> name, [MaybeNullWhen(false)] out Word word) =>
        (state.Definitions.Count > 0 && definitions.TryGetValue(name, out word)) || builtins.TryGetValue(name, out word);

    private Result Literal(double value) {
        if (state.IsCompiling) {
            state.Compile(Push(value));
        }
        else {
            state.Stack.Push(value);
        }

        return Result.Ok;
    }

    private static Instruction Call(Word word) => state =>
        word.Action(state) switch {
            Error(var message) => new Error($"{word.Name}: {message}"),
            var result => result,
        };

    private static Instruction Push(double value) => state => {
        state.Stack.Push(value);
        return Result.Ok;
    };

    private static bool TryParseInteger(ReadOnlySpan<char> word, out double value) {
        var negative = word.StartsWith('-');
        var digits = negative ? word[1..] : word;
        value = 0;

        if (digits.IsEmpty || digits.Length > 15) {
            return false;
        }

        long result = 0;
        foreach (var c in digits) {
            if (!char.IsAsciiDigit(c)) {
                return false;
            }

            result = result * 10 + (c - '0');
        }

        value = negative ? -(double)result : result;
        
        return true;
    }
}
