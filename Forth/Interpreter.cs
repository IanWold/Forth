namespace Forth;

public class Interpreter(Output output, Input input, bool multiLineComments) {
    private readonly State state = new(output, input);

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
        if (TryParseInteger(token, out var integer) && state.IsDecimal) {
            return Literal(integer);
        }

        if (state.TryFind(token, out var word)) {
            if (word.Immediate || !state.IsCompiling) {
                return word.Action(state);
            }

            state.Compile(word.Call);
            return Result.Ok;
        }

        return Number.TryParse(token, state.Radix, out var number, out var real) switch {
            NumberKind.Cell => Literal((long)number),
            NumberKind.DoubleCell => Literal(Push((long)number, (long)(number >> 64))),
            NumberKind.Float => Literal(Push(real)),
            _ => new Error("Unable to recognize word."),
        };
    }

    private Result Literal(long value) {
        if (state.IsCompiling) {
            state.Compile(Push(value));
        }
        else {
            state.Stack.Push(value);
        }

        return Result.Ok;
    }

    private Result Literal(Instruction push) {
        if (!state.IsCompiling) {
            return push(state);
        }

        state.Compile(push);
        return Result.Ok;
    }

    private static Instruction Push(long value) => state => {
        state.Stack.Push(value);
        return Result.Ok;
    };

    private static Instruction Push(long low, long high) => state => {
        state.Stack.Push(low);
        state.Stack.Push(high);
        return Result.Ok;
    };

    private static Instruction Push(double value) => state => {
        state.Floats.Push(value);
        return Result.Ok;
    };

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
}
