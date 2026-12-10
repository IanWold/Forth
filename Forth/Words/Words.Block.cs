namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> BlockWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Block
        ["BLK"] = Constant(State.Blk),
        ["SCR"] = Constant(State.Scr),
        ["BLOCK"] = Take((state, number) => Assign(state, number, read: true)),
        ["BUFFER"] = Take((state, number) => Assign(state, number, read: false)),
        ["UPDATE"] = new(state => state.Blocks.Update()),
        ["SAVE-BUFFERS"] = new(state => state.Blocks.Save()),
        ["FLUSH"] = new(state => state.Blocks.Flush()),

        ["EMPTY-BUFFERS"] = new(state => {
            state.Blocks.Empty();
            return Result.Ok;
        }),

        ["LOAD"] = Take(Load),

        ["THRU"] = new(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var last = state.Stack.Pop();
            var first = state.Stack.Pop();
            
            if (!Blocks.IsValid(first) || !Blocks.IsValid(last)) {
                return Errors.Thrown(Errors.InvalidBlock);
            }

            for (var number = first; number <= last; number++) {
                var result = Load(state, number);
                if (result is not Ok) {
                    return result;
                }
            }

            return Result.Ok;
        }),

        ["LIST"] = Take((state, number) => {
            var result = state.Blocks.Get(number, read: true, out var address);
            if (result is not Ok) {
                return result;
            }

            state.Memory[State.Scr] = number;
            state.Output.EndLine();
            state.Output.WriteLine($"Screen {number}");

            for (var line = 0; line < Blocks.Size / Blocks.LineLength; line++) {
                var text = ReadText(state, address + line * Blocks.LineLength, Blocks.LineLength).ToString();
                var shown = string.Create(text.Length, text, (span, text) => {
                    for (var i = 0; i < text.Length; i++) {
                        span[i] = char.IsControl(text[i]) ? ' ' : text[i];
                    }
                });

                state.Output.WriteLine($"{line,2} {shown.TrimEnd()}");
            }

            return Result.Ok;
        }),
    };

    private static Result Assign(State state, long number, bool read) {
        var result = state.Blocks.Get(number, read, out var address);
        if (result is Ok) {
            state.Stack.Push(address);
        }

        return result;
    }

    private static Result Load(State state, long number) {
        var result = ReadBlock(state, number, out var text);
        if (result is not Ok) {
            return result;
        }

        return Interpreter.Load(state, new BlockSource(number, text, next => ReadBlock(state, next, out var line) is Ok ? line : null));
    }

    private static Result ReadBlock(State state, long number, out string text) {
        var result = state.Blocks.Get(number, read: true, out var address);

        text = result is Ok ? ReadText(state, address, Blocks.Size).ToString() : "";

        return result;
    }
}
