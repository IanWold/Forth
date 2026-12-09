namespace Forth;

public class Interpreter {
    private readonly State state;
    private readonly bool multiLineComments;

    public Interpreter(Output output, bool multiLineComments) {
        state = new State(output);
        this.multiLineComments = multiLineComments;
    }

    public bool IsDefining => state.IsDefining;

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

        if (state.IsDefining) {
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

        if (state.TryFind(token, out var word)) {
            if (word.Immediate || !state.IsCompiling) {
                return word.Action(state);
            }

            state.Compile(word.Call);
            return Result.Ok;
        }

        if (double.TryParse(token, out var value)) {
            return Literal(value);
        }

        return new Error("Unable to recognize word.");
    }

    private Result Literal(double value) {
        if (state.IsCompiling) {
            state.Compile(Push(value));
        }
        else {
            state.Stack.Push(value);
        }

        return Result.Ok;
    }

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
