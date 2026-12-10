namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> SourceWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Input source
        ["SOURCE"] = new(state => {
            state.Stack.Push(state.SourceAddress(), state.Tokens.Length);
            return Result.Ok;
        }),

        [">IN"] = Constant(State.In),

        ["SOURCE-ID"] = new(state => {
            state.Stack.Push(state.Source.Id);
            return Result.Ok;
        }),

        ["EVALUATE"] = Region((state, address, length) => Interpreter.Evaluate(state, ReadText(state, address, length).ToString(), address)),

        ["REFILL"] = new(state => {
            state.Stack.Push(Flag(state.Refill()));
            return Result.Ok;
        }),

        ["SAVE-INPUT"] = new(state => {
            state.Stack.Push(state.Sources.Count, state.Source.Line, state.Memory[State.In], 3);
            return Result.Ok;
        }),

        ["RESTORE-INPUT"] = Take((state, count) => {
            if (count < 0 || count > state.Stack.Count) {
                return Errors.Underflow((int)Math.Min(count + 1, int.MaxValue));
            }

            Span<long> saved = stackalloc long[(int)Math.Min(count, 16)];
            for (var i = 0L; i < count; i++) {
                var value = state.Stack.Pop();
                if (i < saved.Length) {
                    saved[(int)i] = value;
                }
            }

            var source = state.Source;
            var restored = count == 3 && saved[2] == state.Sources.Count && source.TrySeek(saved[1]);
            if (restored) {
                state.Tokens.Reset(source, saved[0]);
            }

            state.Stack.Push(Flag(!restored));
            return Result.Ok;
        }),

        // Comments
        ["("] = Immediate(state => {
            state.Tokens.ReadUntil(')', out var closed);

            while (!closed && state.Source is FileSource) {
                if (!state.Refill()) {
                    return new Error(Errors.EndOfFile, "Unclosed comment.");
                }

                state.Tokens.ReadUntil(')', out closed);
            }

            return Result.Ok;
        }),

        ["\\"] = Immediate(state => {
            if (state.Source.Block > 0) {
                state.Memory[State.In] = Math.Min((state.Memory[State.In] / Blocks.LineLength + 1) * Blocks.LineLength, state.Tokens.Length);
            }
            else {
                state.Tokens.SkipLine();
            }
        }),

        // Conditional compilation
        ["[IF]"] = Immediate(state => {
            if (state.Stack.Count < 1) {
                return Errors.Underflow(1);
            }

            return state.Stack.Pop() == 0 ? Skip(state, toElse: true) : Result.Ok;
        }),

        ["[ELSE]"] = Immediate(state => Skip(state, toElse: false)),
        ["[THEN]"] = Immediate(_ => Result.Ok),
        ["[DEFINED]"] = Immediate(state => Defined(state, defined: true)),
        ["[UNDEFINED]"] = Immediate(state => Defined(state, defined: false)),
    };

    private static Result Skip(State state, bool toElse) {
        var depth = 0;

        while (true) {
            var token = state.Tokens.Next();
            if (token.IsEmpty) {
                if (!state.Refill()) {
                    return Result.Ok;
                }

                continue;
            }

            if (token.Equals("[IF]", StringComparison.OrdinalIgnoreCase)) {
                depth++;
            }
            else if (token.Equals("[ELSE]", StringComparison.OrdinalIgnoreCase)) {
                if (depth == 0 && toElse) {
                    return Result.Ok;
                }
            }
            else if (token.Equals("[THEN]", StringComparison.OrdinalIgnoreCase)) {
                if (depth-- == 0) {
                    return Result.Ok;
                }
            }
        }
    }

    private static Result Defined(State state, bool defined) {
        var name = state.Tokens.Next();
        if (name.IsEmpty) {
            return Errors.Name();
        }

        state.Stack.Push(Flag(state.TryFind(name, out _) == defined));
        return Result.Ok;
    }
}
