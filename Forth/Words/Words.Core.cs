using System.Text;

namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> CoreWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Stack
        ["DROP"] = Require((s, _) => { }),
        ["DUP"] = Require((s, d) => s.Push(d, d)),
        ["?DUP"] = Require((s, d) => {
            s.Push(d);

            if (d != 0) {
                s.Push(d);
            }
        }),
        ["SWAP"] = Require((s, b, a) => s.Push(b, a)),
        ["OVER"] = Require((s, b, a) => s.Push(a, b, a)),
        ["ROT"] = Require((s, c, b, a) => s.Push(b, c, a)),
        ["-ROT"] = Require((s, c, b, a) => s.Push(c, a, b)),
        ["NIP"] = Require((s, b, _) => s.Push(b)),
        ["TUCK"] = Require((s, b, a) => s.Push(b, a, b)),
        ["2DROP"] = Require((s, _, _) => { }),
        ["2DUP"] = Require((s, b, a) => s.Push(a, b, a, b)),
        ["2SWAP"] = Require((s, d, c, b, a) => s.Push(c, d, a, b)),
        ["2OVER"] = Require((s, d, c, b, a) => s.Push(a, b, c, d, a, b)),

        ["PICK"] = Require((s, n) => {
            if (n < 0) {
                return Errors.Argument("Requires a non-negative integer.");
            }

            if (n >= s.Count) {
                return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
            }

            s.Push(s.PeekAt((int)n));

            return Result.Ok;
        }),

        ["ROLL"] = Require((s, n) => {
            if (n < 0) {
                return Errors.Argument("Requires a non-negative integer.");
            }

            if (n >= s.Count) {
                return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
            }

            var depth = (int)n;
            Span<long> above = depth <= 64 ? stackalloc long[depth] : new long[depth];

            for (var i = 0; i < depth; i++) {
                above[i] = s.Pop();
            }

            var target = s.Pop();

            for (var i = depth - 1; i >= 0; i--) {
                s.Push(above[i]);
            }

            s.Push(target);

            return Result.Ok;
        }),

        ["DEPTH"] = Do(s => s.Push(s.Count)),

        ["CLEAR"] = Do(s => s.Clear()),

        // Return stack
        [">R"] = Take((state, value) => state.ReturnStack.Push(value)),
        ["R>"] = FromReturnStack(1, (returns, s) => s.Push(returns.Pop())),
        ["R@"] = FromReturnStack(1, (returns, s) => s.Push(returns.Peek())),

        ["2>R"] = new(state => {
            var stateStack = state.Stack;
            if (stateStack.Count < 2) {
                return Errors.Underflow(2);
            }

            var second = stateStack.Pop();

            state.ReturnStack.Push(stateStack.Pop(), second);

            return Result.Ok;
        }),

        ["2R>"] = FromReturnStack(2, (returns, s) => {
            var second = returns.Pop();
            s.Push(returns.Pop(), second);
        }),

        ["2R@"] = FromReturnStack(2, (returns, s) => {
            var second = returns.Pop();
            var first = returns.Peek();

            returns.Push(second);
            s.Push(first, second);
        }),

        // Output
        ["."] = Take((state, value) => PrintNumber(state, value, unsigned: false)),

        [".S"] = new(state => {
            if (!TryGetRadix(state, out var radix)) {
                return Errors.Radix();
            }

            state.Output.WriteLine($"<{state.Stack.Count}> {string.Join(" ", state.Stack.Reverse().Select(value => Number.Format(value, radix)))}");

            return Result.Ok;
        }),

        ["CR"] = Write(state => state.Output.WriteLine()),
        ["SPACE"] = Write(state => state.Output.Write(" ")),

        ["SPACES"] = Take((state, n) => {
            for (var i = 0L; i < n; i++) {
                state.Output.Write(" ");
            }
        }),

        ["EMIT"] = Take((state, c) => {
            if (!IsCharacter(c)) {
                return Errors.Argument("Requires a valid character code.");
            }

            Span<char> buffer = stackalloc char[2];

            state.Output.Write(buffer[..new Rune((int)c).EncodeToUtf16(buffer)]);

            return Result.Ok;
        }),

        [".\""] = Immediate(state => {
            var text = state.Tokens.ReadUntil('"', out _).ToString();

            if (state.IsCompiling) {
                state.Compile(state => {
                    state.Output.Write(text);
                    return Result.Ok;
                });
            }
            else {
                state.Output.Write(text);
            }
        }),

        [".("] = Immediate(state => state.Output.Write(state.Tokens.ReadUntil(')', out _))),

        ["TYPE"] = Region((state, address, length) => {
            var text = new StringBuilder(length);
            Span<char> buffer = stackalloc char[2];

            foreach (var code in state.Memory.Span(address, length)) {
                if (!IsCharacter(code)) {
                    return Errors.Argument("Requires valid character codes.");
                }

                text.Append(buffer[..new Rune((int)code).EncodeToUtf16(buffer)]);
            }

            state.Output.Write(text.ToString());

            return Result.Ok;
        }),

        // Characters
        ["BL"] = Constant(' '),
        ["CHAR"] = new(state => ReadCharacter(state, out var character) is Error error ? error : Literal(character)(state)),
        ["[CHAR]"] = Compiling(state => {
            if (ReadCharacter(state, out var character) is Error error) {
                return error;
            }

            state.Compile(Literal(character));

            return Result.Ok;
        }),

        // Strings
        ["S\""] = Immediate(state => StringLiteral(state, state.Tokens.ReadUntil('"', out _))),

        ["S\\\""] = Immediate(state => {
            var raw = state.Tokens.ReadUntil('"', '\\', out _);
            var text = new StringBuilder(raw.Length);

            for (var i = 0; i < raw.Length; i++) {
                if (raw[i] != '\\') {
                    text.Append(raw[i]);
                    continue;
                }

                if (++i == raw.Length) {
                    return new Error(Errors.InvalidEscape, "Incomplete escape.");
                }

                if (raw[i] == 'x') {
                    if (i + 2 >= raw.Length || !byte.TryParse(raw.Slice(i + 1, 2), System.Globalization.NumberStyles.AllowHexSpecifier, null, out var code)) {
                        return new Error(Errors.InvalidEscape, "\\x requires two hex digits.");
                    }

                    text.Append((char)code);

                    i += 2;

                    continue;
                }

                var escaped = raw[i] switch {
                    'a' => "\a",
                    'b' => "\b",
                    'e' => "\u001b",
                    'f' => "\f",
                    'l' or 'n' => "\n",
                    'm' => "\r\n",
                    'q' or '"' => "\"",
                    'r' => "\r",
                    't' => "\t",
                    'v' => "\v",
                    'z' => "\0",
                    '\\' => "\\",
                    _ => null,
                };

                if (escaped is null) {
                    return new Error(Errors.InvalidEscape, $"Unknown escape \\{raw[i]}.");
                }

                text.Append(escaped);
            }

            return StringLiteral(state, text.ToString());
        }),

        ["C\""] = Immediate(state => {
            var address = state.Memory.Here;

            state.Memory.Add(0);
            state.Memory[address] = Append(state, state.Tokens.ReadUntil('"', out _));

            return Perform(state, Literal(address));
        }),

        ["COUNT"] = Address((state, address) => state.Stack.Push(address + 1, state.Memory[address])),

        // Parsing
        ["PARSE"] = Delimited((state, delimiter) => {
            state.Tokens.ReadUntil(delimiter, out _);
            state.Stack.Push(state.SourceAddress() + state.Tokens.RuneStart, state.Tokens.RuneLength);

            return Result.Ok;
        }),

        ["PARSE-NAME"] = new(state => {
            state.Tokens.Next();
            state.Stack.Push(state.SourceAddress() + state.Tokens.RuneStart, state.Tokens.RuneLength);

            return Result.Ok;
        }),

        ["WORD"] = Delimited((state, delimiter) => {
            var text = delimiter == ' ' ? state.Tokens.Next() : state.Tokens.Next(delimiter);

            if (!TryPlace(state, State.ParseBuffer + 1, State.BufferSize - 1, text, out var length)) {
                return new Error(Errors.ParsedOverflow, "Parsed text is too long.");
            }

            state.Memory[State.ParseBuffer] = length;

            if (length < State.BufferSize - 1) {
                state.Memory[State.ParseBuffer + length + 1] = ' ';
            }

            state.Stack.Push(State.ParseBuffer);

            return Result.Ok;
        }),

        [">NUMBER"] = new(state => {
            var stateStack = state.Stack;
            if (stateStack.Count < 4) {
                return Errors.Underflow(4);
            }

            var valid = TryPopRegion(state, out var address, out var length);
            var high = stateStack.Pop();
            var low = stateStack.Pop();

            if (!valid) {
                return Errors.Range();
            }

            if (!TryGetRadix(state, out var radix)) {
                return Errors.Radix();
            }

            var value = DoubleCell(low, high);
            var converted = 0;

            while (converted < length && Number.TryGetDigit(state.Memory[address + converted], radix, out var digit)) {
                value = value * (uint)radix + (uint)digit;
                converted++;
            }

            PushDoubleCell(stateStack, value);
            stateStack.Push(address + converted, length - converted);

            return Result.Ok;
        }),

        // Number formatting
        ["BASE"] = Constant(State.Base),

        ["DECIMAL"] = new(state => {
            state.Memory[State.Base] = 10;
            return Result.Ok;
        }),

        ["HEX"] = new(state => {
            state.Memory[State.Base] = 16;
            return Result.Ok;
        }),

        ["U."] = Take((state, value) => PrintNumber(state, value, unsigned: true)),
        [".R"] = Aligned(unsigned: false),
        ["U.R"] = Aligned(unsigned: true),

        ["<#"] = new(state => {
            state.Hold = State.HoldEnd;
            return Result.Ok;
        }),

        ["#"] = Converting(all: false),
        ["#S"] = Converting(all: true),
        ["HOLD"] = Take(Hold),

        ["HOLDS"] = Region((state, address, length) => {
            for (var i = length - 1; i >= 0; i--) {
                if (Hold(state, state.Memory[address + i]) is Error error) {
                    return error;
                }
            }

            return Result.Ok;
        }),

        ["SIGN"] = Take((state, n) => n < 0 ? Hold(state, '-') : Result.Ok),

        ["#>"] = new(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            state.Stack.Pop();
            state.Stack.Pop();
            state.Stack.Push(state.Hold, State.HoldEnd - state.Hold);

            return Result.Ok;
        }),

        // Input
        ["KEY"] = new(state => state.Input.ReadKey() is int key ? Literal(key)(state) : new Error(Errors.EndOfFile, "End of input.")),

        ["ACCEPT"] = Region((state, address, capacity) => {
            if (state.Input.ReadLine() is not string line) {
                return new Error(Errors.EndOfFile, "End of input.");
            }

            TryPlace(state, address, capacity, line, out var count);
            state.Stack.Push(count);

            return Result.Ok;
        }),

        // Constants
        ["TRUE"] = Constant(Flag(true)),
        ["FALSE"] = Constant(Flag(false)),

        // Arithmetic
        ["+"] = Operator((a, b) => a + b),
        ["-"] = Operator((a, b) => a - b),
        ["*"] = Operator((a, b) => a * b),
        ["/"] = Dividing(Quotient),
        ["MOD"] = Dividing(Remainder),

        ["1+"] = Operator(a => a + 1),
        ["1-"] = Operator(a => a - 1),
        ["2*"] = Operator(a => a << 1),
        ["2/"] = Operator(a => a >> 1),
        ["NEGATE"] = Operator(a => -a),
        ["ABS"] = Operator(a => a < 0 ? -a : a),
        ["MIN"] = Operator(Math.Min),
        ["MAX"] = Operator(Math.Max),

        ["/MOD"] = Require((s, b, a) => {
            if (b == 0) {
                return DivisionByZero();
            }

            s.Push(Remainder(a, b), Quotient(a, b));

            return Result.Ok;
        }),

        ["*/"] = Require((s, c, b, a) => {
            if (c == 0) {
                return DivisionByZero();
            }

            s.Push((long)((Int128)a * b / c));

            return Result.Ok;
        }),

        ["*/MOD"] = Require((s, c, b, a) => {
            if (c == 0) {
                return DivisionByZero();
            }

            var product = (Int128)a * b;

            s.Push((long)(product % c), (long)(product / c));

            return Result.Ok;
        }),

        // Comparison
        ["="] = Predicate((a, b) => a == b),
        ["<>"] = Predicate((a, b) => a != b),
        ["<"] = Predicate((a, b) => a < b),
        [">"] = Predicate((a, b) => a > b),
        ["<="] = Predicate((a, b) => a <= b),
        [">="] = Predicate((a, b) => a >= b),
        ["U<"] = Predicate((a, b) => (ulong)a < (ulong)b),
        ["U>"] = Predicate((a, b) => (ulong)a > (ulong)b),
        ["0="] = Predicate(a => a == 0),
        ["0<>"] = Predicate(a => a != 0),
        ["0<"] = Predicate(a => a < 0),
        ["0>"] = Predicate(a => a > 0),

        // Logic
        ["NOT"] = Predicate(a => a == 0),
        ["AND"] = Operator((a, b) => a & b),
        ["OR"] = Operator((a, b) => a | b),
        ["XOR"] = Operator((a, b) => a ^ b),
        ["INVERT"] = Operator(a => ~a),
        ["LSHIFT"] = Shift((a, n) => a << n),
        ["RSHIFT"] = Shift((a, n) => (long)((ulong)a >> n)),

        // Utilities
        ["CLAMP"] = Require((s, max, min, x) => {
            if (min > max) {
                return Errors.Argument("Requires min <= max.");
            }

            s.Push(Math.Clamp(x, min, max));

            return Result.Ok;
        }),

        ["WITHIN"] = Require((s, high, low, x) => s.Push(Flag((ulong)(x - low) < (ulong)(high - low)))),

        // Memory
        ["@"] = Address((state, address) => state.Stack.Push(state.Memory[address])),
        ["!"] = Address((state, address, value) => state.Memory[address] = value),
        ["+!"] = Address((state, address, value) => state.Memory[address] += value),
        ["C@"] = Address((state, address) => state.Stack.Push(state.Memory[address])),
        ["C!"] = Address((state, address, value) => state.Memory[address] = value),

        ["2@"] = Cells(2, (state, address) => {
            state.Stack.Push(state.Memory[address + 1], state.Memory[address]);
            return Result.Ok;
        }),

        ["2!"] = Cells(2, (state, address) => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(3);
            }

            state.Memory[address] = state.Stack.Pop();
            state.Memory[address + 1] = state.Stack.Pop();

            return Result.Ok;
        }),

        ["HERE"] = new(state => {
            state.Stack.Push(state.Memory.Here);
            return Result.Ok;
        }),

        ["UNUSED"] = new(state => {
            state.Stack.Push(Memory.Limit - state.Memory.Here);
            return Result.Ok;
        }),

        ["ALLOT"] = Take((state, n) =>
            state.Memory.TryAllot(n)
            ? Result.Ok
            : n < 0
                ? Errors.Argument("Cannot release more memory than was allotted.")
                : new Error(Errors.DictionaryOverflow, "Not enough memory.")),

        [","] = Take((state, value) => state.Memory.Add(value)),
        ["C,"] = Take((state, value) => state.Memory.Add(value)),

        ["CELLS"] = Operator(a => a),
        ["CELL+"] = Operator(a => a + 1),
        ["CHARS"] = Operator(a => a),
        ["CHAR+"] = Operator(a => a + 1),
        ["ALIGN"] = new(_ => Result.Ok),
        ["ALIGNED"] = Operator(a => a),

        ["MOVE"] = Copying((memory, source, target, length) => memory.Span(source, length).CopyTo(memory.Span(target, length))),

        ["CMOVE"] = Copying((memory, source, target, length) => {
            for (var i = 0; i < length; i++) {
                memory[target + i] = memory[source + i];
            }
        }),

        ["CMOVE>"] = Copying((memory, source, target, length) => {
            for (var i = length - 1; i >= 0; i--) {
                memory[target + i] = memory[source + i];
            }
        }),

        ["FILL"] = new(state => {
            if (state.Stack.Count < 3) {
                return Errors.Underflow(3);
            }

            var value = state.Stack.Pop();

            if (!TryPopRegion(state, out var address, out var length)) {
                return Errors.Range();
            }

            state.Memory.Span(address, length).Fill(value);

            return Result.Ok;
        }),

        ["ERASE"] = Region((state, address, length) => state.Memory.Span(address, length).Fill(0)),
        ["BLANK"] = Region((state, address, length) => state.Memory.Span(address, length).Fill(' ')),
        ["PAD"] = Constant(State.Pad),
    };

    private static Word FromReturnStack(int count, Action<Stack<long>, Stack<long>> take) => new(state => {
        if (state.ReturnStack.Count < count) {
            return Errors.ReturnUnderflow(count);
        }

        take(state.ReturnStack, state.Stack);

        return Result.Ok;
    });

    private static Word Copying(Action<Memory, long, long, int> copy) => new(state => {
        var stateStack = state.Stack;

        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var length = stateStack.Pop();
        var target = stateStack.Pop();
        var source = stateStack.Pop();

        if (!state.Memory.Contains(source, length) || !state.Memory.Contains(target, length)) {
            return Errors.Range();
        }

        copy(state.Memory, source, target, (int)length);

        return Result.Ok;
    });

    private static Word Aligned(bool unsigned) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var width = stateStack.Pop();
        var value = stateStack.Pop();

        return PrintNumber(state, value, unsigned, width);
    });

    private static Word Converting(bool all) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 2) {
            return Errors.Underflow(2);
        }

        var high = stateStack.Pop();
        var low = stateStack.Pop();

        if (!TryGetRadix(state, out var radix)) {
            return Errors.Radix();
        }

        var value = DoubleCell(low, high);

        do {
            if (Hold(state, Number.Digit((int)(value % (uint)radix))) is Error error) {
                return error;
            }

            value /= (uint)radix;
        } while (all && value != 0);

        PushDoubleCell(stateStack, value);

        return Result.Ok;
    });

    private static Result PrintNumber(State state, long value, bool unsigned, long? width = null) {
        if (!TryGetRadix(state, out var radix)) {
            return Errors.Radix();
        }

        return PrintText(state, unsigned ? Number.Format((ulong)value, radix) : Number.Format(value, radix), width);
    }

    private static Result PrintText(State state, string text, long? width) {
        if (width is null) {
            state.Output.Write($"{text} ");
            return Result.Ok;
        }

        for (var i = (long)text.Length; i < width; i++) {
            state.Output.Write(" ");
        }

        state.Output.Write(text);

        return Result.Ok;
    }

    private static Result Hold(State state, long character) {
        if (!IsCharacter(character)) {
            return Errors.Argument("Requires a valid character code.");
        }

        if (state.Hold == State.HoldBuffer) {
            return new Error(Errors.PicturedOverflow, "Pictured output is too long.");
        }

        state.Memory[--state.Hold] = character;

        return Result.Ok;
    }

    private static Result StringLiteral(State state, ReadOnlySpan<char> text) {
        if (!state.IsCompiling) {
            var address = state.Transient(text, out var count);
            state.Stack.Push(address, count);
            return Result.Ok;
        }

        var start = state.Memory.Here;
        var length = Append(state, text);

        state.Compile(Literal(start, length));

        return Result.Ok;
    }

    private static Result ReadCharacter(State state, out long character) {
        character = 0;

        var token = state.Tokens.Next();
        if (token.IsEmpty) {
            return new Error(Errors.EmptyName, "Requires a character.");
        }

        Rune.DecodeFromUtf16(token, out var rune, out _);

        character = rune.Value;

        return Result.Ok;
    }
}
