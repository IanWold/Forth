using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Forth;

public static class Words {
    public static readonly FrozenDictionary<string, Word> Dictionary = new Dictionary<string, Word>(StringComparer.OrdinalIgnoreCase) {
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
            if (!IsInteger(n) || n < 0) {
                return new Error("Requires a non-negative integer.");
            }

            if (n >= s.Count) {
                return new Error("Not enough values on the stack.");
            }

            s.Push(s.PeekAt((int)n));
            return Result.Ok;
        }),

        ["ROLL"] = Require((s, d) => {
            var depth = (int)d;

            if (!IsInteger(depth) || depth < 0) {
                return new Error("Requires a non-negative integer.");
            }

            if (depth >= s.Count) {
                return new Error("Not enough values on the stack.");
            }

            Span<double> above = depth <= 64 ? stackalloc double[depth] : new double[depth];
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
        ["R>"] = FromReturnStack(returns => returns.Pop()),
        ["R@"] = FromReturnStack(returns => returns.Peek()),

        // Output
        ["."] = Write((state, value) => PrintNumber(state, value, unsigned: false)),

        [".S"] = new(state => {
            if (!TryGetRadix(state, out var radix)) {
                return new Error("Invalid BASE.");
            }

            state.Output.WriteLine($"<{state.Stack.Count}> {string.Join(" ", state.Stack.Reverse().Select(value => Number.Format(value, radix)))}");
            return Result.Ok;
        }),

        ["CR"] = Write(state => state.Output.WriteLine()),
        ["SPACE"] = Write(state => state.Output.Write(" ")),

        ["SPACES"] = Write((state, n) => {
            if (!IsInteger(n)) {
                return new Error("Requires an integer.");
            }

            for (var i = 0.0; i < n; i++) {
                state.Output.Write(" ");
            }

            return Result.Ok;
        }),

        ["EMIT"] = Write((state, c) => {
            if (!IsCharacter(c)) {
                return new Error("Requires a valid character code.");
            }

            Span<char> buffer = stackalloc char[2];
            state.Output.Write(buffer[..new Rune((int)c).EncodeToUtf16(buffer)]);
            return Result.Ok;
        }),

        [".\""] = Immediate(state => {
            var text = state.Tokens.ReadUntil('"', out _);

            if (state.IsCompiling) {
                state.Compile(Print(text.ToString()));
            }
            else {
                state.Output.Write(text);
            }
        }),

        [".("] = Immediate(state => state.Output.Write(state.Tokens.ReadUntil(')', out _))),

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

        ["S\\\""] = Immediate(state =>
            Unescape(state.Tokens.ReadUntil('"', '\\', out _), out var text) is Error error ? error : StringLiteral(state, text)),

        ["C\""] = Immediate(state => {
            var address = state.Memory.Count;
            state.Memory.Add(0);
            state.Memory[address] = Append(state, state.Tokens.ReadUntil('"', out _));
            return Perform(state, Literal(address));
        }),

        ["TYPE"] = Region((state, address, length) => {
            var text = new StringBuilder(length);
            Span<char> buffer = stackalloc char[2];

            foreach (var code in CollectionsMarshal.AsSpan(state.Memory).Slice(address, length)) {
                if (!IsCharacter(code)) {
                    return new Error("Requires valid character codes.");
                }

                text.Append(buffer[..new Rune((int)code).EncodeToUtf16(buffer)]);
            }

            state.Output.Write(text.ToString());
            return Result.Ok;
        }),

        ["COUNT"] = Address((state, address) => state.Stack.Push(address + 1, state.Memory[address])),

        ["COMPARE"] = Regions((state, first, firstLength, second, secondLength) => {
            var memory = CollectionsMarshal.AsSpan(state.Memory);
            state.Stack.Push(Math.Sign(memory.Slice(first, firstLength).SequenceCompareTo(memory.Slice(second, secondLength))));
            return Result.Ok;
        }),

        ["SEARCH"] = Regions((state, text, textLength, pattern, patternLength) => {
            var memory = CollectionsMarshal.AsSpan(state.Memory);
            var index = memory.Slice(text, textLength).IndexOf(memory.Slice(pattern, patternLength));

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

        // Parsing
        ["PARSE"] = Delimited((state, delimiter) => {
            if (!TryPlace(state, State.ParseBuffer, State.BufferSize, state.Tokens.ReadUntil(delimiter, out _), out var length)) {
                return new Error("Parsed text is too long.");
            }

            state.Stack.Push(State.ParseBuffer, length);
            return Result.Ok;
        }),

        ["WORD"] = Delimited((state, delimiter) => {
            var text = delimiter == ' ' ? state.Tokens.Next() : state.Tokens.Next(delimiter);
            if (!TryPlace(state, State.ParseBuffer + 1, State.BufferSize - 1, text, out var length)) {
                return new Error("Parsed text is too long.");
            }

            state.Memory[State.ParseBuffer] = length;
            state.Stack.Push(State.ParseBuffer);
            return Result.Ok;
        }),

        [">NUMBER"] = new(state => {
            var s = state.Stack;
            if (s.Count < 4) {
                return new Error("Requires 4 values on the stack.");
            }

            var valid = TryPopRegion(state, out var address, out var length);
            var high = s.Pop();
            var low = s.Pop();

            if (!valid) {
                return new Error("Invalid address range.");
            }

            if (!TryGetRadix(state, out var radix)) {
                return new Error("Invalid BASE.");
            }

            if (!TryGetDoubleCell(low, high, out var value)) {
                return new Error("Requires a double-cell integer.");
            }

            var converted = 0;
            while (converted < length && Number.TryGetDigit(state.Memory[address + converted], radix, out var digit)) {
                value = value * (uint)radix + (uint)digit;
                converted++;
            }

            PushDoubleCell(s, value);
            s.Push(address + converted, length - converted);
            return Result.Ok;
        }),

        // Number formatting
        ["BASE"] = Constant(State.Base),
        ["DECIMAL"] = new(state => SetBase(state, 10)),
        ["HEX"] = new(state => SetBase(state, 16)),

        ["U."] = Write((state, value) => PrintNumber(state, value, unsigned: true)),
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
                return new Error("Requires 2 values on the stack.");
            }

            state.Stack.Pop();
            state.Stack.Pop();
            state.Stack.Push(state.Hold, State.HoldEnd - state.Hold);
            return Result.Ok;
        }),

        ["S>D"] = Require((s, n) => s.Push(n, n < 0 ? -1 : 0)),

        // Input
        ["KEY"] = new(state => state.Input.ReadKey() is int key ? Literal(key)(state) : new Error("End of input.")),

        ["ACCEPT"] = Region((state, address, capacity) => {
            if (state.Input.ReadLine() is not string line) {
                return new Error("End of input.");
            }

            TryPlace(state, address, capacity, line, out var count);
            state.Stack.Push(count);
            return Result.Ok;
        }),

        // Constants
        ["TRUE"] = Constant(Flag(true)),
        ["FALSE"] = Constant(Flag(false)),
        ["PI"] = Constant(Math.PI),
        ["E"] = Constant(Math.E),

        // Arithmetic
        ["+"] = Operator((a, b) => a + b),
        ["-"] = Operator((a, b) => a - b),
        ["*"] = Operator((a, b) => a * b),
        ["/"] = Operator((a, b) => a / b, (a, b) => b == 0, "Division by zero."),
        ["MOD"] = Operator((a, b) => a % b, (a, b) => b == 0, "Division by zero."),

        ["1+"] = Operator(a => a + 1),
        ["1-"] = Operator(a => a - 1),
        ["2*"] = Operator(a => a * 2),
        ["2/"] = Operator(a => a / 2),
        ["NEGATE"] = Operator(a => -a),
        ["ABS"] = Operator(Math.Abs),
        ["MIN"] = Operator(Math.Min),
        ["MAX"] = Operator(Math.Max),

        ["/MOD"] = Require((s, b, a) => {
            if (b == 0) {
                return new Error("Division by zero.");
            }

            s.Push(a % b, Math.Truncate(a / b));
            return Result.Ok;
        }),

        ["*/"] = Require((s, c, b, a) => {
            if (c == 0) {
                return new Error("Division by zero.");
            }

            s.Push(a * b / c);
            return Result.Ok;
        }),

        ["*/MOD"] = Require((s, c, b, a) => {
            if (c == 0) {
                return new Error("Division by zero.");
            }

            var product = a * b;
            s.Push(product % c, Math.Truncate(product / c));
            return Result.Ok;
        }),

        // Comparison
        ["="] = Predicate((a, b) => a == b),
        ["<>"] = Predicate((a, b) => a != b),
        ["<"] = Predicate((a, b) => a < b),
        [">"] = Predicate((a, b) => a > b),
        ["<="] = Predicate((a, b) => a <= b),
        [">="] = Predicate((a, b) => a >= b),
        ["0="] = Predicate(a => a == 0),
        ["0<>"] = Predicate(a => a != 0),
        ["0<"] = Predicate(a => a < 0),
        ["0>"] = Predicate(a => a > 0),

        // Logic
        ["NOT"] = Predicate(a => a == 0),
        ["AND"] = Bitwise((a, b) => a & b),
        ["OR"] = Bitwise((a, b) => a | b),
        ["XOR"] = Bitwise((a, b) => a ^ b),
        ["INVERT"] = Operator(a => ~(long)a, a => !IsInteger(a), "Requires an integer."),
        ["LSHIFT"] = Shift((a, n) => a << n),
        ["RSHIFT"] = Shift((a, n) => (long)((ulong)a >> n)),

        // Math
        ["SQRT"] = Operator(Math.Sqrt, a => a < 0, "Requires a non-negative value."),
        ["POW"] = Operator(Math.Pow),
        ["HYPOT"] = Operator(double.Hypot),
        ["SIN"] = Operator(Math.Sin),
        ["COS"] = Operator(Math.Cos),
        ["TAN"] = Operator(Math.Tan),
        ["ASIN"] = Operator(Math.Asin, a => a < -1 || a > 1, "Requires a value in [-1, 1]."),
        ["ACOS"] = Operator(Math.Acos, a => a < -1 || a > 1, "Requires a value in [-1, 1]."),
        ["ATAN"] = Operator(Math.Atan),
        ["ATAN2"] = Operator(Math.Atan2),
        ["SINH"] = Operator(Math.Sinh),
        ["COSH"] = Operator(Math.Cosh),
        ["TANH"] = Operator(Math.Tanh),
        ["FLOOR"] = Operator(Math.Floor),
        ["CEIL"] = Operator(Math.Ceiling),
        ["ROUND"] = Operator(Math.Round),
        ["TRUNC"] = Operator(Math.Truncate),
        ["SIGNUM"] = Operator(a => double.IsNaN(a) ? double.NaN : Math.Sign(a)),
        ["EXP"] = Operator(Math.Exp),
        ["LN"] = Operator(Math.Log, a => a <= 0, "Requires a positive value."),
        ["LOG"] = Operator(Math.Log10, a => a <= 0, "Requires a positive value."),

        // Utilities
        ["CLAMP"] = Require((s, max, min, x) => {
            if (min > max) {
                return new Error("Requires min <= max.");
            }

            s.Push(Math.Clamp(x, min, max));
            return Result.Ok;
        }),

        ["WITHIN"] = Require((s, high, low, x) => s.Push(Flag(x >= low && x < high))),

        // Memory
        ["@"] = Address((state, address) => state.Stack.Push(state.Memory[address])),
        ["!"] = Address((state, address, value) => state.Memory[address] = value),
        ["+!"] = Address((state, address, value) => state.Memory[address] += value),
        ["?"] = Address((state, address) => PrintNumber(state, state.Memory[address], unsigned: false)),
        ["C@"] = Address((state, address) => state.Stack.Push(state.Memory[address])),

        ["C!"] = Address((state, address, value) => {
            if (!IsCharacter(value)) {
                return new Error("Requires a valid character code.");
            }

            state.Memory[address] = value;
            return Result.Ok;
        }),

        ["HERE"] = new(state => Literal(state.Memory.Count)(state)),

        ["ALLOT"] = Take((state, n) => {
            if (!double.IsInteger(n) || n < 0) {
                return new Error("Requires a non-negative integer.");
            }

            if (state.Memory.Count + n > MemoryLimit) {
                return new Error("Not enough memory.");
            }

            state.Memory.AddRange(new double[(int)n]);
            return Result.Ok;
        }),

        [","] = Take((state, value) => state.Memory.Add(value)),

        ["C,"] = Take((state, value) => {
            if (!IsCharacter(value)) {
                return new Error("Requires a valid character code.");
            }

            state.Memory.Add(value);
            return Result.Ok;
        }),

        ["CELLS"] = Operator(a => a),
        ["CELL+"] = Operator(a => a + 1),
        ["CHARS"] = Operator(a => a),
        ["CHAR+"] = Operator(a => a + 1),

        ["MOVE"] = Copying((memory, source, target, length) => memory.Slice(source, length).CopyTo(memory.Slice(target, length))),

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

        ["FILL"] = Region((state, address, length, character) => {
            if (!IsCharacter(character)) {
                return new Error("Requires a valid character code.");
            }

            CollectionsMarshal.AsSpan(state.Memory).Slice(address, length).Fill(character);
            return Result.Ok;
        }),

        ["ERASE"] = Region((state, address, length) => CollectionsMarshal.AsSpan(state.Memory).Slice(address, length).Fill(0)),
        ["BLANK"] = Region((state, address, length) => CollectionsMarshal.AsSpan(state.Memory).Slice(address, length).Fill(' ')),
        ["PAD"] = Constant(State.Pad),

        // Definitions
        [":"] = Starting(state => {
            if (ReadName(state, out var name) is Error error) {
                return error;
            }

            state.Blocks.Push(new Definition(name));
            return Result.Ok;
        }),

        [":NONAME"] = Starting(state => {
            state.Blocks.Push(new Nameless());
            return Result.Ok;
        }),

        [";"] = Compiling(state => {
            state.TryClose("DOES>", out _);

            if (state.Blocks.Peek() is not Definition definition) {
                return new Error($"Unclosed {state.Blocks.Peek().Opener}.");
            }

            state.Blocks.Pop();
            var word = new Word(Subroutine(definition.Code)) { Name = definition.Name };

            if (definition is Nameless) {
                state.Stack.Push(state.ExecutionToken(word));
            }
            else {
                state.Define(definition.Name, word);
            }

            return Result.Ok;
        }),

        ["VARIABLE"] = Defining((state, name) => {
            state.Define(name, new Created(state.Memory.Count));
            state.Memory.Add(0);
        }),

        ["CONSTANT"] = Defining((state, name) => {
            if (state.Stack.Count < 1) {
                return new Error("Requires 1 value on the stack.");
            }

            state.Define(name, Constant(state.Stack.Pop()));
            return Result.Ok;
        }),

        ["VALUE"] = Defining((state, name) => {
            if (state.Stack.Count < 1) {
                return new Error("Requires 1 value on the stack.");
            }

            state.Define(name, new Value(state.Memory.Count));
            state.Memory.Add(state.Stack.Pop());
            return Result.Ok;
        }),

        ["TO"] = Accessing<Value>("VALUE", Store),

        ["DEFER"] = Defining((state, name) => {
            state.Define(name, new Deferred(state.Memory.Count));
            state.Memory.Add(0);
        }),

        ["IS"] = Accessing<Deferred>("DEFER", Store),
        ["ACTION-OF"] = Accessing<Deferred>("DEFER", Fetch),

        ["CREATE"] = Defining((state, name) => state.Define(name, new Created(state.Memory.Count))),

        ["DOES>"] = Compiling(state => {
            if (state.Blocks.Peek() is not Definition) {
                return new Error($"Unclosed {state.Blocks.Peek().Opener}.");
            }

            var behavior = new Block("DOES>");
            state.Compile(Does(behavior.Code));
            state.Blocks.Push(behavior);
            return Result.Ok;
        }),

        // Execution tokens
        ["'"] = new(state => Find(state, word => Literal(state.ExecutionToken(word))(state))),

        ["[']"] = Compiling(state => Find(state, word => {
            state.Compile(Literal(state.ExecutionToken(word)));
            return Result.Ok;
        })),

        ["EXECUTE"] = Resolving((state, word) => word.Call(state)),
        ["COMPILE,"] = Resolving(CompileCall),
        [">BODY"] = Resolving((state, word) => word is Data data ? Literal(data.Address)(state) : new Error("Requires a word made with CREATE.")),

        // Compilation
        ["IMMEDIATE"] = new(state => {
            if (state.Latest is not { } latest) {
                return new Error("Requires a definition.");
            }

            state.Define(latest.Name, latest with { Immediate = true });
            return Result.Ok;
        }),

        ["["] = Opening("["),
        ["]"] = Immediate(state => state.IsDefining && state.TryClose("[", out _) ? Result.Ok : new Error("] without [.")),

        ["LITERAL"] = Compiling(state => {
            if (state.Stack.Count < 1) {
                return new Error("Requires 1 value on the stack.");
            }

            state.Compile(Literal(state.Stack.Pop()));
            return Result.Ok;
        }),

        ["POSTPONE"] = Compiling(state => Find(state, word => {
            state.Compile(word.Immediate ? word.Call : s => CompileCall(s, word));
            return Result.Ok;
        })),

        // Control flow
        ["IF"] = Opening("IF"),
        ["ELSE"] = Opening("ELSE", "IF"),

        ["THEN"] = Compiling(state => {
            if (state.TryClose("ELSE", out var otherwise)) {
                state.Compile(If(state.Blocks.Pop().Code, otherwise.Code));
                return Result.Ok;
            }

            if (state.TryClose("IF", out var then)) {
                state.Compile(If(then.Code, []));
                return Result.Ok;
            }

            return new Error("THEN without IF.");
        }),

        ["BEGIN"] = Opening("BEGIN"),
        ["UNTIL"] = Closing("UNTIL", "BEGIN", (_, body) => state => {
            do {
                var result = Run(body, state);
                if (result is not Ok) {
                    return result;
                }

                if (state.Stack.Count < 1) {
                    return new Error("UNTIL: Requires 1 value on the stack.");
                }
            } while (state.Stack.Pop() == 0);

            return Result.Ok;
        }),
        ["AGAIN"] = Closing("AGAIN", "BEGIN", (_, body) => state => {
            while (true) {
                var result = Run(body, state);
                if (result is not Ok) {
                    return result;
                }
            }
        }),
        ["WHILE"] = Opening("WHILE", "BEGIN"),
        ["REPEAT"] = Closing("REPEAT", "WHILE", (initialState, body) => {
            var condition = initialState.Blocks.Pop().Code;

            return state => {
                while (true) {
                    var tested = Run(condition, state);
                    if (tested is not Ok) {
                        return tested;
                    }

                    if (state.Stack.Count < 1) {
                        return new Error("WHILE: Requires 1 value on the stack.");
                    }

                    if (state.Stack.Pop() == 0) {
                        return Result.Ok;
                    }

                    var result = Run(body, state);
                    if (result is not Ok) {
                        return result;
                    }
                }
            };
        }),

        ["DO"] = Opening("DO"),
        ["?DO"] = Opening("?DO"),
        ["LOOP"] = Looping("LOOP", stepped: false),
        ["+LOOP"] = Looping("+LOOP", stepped: true),
        ["LEAVE"] = InLoop(1, _ => Result.Leave),
        ["UNLOOP"] = InLoop(1, _ => Result.Ok),
        ["I"] = LoopIndex(1),
        ["J"] = LoopIndex(2),

        ["CASE"] = Opening("CASE"),
        ["OF"] = Opening("OF", "CASE", "ENDOF"),
        ["ENDOF"] = Opening("ENDOF", "OF"),
        ["ENDCASE"] = Compiling(state => {
            if (!state.TryClose("ENDOF", out var otherwise) && !state.TryClose("CASE", out otherwise)) {
                return new Error("ENDCASE without CASE.");
            }

            var clauses = new Stack<(List<Instruction> Key, List<Instruction> Body)>();
            for (var block = otherwise; block.Opener != "CASE";) {
                var body = state.Blocks.Pop().Code;
                block = state.Blocks.Pop();
                clauses.Push((block.Code, body));
            }

            state.Compile(Case([.. clauses], otherwise.Code));
            return Result.Ok;
        }),

        ["RECURSE"] = Compiling(state => {
            var definition = state.Blocks.OfType<Definition>().Single();
            state.Compile(Subroutine(definition.Code));
        }),

        ["EXIT"] = Compiling(state => state.Compile(_ => Result.Exit)),

        // Comments
        ["("] = Immediate(state => state.SkipComment()),
        ["\\"] = Immediate(state => state.Tokens.SkipLine()),

        // System
        ["PAGE"] = Write(state => state.Output.Clear()),
        ["BYE"] = new(_ => Result.Bye),
        ["ABORT"] = new(state => Abort(state, "Aborted.")),

        ["ABORT\""] = Compiling(state => {
            var message = state.Tokens.ReadUntil('"', out _).ToString();

            state.Compile(s => {
                if (s.Stack.Count < 1) {
                    return new Error("ABORT\": Requires 1 value on the stack.");
                }

                return s.Stack.Pop() == 0 ? Result.Ok : Abort(s, message);
            });
        }),

        ["WORDS"] = new(state => {
            if (Dictionary is not null) {
                var names = state.Definitions.Keys
                    .Concat(Dictionary.Keys)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Order(StringComparer.OrdinalIgnoreCase);

                state.Output.WriteLine(string.Join(" ", names));
            }

            return Result.Ok;
        }),
    }.ToFrozenDictionary(entry => entry.Key, entry => entry.Value with { Name = entry.Key }, StringComparer.OrdinalIgnoreCase);

    private static Word Do(Action<Stack<double>> action) => new(state => {
        action(state.Stack);
        return Result.Ok;
    });

    private const int MemoryLimit = 1 << 24;

    private static Word Constant(double value) =>
        new(Literal(value));

    private static Word Require(Func<Stack<double>, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 1 ? new Error("Requires 1 value on the stack.") : action(s, s.Pop());
    });

    private static Word Require(Func<Stack<double>, double, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 2 ? new Error("Requires 2 values on the stack.") : action(s, s.Pop(), s.Pop());
    });

    private static Word Require(Func<Stack<double>, double, double, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 3 ? new Error("Requires 3 values on the stack.") : action(s, s.Pop(), s.Pop(), s.Pop());
    });

    private static Word Require(Func<Stack<double>, double, double, double, double, Result> action) => new(state => {
        var s = state.Stack;
        return s.Count < 4 ? new Error("Requires 4 values on the stack.") : action(s, s.Pop(), s.Pop(), s.Pop(), s.Pop());
    });

    private static Word Require(Action<Stack<double>, double> action) =>
        Require((s, a) => { action(s, a); return Result.Ok; });

    private static Word Require(Action<Stack<double>, double, double> action) =>
        Require((s, a, b) => { action(s, a, b); return Result.Ok; });

    private static Word Require(Action<Stack<double>, double, double, double> action) =>
        Require((s, a, b, c) => { action(s, a, b, c); return Result.Ok; });

    private static Word Require(Action<Stack<double>, double, double, double, double> action) =>
        Require((s, a, b, c, d) => { action(s, a, b, c, d); return Result.Ok; });

    private static Word Write(Action<State> write) => new(state => {
        write(state);
        return Result.Ok;
    });

    private static Word Write(Func<State, double, Result> write) =>
        Take(write);

    private static Word Write(Action<State, double> write) =>
        Take(write);

    private static Word Take(Func<State, double, Result> action) => new(state =>
        state.Stack.Count < 1 ? new Error("Requires 1 value on the stack.") : action(state, state.Stack.Pop()));

    private static Word Take(Action<State, double> action) =>
        Take((state, value) => { action(state, value); return Result.Ok; });

    private static Word FromReturnStack(Func<Stack<double>, double> take) => new(state => {
        if (state.ReturnStack.Count < 1) {
            return new Error("Requires 1 value on the return stack.");
        }

        state.Stack.Push(take(state.ReturnStack));
        return Result.Ok;
    });

    private static Word Operator(Func<double, double> op, Func<double, bool>? validate = null, string error = "Error!") =>
        Require((s, a) => {
            if (validate?.Invoke(a) ?? false) {
                return new Error(error);
            }

            s.Push(op(a));
            return Result.Ok;
        });

    private static Word Operator(Func<double, double, double> op, Func<double, double, bool>? validate = null, string error = "Error!") =>
        Require((s, b, a) => {
            if (validate?.Invoke(a, b) ?? false) {
                return new Error(error);
            }

            s.Push(op(a, b));
            return Result.Ok;
        });

    private static Word Bitwise(Func<long, long, long> op) =>
        Operator((a, b) => op((long)a, (long)b), (a, b) => !IsInteger(a) || !IsInteger(b), "Requires integer values.");

    private static Word Shift(Func<long, int, long> shift) =>
        Operator((a, n) => shift((long)a, (int)n), (a, n) => !IsInteger(a) || !double.IsInteger(n) || n < 0 || n > 63, "Requires an integer and a shift from 0 to 63.");

    private static Word Predicate(Func<double, bool> predicate) =>
        Require((s, a) => s.Push(Flag(predicate(a))));

    private static Word Predicate(Func<double, double, bool> predicate) =>
        Require((s, b, a) => s.Push(Flag(predicate(a, b))));

    private static Word Address(Action<State, int> action) =>
        Address((state, address) => { action(state, address); return Result.Ok; });

    private static Word Address(Func<State, int, Result> action) => new(state => {
        var s = state.Stack;
        if (s.Count < 1) {
            return new Error("Requires 1 value on the stack.");
        }

        if (!TryGetAddress(state, s.Pop(), out var address)) {
            return new Error("Invalid address.");
        }

        return action(state, address);
    });

    private static Word Address(Action<State, int, double> action) =>
        Address((state, address, value) => { action(state, address, value); return Result.Ok; });

    private static Word Address(Func<State, int, double, Result> action) => new(state => {
        var s = state.Stack;
        if (s.Count < 2) {
            return new Error("Requires 2 values on the stack.");
        }

        var target = s.Pop();
        var value = s.Pop();

        if (!TryGetAddress(state, target, out var address)) {
            return new Error("Invalid address.");
        }

        return action(state, address, value);
    });

    private static Word Region(Func<State, int, int, Result> action) => new(state => {
        if (state.Stack.Count < 2) {
            return new Error("Requires 2 values on the stack.");
        }

        return TryPopRegion(state, out var address, out var length) ? action(state, address, length) : new Error("Invalid address range.");
    });

    private static Word Region(Action<State, int, int> action) =>
        Region((state, address, length) => { action(state, address, length); return Result.Ok; });

    private static Word Region(Func<State, int, int, double, Result> action) => new(state => {
        if (state.Stack.Count < 3) {
            return new Error("Requires 3 values on the stack.");
        }

        var value = state.Stack.Pop();
        return TryPopRegion(state, out var address, out var length) ? action(state, address, length, value) : new Error("Invalid address range.");
    });

    private static Word Regions(Func<State, int, int, int, int, Result> action) => new(state => {
        if (state.Stack.Count < 4) {
            return new Error("Requires 4 values on the stack.");
        }

        var secondValid = TryPopRegion(state, out var second, out var secondLength);
        var firstValid = TryPopRegion(state, out var first, out var firstLength);
        return firstValid && secondValid ? action(state, first, firstLength, second, secondLength) : new Error("Invalid address range.");
    });

    private static Word Copying(Action<Span<double>, int, int, int> copy) => new(state => {
        var s = state.Stack;
        if (s.Count < 3) {
            return new Error("Requires 3 values on the stack.");
        }

        var length = s.Pop();
        var target = s.Pop();
        var source = s.Pop();

        if (!IsRegion(state, source, length) || !IsRegion(state, target, length)) {
            return new Error("Invalid address range.");
        }

        copy(CollectionsMarshal.AsSpan(state.Memory), (int)source, (int)target, (int)length);
        return Result.Ok;
    });

    private static Word Aligned(bool unsigned) => new(state => {
        var s = state.Stack;
        if (s.Count < 2) {
            return new Error("Requires 2 values on the stack.");
        }

        var width = s.Pop();
        var value = s.Pop();

        if (!IsInteger(width)) {
            return new Error("Requires an integer width.");
        }

        return PrintNumber(state, value, unsigned, width);
    });

    private static Word Converting(bool all) => new(state => {
        var s = state.Stack;
        if (s.Count < 2) {
            return new Error("Requires 2 values on the stack.");
        }

        var high = s.Pop();
        var low = s.Pop();

        if (!TryGetRadix(state, out var radix)) {
            return new Error("Invalid BASE.");
        }

        if (!TryGetDoubleCell(low, high, out var value)) {
            return new Error("Requires a double-cell integer.");
        }

        do {
            if (Hold(state, Number.Digit((int)(value % (uint)radix))) is Error error) {
                return error;
            }

            value /= (uint)radix;
        } while (all && value != 0);

        PushDoubleCell(s, value);
        return Result.Ok;
    });

    private static Word Delimited(Func<State, char, Result> action) => Take((state, delimiter) =>
        IsCharacter(delimiter) && delimiter <= char.MaxValue ? action(state, (char)delimiter) : new Error("Requires a valid delimiter."));

    private static Word Immediate(Func<State, Result> action) => new(action, Immediate: true);

    private static Word Immediate(Action<State> action) =>
        Immediate(state => { action(state); return Result.Ok; });

    private static Word Compiling(Func<State, Result> action) =>
        Immediate(state => state.IsCompiling ? action(state) : new Error("Only valid inside a definition."));

    private static Word Compiling(Action<State> action) =>
        Compiling(state => { action(state); return Result.Ok; });

    private static Word Opening(string opener, params string[] after) => Compiling(state => {
        if (after.Length > 0 && !after.Contains(state.Blocks.Peek().Opener)) {
            return new Error($"{opener} without {after[0]}.");
        }

        state.Blocks.Push(new(opener));
        return Result.Ok;
    });

    private static Word Closing(string closer, string opener, Func<State, List<Instruction>, Instruction> close) => Compiling(state => {
        if (!state.TryClose(opener, out var block)) {
            return new Error($"{closer} without {opener}.");
        }

        state.Compile(close(state, block.Code));
        return Result.Ok;
    });

    private static Word Looping(string closer, bool stepped) => Compiling(state => {
        if (!state.TryClose("DO", out var block) && !state.TryClose("?DO", out block)) {
            return new Error($"{closer} without DO.");
        }

        state.Compile(Loop(block.Opener, block.Code, stepped));
        return Result.Ok;
    });

    private static Word InLoop(int depth, Instruction instruction) => Compiling(state => {
        if (state.Blocks.Count(block => block.Opener is "DO" or "?DO") < depth) {
            return new Error(depth == 1 ? "Only valid inside DO ... LOOP." : "Only valid inside nested DO ... LOOPs.");
        }

        state.Compile(instruction);
        return Result.Ok;
    });

    private static Word LoopIndex(int depth) => InLoop(depth, state => {
        state.Stack.Push(state.Loops[^depth]);
        return Result.Ok;
    });

    private static Word Starting(Instruction start) => Immediate(state =>
        state.IsDefining ? new Error("Cannot be used inside a definition.") : start(state));

    private static Word Accessing<T>(string kind, Func<int, Instruction> access) where T : Data => Immediate(state =>
        Find(state, word => word is T data ? Perform(state, access(data.Address)) : new Error($"{word.Name} is not a {kind}.")));

    private static Word Resolving(Func<State, Word, Result> action) => Take((state, token) =>
        state.TryGetWord(token, out var word) ? action(state, word) : new Error("Invalid execution token."));

    private static Word Defining(Func<State, string, Result> define) => new(state =>
        ReadName(state, out var name) is Error error ? error : define(state, name));

    private static Word Defining(Action<State, string> define) =>
        Defining((state, name) => { define(state, name); return Result.Ok; });

    private static Result Run(List<Instruction> body, State state) {
        foreach (var instruction in CollectionsMarshal.AsSpan(body)) {
            var result = instruction(state);
            if (result is not Ok) {
                return result;
            }
        }

        return Result.Ok;
    }

    private static Instruction Subroutine(List<Instruction> body) => state =>
        Run(body, state) switch {
            Exit => Result.Ok,
            var result => result,
        };

    private static Instruction Literal(double value) => state => {
        state.Stack.Push(value);
        return Result.Ok;
    };

    private static Instruction Literal(double first, double second) => state => {
        state.Stack.Push(first, second);
        return Result.Ok;
    };

    private static Instruction Print(string text) => state => {
        state.Output.Write(text);
        return Result.Ok;
    };

    private static Instruction Fetch(int address) => state => {
        state.Stack.Push(state.Memory[address]);
        return Result.Ok;
    };

    private static Instruction Store(int address) => state => {
        if (state.Stack.Count < 1) {
            return new Error("Requires 1 value on the stack.");
        }

        state.Memory[address] = state.Stack.Pop();
        return Result.Ok;
    };

    private static Instruction Does(List<Instruction> behavior) {
        var run = Subroutine(behavior);

        return state => {
            if (state.Latest is not Created created) {
                return new Error("Requires a word made with CREATE.");
            }

            var address = created.Address;
            state.Define(created.Name, created with {
                Action = s => {
                    s.Stack.Push(address);
                    return run(s);
                },
            });

            return Result.Exit;
        };
    }

    private static Instruction Case((List<Instruction> Key, List<Instruction> Body)[] clauses, List<Instruction> otherwise) => state => {
        var stack = state.Stack;

        foreach (var (key, body) in clauses) {
            var result = Run(key, state);
            if (result is not Ok) {
                return result;
            }

            if (stack.Count < 2) {
                return new Error("OF: Requires 2 values on the stack.");
            }

            var candidate = stack.Pop();
            if (stack.Peek() == candidate) {
                stack.Pop();
                return Run(body, state);
            }
        }

        var fallback = Run(otherwise, state);
        if (fallback is not Ok) {
            return fallback;
        }

        if (stack.Count < 1) {
            return new Error("ENDCASE: Requires 1 value on the stack.");
        }

        stack.Pop();
        return Result.Ok;
    };

    private static Result Abort(State state, string message) {
        state.Stack.Clear();
        return new Error(message);
    }

    private static Instruction If(List<Instruction> then, List<Instruction> otherwise) => state =>
        state.Stack.Count < 1 ? new Error("IF: Requires 1 value on the stack.") : Run(state.Stack.Pop() != 0 ? then : otherwise, state);

    private static Instruction Loop(string opener, List<Instruction> body, bool stepped) {
        var skipWhenEqual = opener == "?DO";

        return state => {
            var stack = state.Stack;
            if (stack.Count < 2) {
                return new Error($"{opener}: Requires 2 values on the stack.");
            }

            var index = stack.Pop();
            var limit = stack.Pop();

            if (skipWhenEqual && index == limit) {
                return Result.Ok;
            }

            var loops = state.Loops;
            var depth = loops.Count;
            loops.Add(index);

            try {
                while (true) {
                    var result = Run(body, state);
                    if (result is not Ok) {
                        return result is Leave ? Result.Ok : result;
                    }

                    var step = 1.0;
                    if (stepped) {
                        if (stack.Count < 1) {
                            return new Error("+LOOP: Requires 1 value on the stack.");
                        }

                        step = stack.Pop();
                    }

                    index += step;
                    if (step >= 0 ? index >= limit : index < limit) {
                        return Result.Ok;
                    }

                    loops[depth] = index;
                }
            }
            finally {
                loops.RemoveAt(depth);
            }
        };
    }

    private static Result ReadName(State state, out string name) {
        name = "";

        var token = state.Tokens.Next();
        if (token.IsEmpty) {
            return new Error("Requires a name.");
        }

        if (double.TryParse(token, out _)) {
            return new Error("Names cannot be numbers.");
        }

        name = token.ToString();

        if (Dictionary.TryGetValue(name, out var word) && word.Immediate) {
            return new Error($"Cannot redefine {word.Name}.");
        }

        return Result.Ok;
    }

    private static Result Find(State state, Func<Word, Result> use) {
        var name = state.Tokens.Next();
        if (name.IsEmpty) {
            return new Error("Requires a name.");
        }

        return state.TryFind(name, out var word) ? use(word) : new Error($"Unable to recognize {name}.");
    }

    private static Result Perform(State state, Instruction instruction) {
        if (!state.IsCompiling) {
            return instruction(state);
        }

        state.Compile(instruction);
        return Result.Ok;
    }

    private static Result PrintNumber(State state, double value, bool unsigned, double? width = null) {
        if (!TryGetRadix(state, out var radix)) {
            return new Error("Invalid BASE.");
        }

        string text;
        if (!unsigned) {
            text = Number.Format(value, radix);
        }
        else if (TryGetCell(value, out var cell)) {
            text = Number.Format(cell, radix);
        }
        else {
            return new Error("Requires an integer.");
        }

        if (width is null) {
            state.Output.Write($"{text} ");
            return Result.Ok;
        }

        for (var i = (double)text.Length; i < width; i++) {
            state.Output.Write(" ");
        }

        state.Output.Write(text);
        return Result.Ok;
    }

    private static Result SetBase(State state, int radix) {
        state.Memory[State.Base] = radix;
        return Result.Ok;
    }

    private static Result Hold(State state, double character) {
        if (!IsCharacter(character)) {
            return new Error("Requires a valid character code.");
        }

        if (state.Hold == State.HoldBuffer) {
            return new Error("Pictured output is too long.");
        }

        state.Memory[--state.Hold] = character;
        return Result.Ok;
    }

    private static Result StringLiteral(State state, ReadOnlySpan<char> text) {
        var address = state.Memory.Count;
        var length = Append(state, text);
        return Perform(state, Literal(address, length));
    }

    private static int Append(State state, ReadOnlySpan<char> text) {
        var start = state.Memory.Count;
        foreach (var rune in text.EnumerateRunes()) {
            state.Memory.Add(rune.Value);
        }

        return state.Memory.Count - start;
    }

    private static bool TryPlace(State state, int address, int capacity, ReadOnlySpan<char> text, out int length) {
        length = 0;

        foreach (var rune in text.EnumerateRunes()) {
            if (length == capacity) {
                return false;
            }

            state.Memory[address + length++] = rune.Value;
        }

        return true;
    }

    private static Result Unescape(ReadOnlySpan<char> raw, out string text) {
        var builder = new StringBuilder(raw.Length);
        text = "";

        for (var i = 0; i < raw.Length; i++) {
            if (raw[i] != '\\') {
                builder.Append(raw[i]);
                continue;
            }

            if (++i == raw.Length) {
                return new Error("Incomplete escape.");
            }

            if (raw[i] == 'x') {
                if (i + 2 >= raw.Length || !byte.TryParse(raw.Slice(i + 1, 2), NumberStyles.AllowHexSpecifier, null, out var code)) {
                    return new Error("\\x requires two hex digits.");
                }

                builder.Append((char)code);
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
                return new Error($"Unknown escape \\{raw[i]}.");
            }

            builder.Append(escaped);
        }

        text = builder.ToString();
        return Result.Ok;
    }

    private static Result CompileCall(State state, Word word) {
        if (!state.IsCompiling) {
            return new Error("Only valid inside a definition.");
        }

        state.Compile(word.Call);
        return Result.Ok;
    }

    private static Result ReadCharacter(State state, out double character) {
        character = 0;

        var token = state.Tokens.Next();
        if (token.IsEmpty) {
            return new Error("Requires a character.");
        }

        Rune.DecodeFromUtf16(token, out var rune, out _);
        character = rune.Value;
        return Result.Ok;
    }

    private static bool IsCharacter(double value) =>
        double.IsInteger(value) && value >= 0 && value <= 0x10FFFF && Rune.IsValid((int)value);

    private static double Flag(bool value) =>
        value ? -1 : 0;

    private static bool IsInteger(double value) =>
        double.IsInteger(value) && value >= long.MinValue && value < -(double)long.MinValue;

    private static bool TryGetRadix(State state, out int radix) =>
        (radix = state.Radix) > 0;

    private static bool TryGetCell(double value, out ulong cell) {
        var valid = double.IsInteger(value) && value >= long.MinValue && value < 18446744073709551616.0;
        cell = !valid ? 0 : value < 0 ? (ulong)(long)value : (ulong)value;
        return valid;
    }

    private static bool TryGetDoubleCell(double low, double high, out UInt128 value) {
        var valid = TryGetCell(low, out var lowCell) & TryGetCell(high, out var highCell);
        value = ((UInt128)highCell << 64) | lowCell;
        return valid;
    }

    private static void PushDoubleCell(Stack<double> s, UInt128 value) =>
        s.Push((ulong)value, (ulong)(value >> 64));

    private static bool IsRegion(State state, double start, double length) =>
        double.IsInteger(start) && double.IsInteger(length) && start >= 0 && length >= 0 && start + length <= state.Memory.Count;

    private static bool TryPopRegion(State state, out int address, out int length) {
        var size = state.Stack.Pop();
        var start = state.Stack.Pop();
        (address, length) = ((int)start, (int)size);
        return IsRegion(state, start, size);
    }

    private static bool TryGetAddress(State state, double value, out int address) {
        address = (int)value;
        return double.IsInteger(value) && value >= 0 && value < state.Memory.Count;
    }

    private static void Push(this Stack<double> s, params ReadOnlySpan<double> values) {
        foreach (var value in values) {
            s.Push(value);
        }
    }

    private static double PeekAt(this Stack<double> s, int depth) {
        foreach (var value in s) {
            if (depth-- == 0) {
                return value;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(depth));
    }
}
