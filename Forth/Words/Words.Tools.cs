using System.Text;

namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> ToolWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Tools
        ["?"] = Address((state, address) => PrintNumber(state, state.Memory[address], unsigned: false)),

        ["DUMP"] = Region((state, address, length) => {
            if (!TryGetRadix(state, out var radix)) {
                return Errors.Radix();
            }

            for (var row = 0; row < length; row += 4) {
                var line = new StringBuilder($"{Number.Format(address + row, radix)}:");
                var count = Math.Min(4, length - row);

                foreach (var value in state.Memory.Span(address + row, count)) {
                    line.Append(' ').Append(Number.Format(value, radix));
                }

                state.Output.WriteLine(line.ToString());
            }

            return Result.Ok;
        }),

        ["SEE"] = new(state => Find(state, word => {
            state.Output.WriteLine(word.Source ?? $"{word.Name} is built in.");
            return Result.Ok;
        })),

        ["WORDS"] = new(state => {
            if (state.Order is [var first, ..]) {
                state.Output.WriteLine(string.Join(" ", state.Contents(first).Select(word => word.Name).Order(StringComparer.OrdinalIgnoreCase)));
            }

            return Result.Ok;
        }),

        ["N>R"] = Take((state, n) => {
            if (n < 0 || n > state.Stack.Count) {
                return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
            }

            Span<long> items = n <= 64 ? stackalloc long[(int)n] : new long[n];

            for (var i = 0; i < n; i++) {
                items[i] = state.Stack.Pop();
            }

            for (var i = (int)n - 1; i >= 0; i--) {
                state.ReturnStack.Push(items[i]);
            }

            state.ReturnStack.Push(n);
            
            return Result.Ok;
        }),

        ["NR>"] = new(state => {
            var returns = state.ReturnStack;

            if (returns.Count < 1 || returns.Peek() < 0 || returns.Peek() >= returns.Count) {
                return Errors.ReturnUnderflow(1);
            }

            var n = returns.Pop();
            Span<long> items = n <= 64 ? stackalloc long[(int)n] : new long[n];

            for (var i = 0; i < n; i++) {
                items[i] = returns.Pop();
            }

            for (var i = (int)n - 1; i >= 0; i--) {
                state.Stack.Push(items[i]);
            }

            state.Stack.Push(n);

            return Result.Ok;
        }),

        ["SYNONYM"] = Defining((state, name) => Find(state, word => {
            state.Define(name, word with { Source = $"SYNONYM {name} {word.Name}" });
            return Result.Ok;
        })),

        ["NAME>STRING"] = Resolving((state, word) => {
            state.Stack.Push(state.NameAddress(word), word.Name.EnumerateRunes().Count());
            return Result.Ok;
        }),

        ["NAME>INTERPRET"] = Resolving((state, word) => {
            state.Stack.Push(state.ExecutionToken(word));
            return Result.Ok;
        }),

        ["NAME>COMPILE"] = Resolving((state, word) => {
            state.Stack.Push(state.ExecutionToken(word), state.ExecutionToken(Dictionary[word.Immediate ? "EXECUTE" : "COMPILE,"]));
            return Result.Ok;
        }),

        ["TRAVERSE-WORDLIST"] = new(state => {
            var stateStack = state.Stack;
            if (stateStack.Count < 2) {
                return Errors.Underflow(2);
            }

            var id = stateStack.Pop();
            var token = stateStack.Pop();

            if (!state.TryGetWordList(id, out var list)) {
                return Errors.Argument("Invalid word list.");
            }

            if (!state.TryGetWord(token, out var visit)) {
                return Errors.Token();
            }

            foreach (var word in state.Contents(list, hidden: true).ToList()) {
                stateStack.Push(state.ExecutionToken(word));

                if (visit.Call(state) is not Ok and var result) {
                    return result;
                }

                if (stateStack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (stateStack.Pop() == 0) {
                    break;
                }
            }

            return Result.Ok;
        }),

        ["ENVIRONMENT?"] = Text((state, query) => {
            object[] values = query.ToUpperInvariant() switch {
                "/COUNTED-STRING" => [255],
                "/HOLD" => [State.BufferSize],
                "/PAD" => [State.BufferSize],
                "ADDRESS-UNIT-BITS" => [64],
                "FLOORED" => [Flag(false)],
                "MAX-CHAR" => [0x10FFFF],
                "MAX-D" => [-1L, long.MaxValue],
                "MAX-N" => [long.MaxValue],
                "MAX-U" => [-1L],
                "MAX-UD" => [-1L, -1L],
                "RETURN-STACK-CELLS" => [1 << 20],
                "STACK-CELLS" => [1 << 20],
                "FLOATING-STACK" => [1 << 20],
                "MAX-FLOAT" => [double.MaxValue],
                "#LOCALS" => [1 << 16],
                "WORDLISTS" => [1 << 16],
                "BLOCK" or "BLOCK-EXT" or "CORE" or "CORE-EXT" or "DOUBLE" or "DOUBLE-EXT" or "EXCEPTION" or "EXCEPTION-EXT"
                    or "FACILITY" or "FACILITY-EXT" or "FILE" or "FILE-EXT" or "FLOATING" or "FLOATING-EXT" or "LOCALS"
                    or "LOCALS-EXT" or "MEMORY-ALLOC" or "MEMORY-ALLOC-EXT" or "SEARCH-ORDER" or "SEARCH-ORDER-EXT"
                    or "STRING" or "STRING-EXT" or "TOOLS" or "TOOLS-EXT" or "XCHAR" or "XCHAR-EXT" => [Flag(true)],
                _ => [],
            };

            foreach (var value in values) {
                if (value is double real) {
                    state.Floats.Push(real);
                }
                else {
                    state.Stack.Push(Convert.ToInt64(value));
                }
            }

            state.Stack.Push(Flag(values.Length > 0));
            return Result.Ok;
        }),

        ["BYE"] = new(_ => Result.Bye),

        // Search order
        ["FORTH-WORDLIST"] = new(state => {
            state.Stack.Push(state.Forth.Id);
            return Result.Ok;
        }),

        ["WORDLIST"] = new(state => {
            state.Stack.Push(state.CreateWordList().Id);
            return Result.Ok;
        }),

        ["GET-ORDER"] = new(state => {
            for (var i = state.Order.Count - 1; i >= 0; i--) {
                state.Stack.Push(state.Order[i].Id);
            }

            state.Stack.Push(state.Order.Count);
            return Result.Ok;
        }),

        ["SET-ORDER"] = Take((state, n) => {
            if (n == -1) {
                state.SetOrder([state.Forth]);
                return Result.Ok;
            }

            if (n < 0 || n > state.Stack.Count) {
                return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
            }

            var lists = new List<WordList>();

            for (var i = 0; i < n; i++) {
                if (!state.TryGetWordList(state.Stack.Pop(), out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                lists.Add(list);
            }

            state.SetOrder(lists);

            return Result.Ok;
        }),

        ["GET-CURRENT"] = new(state => {
            state.Stack.Push(state.Current.Id);
            return Result.Ok;
        }),

        ["SET-CURRENT"] = Take((state, id) => {
            if (!state.TryGetWordList(id, out var list)) {
                return Errors.Argument("Invalid word list.");
            }

            state.Current = list;

            return Result.Ok;
        }),

        ["DEFINITIONS"] = new(state => {
            if (state.Order is [var first, ..]) {
                state.Current = first;
            }

            return Result.Ok;
        }),

        ["SEARCH-WORDLIST"] = new(state => {
            var stateStack = state.Stack;
            if (stateStack.Count < 3) {
                return Errors.Underflow(3);
            }

            var id = stateStack.Pop();

            if (!TryPopRegion(state, out var address, out var length)) {
                return Errors.Range();
            }

            if (!state.TryGetWordList(id, out var list)) {
                return Errors.Argument("Invalid word list.");
            }

            if (state.TryFind(list, ReadText(state, address, length), out var word)) {
                stateStack.Push(state.ExecutionToken(word), word.Immediate ? 1 : -1);
            }
            else {
                stateStack.Push(0);
            }

            return Result.Ok;
        }),

        ["ALSO"] = new(state => {
            if (state.Order is not [var first, ..]) {
                return new Error(Errors.OrderUnderflow, "The search order is empty.");
            }

            state.SetOrder([first, .. state.Order]);

            return Result.Ok;
        }),

        ["PREVIOUS"] = new(state => {
            if (state.Order.Count == 0) {
                return new Error(Errors.OrderUnderflow, "The search order is empty.");
            }

            state.SetOrder(state.Order.Skip(1).ToList());

            return Result.Ok;
        }),

        ["ONLY"] = new(state => {
            state.SetOrder([state.Forth]);
            return Result.Ok;
        }),

        ["FORTH"] = new(state => {
            state.SetOrder([state.Forth, .. state.Order.Skip(1)]);
            return Result.Ok;
        }),

        ["ORDER"] = new(state => {
            state.Output.WriteLine($"Search order: {string.Join(" ", state.Order.Select(list => list.Name))}");
            state.Output.WriteLine($"Compilation: {state.Current.Name}");

            return Result.Ok;
        }),

        // Memory allocation
        ["ALLOCATE"] = Take((state, size) => {
            var allocated = state.Memory.TryAllocate(size, out var address);

            state.Stack.Push(address, allocated ? 0 : -59);

            return Result.Ok;
        }),

        ["FREE"] = Take((state, address) => state.Stack.Push(state.Memory.TryFree(address) ? 0 : -60)),

        ["RESIZE"] = new(state => {
            var stateStack = state.Stack;
            if (stateStack.Count < 2) {
                return Errors.Underflow(2);
            }

            var size = stateStack.Pop();
            var address = stateStack.Pop();

            stateStack.Push(address, state.Memory.TryResize(address, size) ? 0 : -61);

            return Result.Ok;
        }),
    };
}
