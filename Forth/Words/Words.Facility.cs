namespace Forth;

public static partial class Words {
    private static Dictionary<string, Word> FacilityWords() => new(StringComparer.OrdinalIgnoreCase) {
        // Facility
        ["PAGE"] = Write(state => state.Output.Clear()),

        ["AT-XY"] = new(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var row = state.Stack.Pop();
            var column = state.Stack.Pop();

            if (column is < 0 or > short.MaxValue || row is < 0 or > short.MaxValue) {
                return Errors.Argument("Requires a position on the screen.");
            }

            state.Output.MoveTo((int)column, (int)row);

            return Result.Ok;
        }),

        ["KEY?"] = new(state => {
            state.Stack.Push(Flag(state.Input.KeyAvailable));
            return Result.Ok;
        }),

        ["EKEY?"] = new(state => {
            state.Stack.Push(Flag(state.Input.KeyAvailable));
            return Result.Ok;
        }),

        ["EKEY"] = new(state => state.Input.ReadEvent() is long key ? Literal(key)(state) : new Error(Errors.EndOfFile, "End of input.")),
        ["EKEY>CHAR"] = Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) == 0))),
        ["EKEY>FKEY"] = Require((s, key) => s.Push(key, Flag((key & Input.SpecialKey) != 0))),
        ["EMIT?"] = Constant(Flag(true)),

        ["K-LEFT"] = Constant(Input.SpecialKey | (long)ConsoleKey.LeftArrow),
        ["K-RIGHT"] = Constant(Input.SpecialKey | (long)ConsoleKey.RightArrow),
        ["K-UP"] = Constant(Input.SpecialKey | (long)ConsoleKey.UpArrow),
        ["K-DOWN"] = Constant(Input.SpecialKey | (long)ConsoleKey.DownArrow),
        ["K-HOME"] = Constant(Input.SpecialKey | (long)ConsoleKey.Home),
        ["K-END"] = Constant(Input.SpecialKey | (long)ConsoleKey.End),
        ["K-PRIOR"] = Constant(Input.SpecialKey | (long)ConsoleKey.PageUp),
        ["K-NEXT"] = Constant(Input.SpecialKey | (long)ConsoleKey.PageDown),
        ["K-INSERT"] = Constant(Input.SpecialKey | (long)ConsoleKey.Insert),
        ["K-DELETE"] = Constant(Input.SpecialKey | (long)ConsoleKey.Delete),
        ["K-F1"] = Constant(Input.SpecialKey | (long)ConsoleKey.F1),
        ["K-F2"] = Constant(Input.SpecialKey | (long)ConsoleKey.F2),
        ["K-F3"] = Constant(Input.SpecialKey | (long)ConsoleKey.F3),
        ["K-F4"] = Constant(Input.SpecialKey | (long)ConsoleKey.F4),
        ["K-F5"] = Constant(Input.SpecialKey | (long)ConsoleKey.F5),
        ["K-F6"] = Constant(Input.SpecialKey | (long)ConsoleKey.F6),
        ["K-F7"] = Constant(Input.SpecialKey | (long)ConsoleKey.F7),
        ["K-F8"] = Constant(Input.SpecialKey | (long)ConsoleKey.F8),
        ["K-F9"] = Constant(Input.SpecialKey | (long)ConsoleKey.F9),
        ["K-F10"] = Constant(Input.SpecialKey | (long)ConsoleKey.F10),
        ["K-F11"] = Constant(Input.SpecialKey | (long)ConsoleKey.F11),
        ["K-F12"] = Constant(Input.SpecialKey | (long)ConsoleKey.F12),

        ["K-SHIFT-MASK"] = Constant(Input.ShiftMask),
        ["K-CTRL-MASK"] = Constant(Input.ControlMask),
        ["K-ALT-MASK"] = Constant(Input.AltMask),

        ["MS"] = Take((state, milliseconds) => {
            if (milliseconds > 0) {
                state.Output.Flush();
                Thread.Sleep(TimeSpan.FromMilliseconds(milliseconds));
            }
        }),

        ["TIME&DATE"] = new(state => {
            var now = DateTime.Now;
            state.Stack.Push(now.Second, now.Minute, now.Hour, now.Day, now.Month, now.Year);
            return Result.Ok;
        }),

        // Structures
        ["BEGIN-STRUCTURE"] = Defining((state, name) => {
            var address = state.Memory.Here;

            state.Memory.Add(0);
            state.Define(
                name,
                new Word(s => {
                    s.Stack.Push(s.Memory[address]);
                    return Result.Ok;
                }) {
                    Source = $"BEGIN-STRUCTURE {name}"
                }
            );

            state.Stack.Push(address, 0);
        }),

        ["END-STRUCTURE"] = new(state => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var size = state.Stack.Pop();
            var address = state.Stack.Pop();

            if (!state.Memory.Contains(address)) {
                return Errors.Address();
            }

            state.Memory[address] = size;
            return Result.Ok;
        }),

        ["+FIELD"] = Defining((state, name) => {
            if (state.Stack.Count < 2) {
                return Errors.Underflow(2);
            }

            var size = state.Stack.Pop();
            return Field(state, name, size);
        }),

        ["FIELD:"] = Defining((state, name) => Field(state, name, 1)),
        ["CFIELD:"] = Defining((state, name) => Field(state, name, 1)),
        ["FFIELD:"] = Defining((state, name) => Field(state, name, 1)),
        ["SFFIELD:"] = Defining((state, name) => Field(state, name, 1)),
        ["DFFIELD:"] = Defining((state, name) => Field(state, name, 1)),
    };

    private static Result Field(State state, string name, long size) {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var offset = state.Stack.Pop();
        state.Define(
            name,
            new Word(s => {
                if (s.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                s.Stack.Push(s.Stack.Pop() + offset);
                return Result.Ok;
            }) {
                Source = $"{offset} {size} +FIELD {name}"
            }
        );

        state.Stack.Push(offset + size);
        
        return Result.Ok;
    }
}
