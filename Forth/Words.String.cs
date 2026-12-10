using System.Text;

namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> StringWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Strings
        ["COMPARE"] = Regions((state, first, firstLength, second, secondLength) => {
            var memory = state.Memory;
            state.Stack.Push(Math.Sign(memory.Span(first, firstLength).SequenceCompareTo(memory.Span(second, secondLength))));
            return Result.Ok;
        }),

        ["SEARCH"] = Regions((state, text, textLength, pattern, patternLength) => {
            var memory = state.Memory;
            var index = memory.Span(text, textLength).IndexOf(memory.Span(pattern, patternLength));

            if (index < 0) {
                state.Stack.Push(text, textLength, Flag(false));
            }
            else {
                state.Stack.Push(text + index, textLength - index, Flag(true));
            }

            return Result.Ok;
        }),

        ["-TRAILING"] = Region((state, address, length) => {
            while (length > 0 && state.Memory[address + length - 1] == ' ') {
                length--;
            }

            state.Stack.Push(address, length);
            return Result.Ok;
        }),

        ["/STRING"] = Require((s, n, length, address) => s.Push(address + n, length - n)),

        ["SLITERAL"] = Compiling(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            if (!TryPopRegion(state, out var address, out var length)) {
                return Errors.Range();
            }

            var start = state.Memory.Here;
            foreach (var code in state.Memory.Span(address, length).ToArray()) {
                state.Memory.Add(code);
            }

            state.Compile(Literal(start, length));
            return Result.Ok;
        }),

        ["REPLACES"] = Regions((state, text, textLength, name, nameLength) => {
            state.Replacements[ReadText(state, name, nameLength)] = ReadText(state, text, textLength);
            return Result.Ok;
        }),

        ["SUBSTITUTE"] = Regions((state, source, sourceLength, target, capacity) => {
            var text = ReadText(state, source, sourceLength);
            var result = new StringBuilder();
            var count = 0;

            for (var i = 0; i < text.Length; i++) {
                if (text[i] != '%') {
                    result.Append(text[i]);
                    continue;
                }

                if (i + 1 < text.Length && text[i + 1] == '%') {
                    result.Append('%');
                    i++;
                    continue;
                }

                var end = text.IndexOf('%', i + 1);
                if (end < 0) {
                    result.Append(text, i, text.Length - i);
                    break;
                }

                var name = text[(i + 1)..end];
                if (state.Replacements.TryGetValue(name, out var replacement)) {
                    result.Append(replacement);
                    count++;
                }
                else {
                    result.Append(text, i, end - i + 1);
                }

                i = end;
            }

            var output = result.ToString();
            if (!TryPlace(state, target, capacity, output, out var length)) {
                state.Stack.Push(target, 0, -78);
                return Result.Ok;
            }

            state.Stack.Push(target, length, count);
            return Result.Ok;
        }),

        ["UNESCAPE"] = new(state => {
            var s = state.Stack;
            if (s.Count < 3) {
                return Errors.Underflow(3);
            }

            var target = s.Pop();
            if (!TryPopRegion(state, out var source, out var length)) {
                return Errors.Range();
            }

            var escaped = new List<long>(length);
            foreach (var code in state.Memory.Span(source, length)) {
                escaped.Add(code);
                if (code == '%') {
                    escaped.Add(code);
                }
            }

            if (!state.Memory.Contains(target, escaped.Count)) {
                return Errors.Range();
            }

            escaped.CopyTo(state.Memory.Span(target, escaped.Count));
            s.Push(target, escaped.Count);
            return Result.Ok;
        }),

        // Extended characters
        ["XC-SIZE"] = Require((s, _) => s.Push(1)),
        ["X-SIZE"] = Require((s, length, _) => s.Push(length > 0 ? 1 : 0)),
        ["XC-WIDTH"] = Require((s, _) => s.Push(1)),
        ["X-WIDTH"] = Require((s, length, _) => s.Push(length)),
        ["XCHAR+"] = Operator(a => a + 1),
        ["XCHAR-"] = Operator(a => a - 1),
        ["+X/STRING"] = Require((s, length, address) => s.Push(address + 1, length - 1)),
        ["X\\STRING-"] = Require((s, length, address) => s.Push(address, length - 1)),
        ["-TRAILING-GARBAGE"] = Require((s, length, address) => s.Push(address, length)),
        ["XC@+"] = Address((state, address) => state.Stack.Push(address + 1, state.Memory[address])),
        ["XC!+"] = Address((state, address, code) => {
            state.Memory[address] = code;
            state.Stack.Push(address + 1);
        }),

        ["XC!+?"] = new(state => {
            var s = state.Stack;
            if (s.Count < 3) {
                return Errors.Underflow(3);
            }

            var length = s.Pop();
            var address = s.Pop();
            var code = s.Pop();
            if (length < 1) {
                s.Push(address, length, Flag(false));
                return Result.Ok;
            }

            if (!state.Memory.Contains(address)) {
                return Errors.Address();
            }

            state.Memory[address] = code;
            s.Push(address + 1, length - 1, Flag(true));
            return Result.Ok;
        }),

        ["XC,"] = Take((state, code) => state.Memory.Add(code)),
        ["XEMIT"] = Alias("EMIT"),
        ["XKEY"] = Alias("KEY"),
        ["XKEY?"] = Alias("KEY?"),
        ["XHOLD"] = Take(Hold),
        ["EKEY>XCHAR"] = Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) == 0))),
    };

    private static Word Alias(string name) =>
        new(state => Dictionary[name].Action(state));
}
