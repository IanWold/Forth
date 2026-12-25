using System.Runtime.CompilerServices;
using System.Text;

namespace Forth;

internal class JsonStream(State state, Fid file) {
    private const int Poll = 1 << 16;

    private readonly List<JsonStep> steps = [];
    private readonly StringBuilder route = new();
    private char[] text = new char[256];
    private int length;
    private long characters;
    private long line = 1;
    private long column = 1;
    private long fromLine;
    private long fromColumn;
    private long topLine;
    private long topColumn;
    private int since;
    private bool begun;
    private Word visit = null!;
    private long path;

    public Result Next(out object? value, out bool found) {
        object? read = null;
        var any = false;

        var result = Guarded(() => {
            if (Space() < 0) {
                return Result.Ok;
            }

            any = true;

            return Value(0, Json.ExpectedEnd, out read);
        });

        value = read;
        found = any;

        return result;
    }

    public Result Each(Word word) {
        visit = word;

        return Guarded(() => {
            while (Space() >= 0) {
                if (Value(0, Json.ExpectedEnd, out var value) is not Ok and var invalid) {
                    return invalid;
                }

                if (Lend(value, named: false) is not Ok and var result) {
                    return result;
                }
            }

            return Result.Ok;
        });
    }

    public Result Items(string written, Word word) {
        if (Steps(written, steps) is not Ok and var bad) {
            return bad;
        }

        visit = word;
        path = state.Memory.Allocate(256);

        try {
            return Guarded(() => {
                while (Space() >= 0) {
                    topLine = line;
                    topColumn = column;
                    route.Clear();

                    if (Walk(0, 0, Json.ExpectedEnd) is not Ok and var result) {
                        return result;
                    }
                }

                return Result.Ok;
            });
        }
        finally {
            state.Memory.TryFree(path);
        }
    }

    public static Result Steps(string path, List<JsonStep> steps) {
        var i = 0;

        while (i < path.Length) {
            var start = i;

            if (path[i] == '[' && i + 1 < path.Length && path[i + 1] == '"') {
                var key = new StringBuilder();
                i += 2;

                while (i < path.Length && path[i] != '"') {
                    if (path[i] == '\\' && i + 1 < path.Length) {
                        i++;
                    }

                    key.Append(path[i++]);
                }

                if (i + 1 >= path.Length || path[i + 1] != ']') {
                    return Json.BadPath(path);
                }

                i += 2;
                steps.Add(new(path[start..i], key.ToString(), -1));
            }
            else if (path.AsSpan(i).StartsWith("[*]")) {
                i += 3;
                steps.Add(new(path[start..i], null, -1));
            }
            else if (path[i] == '[') {
                var first = ++i;
                var index = 0L;

                while (i < path.Length && char.IsAsciiDigit(path[i])) {
                    index = Math.Min(index * 10 + path[i++] - '0', int.MaxValue);
                }

                if (i == first || i >= path.Length || path[i] != ']') {
                    return Json.BadPath(path);
                }

                i++;
                steps.Add(new(path[start..i], null, (int)index));
            }
            else {
                if (i > 0 && path[i++] != '.') {
                    return Json.BadPath(path);
                }

                var first = i;

                while (i < path.Length && path[i] is not ('.' or '[')) {
                    i++;
                }

                if (i == first) {
                    return Json.BadPath(path);
                }

                steps.Add(new(path[start..i], path[first..i], -1));
            }
        }

        return Result.Ok;
    }

    private Result Walk(int index, int depth, string ending) {
        var code = Space();

        if (code < 0) {
            return Ended();
        }

        if (index == steps.Count) {
            return Target(code, depth, ending);
        }

        var step = steps[index];

        if (step.Key is { } key) {
            if (code != '{') {
                return Describe(code, ending, out var kind) is Error invalid ? invalid : Json.Missing($"Requires {Json.Where(route.ToString())} to be an object, not {kind}.");
            }

            if (Open(depth) is Error deep) {
                return deep;
            }

            var found = false;
            code = Space();

            if (code == '}') {
                Take();
            }
            else {
                while (true) {
                    if (Key(code, out var name) is not Ok and var bad) {
                        return bad;
                    }

                    if (name == key) {
                        found = true;

                        var mark = route.Length;
                        route.Append(step.Text);

                        if (Walk(index + 1, depth + 1, Json.ExpectedMember) is not Ok and var result) {
                            return result;
                        }

                        route.Length = mark;
                    }
                    else if (Skip(depth + 1, Json.ExpectedMember) is Error invalid) {
                        return invalid;
                    }

                    code = Space();

                    if (code == ',') {
                        Take();
                        code = Space();
                        continue;
                    }

                    if (code == '}') {
                        Take();
                        break;
                    }

                    return code < 0 ? Ended() : Invalid(Json.ExpectedMember);
                }
            }

            return found ? Result.Ok : Json.Missing($"Requires {route}{step.Text} to exist.");
        }

        if (code != '[') {
            return Describe(code, ending, out var kind) is Error invalid ? invalid : Json.Missing($"Requires {Json.Where(route.ToString())} to be an array, not {kind}.");
        }

        if (Open(depth) is Error tooDeep) {
            return tooDeep;
        }

        var count = 0L;
        code = Space();

        if (code == ']') {
            Take();
        }
        else {
            while (true) {
                if (step.Every || count == step.Index) {
                    var mark = route.Length;

                    if (step.Every) {
                        route.Append('[').Append(count).Append(']');
                    }
                    else {
                        route.Append(step.Text);
                    }

                    if (Walk(index + 1, depth + 1, Json.ExpectedItem) is not Ok and var result) {
                        return result;
                    }

                    route.Length = mark;
                }
                else if (Skip(depth + 1, Json.ExpectedItem) is Error invalid) {
                    return invalid;
                }

                count++;
                code = Space();

                if (code == ',') {
                    Take();
                    continue;
                }

                if (code == ']') {
                    Take();
                    break;
                }

                return code < 0 ? Ended() : Invalid(Json.ExpectedItem);
            }
        }

        return step.Every || count > step.Index ? Result.Ok : Json.Missing($"Requires {route}{step.Text} to exist, but {Json.Where(route.ToString())} has {Json.Items(count)}.");
    }

    private Result Target(long code, int depth, string ending) {
        if (code == '[') {
            if (Open(depth) is Error deep) {
                return deep;
            }

            code = Space();

            if (code == ']') {
                Take();
                return Result.Ok;
            }

            for (var count = 0L; ; count++) {
                var mark = route.Length;
                route.Append('[').Append(count).Append(']');

                if (Item(depth + 1, Json.ExpectedItem) is not Ok and var result) {
                    return result;
                }

                route.Length = mark;
                code = Space();

                if (code == ',') {
                    Take();
                    continue;
                }

                if (code == ']') {
                    Take();
                    return Result.Ok;
                }

                return code < 0 ? Ended() : Invalid(Json.ExpectedItem);
            }
        }

        if (code == '{') {
            if (Open(depth) is Error deep) {
                return deep;
            }

            code = Space();

            if (code == '}') {
                Take();
                return Result.Ok;
            }

            while (true) {
                if (Key(code, out var name) is not Ok and var bad) {
                    return bad;
                }

                var mark = route.Length;

                if (name.Length == 0 || name.AsSpan().IndexOfAny('.', '[') >= 0) {
                    route.Append("[\"").Append(name.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\"]");
                }
                else {
                    route.Append(mark == 0 ? "" : ".").Append(name);
                }

                if (Item(depth + 1, Json.ExpectedMember) is not Ok and var result) {
                    return result;
                }

                route.Length = mark;
                code = Space();

                if (code == ',') {
                    Take();
                    code = Space();
                    continue;
                }

                if (code == '}') {
                    Take();
                    return Result.Ok;
                }

                return code < 0 ? Ended() : Invalid(Json.ExpectedMember);
            }
        }

        if (Token(ending, out var value) is Error invalid) {
            return invalid;
        }

        return new Error(Errors.TypeMismatch, $"Requires {Json.Where(route.ToString())} to be an array or an object, not {Json.Describe(value)}.");
    }

    private Result Item(int depth, string ending) {
        if (Space() < 0) {
            return Ended();
        }

        return Value(depth, ending, out var value) is Error invalid ? invalid : Lend(value, named: true);
    }

    private Result Skip(int depth, string ending) {
        var code = Space();

        if (code < 0) {
            return Ended();
        }

        if (code == '[') {
            if (Open(depth) is Error deep) {
                return deep;
            }

            code = Space();

            if (code == ']') {
                Take();
                return Result.Ok;
            }

            while (true) {
                if (Skip(depth + 1, Json.ExpectedItem) is Error invalid) {
                    return invalid;
                }

                code = Space();

                if (code == ',') {
                    Take();
                    continue;
                }

                if (code == ']') {
                    Take();
                    return Result.Ok;
                }

                return code < 0 ? Ended() : Invalid(Json.ExpectedItem);
            }
        }

        if (code == '{') {
            if (Open(depth) is Error deep) {
                return deep;
            }

            code = Space();

            if (code == '}') {
                Take();
                return Result.Ok;
            }

            while (true) {
                if (Key(code, out _) is not Ok and var bad) {
                    return bad;
                }

                if (Skip(depth + 1, Json.ExpectedMember) is Error invalid) {
                    return invalid;
                }

                code = Space();

                if (code == ',') {
                    Take();
                    code = Space();
                    continue;
                }

                if (code == '}') {
                    Take();
                    return Result.Ok;
                }

                return code < 0 ? Ended() : Invalid(Json.ExpectedMember);
            }
        }

        return Token(ending, out _);
    }

    private Result Key(long code, out string name) {
        name = "";

        if (code != '"') {
            return code < 0 ? Ended() : Invalid(Json.ExpectedKey);
        }

        if (Token(Json.ExpectedColon, out var key) is Error invalid) {
            return invalid;
        }

        name = (string)key!;
        code = Space();

        if (code != ':') {
            return code < 0 ? Ended() : Invalid(Json.ExpectedColon);
        }

        Take();

        return Result.Ok;
    }

    private Result Describe(long code, string ending, out string kind) {
        kind = code == '[' ? "an array" : "an object";

        if (code is '[' or '{') {
            return Result.Ok;
        }

        if (Token(ending, out var value) is Error invalid) {
            return invalid;
        }

        kind = Json.Describe(value);

        return Result.Ok;
    }

    private Result Open(int depth) {
        if (depth >= Json.MaxDepth) {
            return Invalid(Json.TooDeep);
        }

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) {
            return Errors.Overflow();
        }

        Take();

        return Result.Ok;
    }

    private Result Value(int depth, string ending, out object? value) {
        var more = Collect(depth);

        return Json.Parse(text.AsSpan(0, length), fromLine, fromColumn, depth, more, ending, out value);
    }

    private Result Token(string ending, out object? value) {
        Begin();

        var first = Take();
        Append(first);

        var more = first == '"' ? Scan(0, true, 0) : Bare();

        return Json.Parse(text.AsSpan(0, length), fromLine, fromColumn, 0, more, ending, out value);
    }

    private Result Lend(object? value, bool named) {
        var memory = state.Memory;
        var stack = state.Stack;
        var written = named ? route.ToString() : "";

        if (written.Length > Memory.Limit && written.EnumerateRunes().Count() > Memory.Limit) {
            return Errors.TooLong();
        }

        var handle = memory.Attach(new Json(value));

        try {
            if (named) {
                stack.Push(path, memory.Store(path, written));
            }

            stack.Push(handle);

            if (visit.Call(state) is not Ok and var result) {
                return result;
            }
        }
        finally {
            memory.TryFree(handle);
        }

        return state.Interrupted ? state.Scheduler.Check() : Result.Ok;
    }

    private bool Collect(int depth) {
        Begin();

        var first = Take();
        Append(first);

        return first switch {
            '{' or '[' => Scan(1, false, Json.MaxDepth - depth),
            '"' => Scan(0, true, 0),
            _ => Bare(),
        };
    }

    private bool Scan(int open, bool quoted, int room) {
        var escaped = false;

        if (open > room) {
            return false;
        }

        while (true) {
            var held = file.Returned ? default : file.Held;
            var used = 0;
            var done = false;

            while (used < held.Length && held[used] < 0x80) {
                if (Step(held[used++], ref open, ref quoted, ref escaped, room)) {
                    done = true;
                    break;
                }
            }

            if (used > 0) {
                Absorb(held[..used]);
                file.Skip(used);
            }

            if (done) {
                return false;
            }

            var code = Take();

            if (code < 0) {
                return true;
            }

            Append(code);

            if (Step(code, ref open, ref quoted, ref escaped, room)) {
                return false;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool Step(long code, ref int open, ref bool quoted, ref bool escaped, int room) {
        if (quoted) {
            if (escaped) {
                escaped = false;
            }
            else if (code == '\\') {
                escaped = true;
            }
            else if (code == '"') {
                quoted = false;
                return open == 0;
            }

            return false;
        }

        if (code == '"') {
            quoted = true;
        }
        else if (code is '{' or '[') {
            return ++open > room;
        }
        else if (code is '}' or ']') {
            return --open == 0;
        }

        return false;
    }

    private bool Bare() {
        while (true) {
            var code = file.Peek();

            if (code < 0) {
                return true;
            }

            if (code is ' ' or '\t' or '\n' or '\r' or '{' or '}' or '[' or ']' or ',' or ':' or '"') {
                return false;
            }

            Append(Take());
        }
    }

    private long Space() {
        while (true) {
            var held = file.Returned ? default : file.Held;
            var used = 0;

            while (used < held.Length && held[used] is (byte)' ' or (byte)'\t' or (byte)'\n' or (byte)'\r') {
                used++;
            }

            if (used > 0) {
                begun = true;
                Move(held[..used]);
                file.Skip(used);
            }

            var code = file.Peek();

            if (code is ' ' or '\t' or '\n' or '\r' || code == 0xFEFF && !begun) {
                begun = true;
                Take();
                continue;
            }

            begun = true;

            return code;
        }
    }

    private void Begin() {
        length = 0;
        characters = 0;
        fromLine = line;
        fromColumn = column;
    }

    private long Take() {
        var code = file.Read();

        if (code == '\n') {
            line++;
            column = 1;
        }
        else if (code >= 0) {
            column++;
        }

        if (++since >= Poll) {
            since = 0;

            if (state.Interrupted && state.Scheduler.Check() is Error error) {
                throw new Interruption(error);
            }
        }

        return code;
    }

    private void Absorb(ReadOnlySpan<byte> ascii) {
        if ((characters += ascii.Length) > Memory.Limit) {
            throw new Interruption(Errors.TooLong());
        }

        if (length + ascii.Length > text.Length) {
            Array.Resize(ref text, Math.Max(text.Length * 2, length + ascii.Length));
        }

        Ascii.ToUtf16(ascii, text.AsSpan(length), out var written);
        length += written;
        Move(ascii);
    }

    private void Move(ReadOnlySpan<byte> ascii) {
        var last = ascii.LastIndexOf((byte)'\n');

        if (last < 0) {
            column += ascii.Length;
        }
        else {
            line += ascii.Count((byte)'\n');
            column = ascii.Length - last;
        }

        if ((since += ascii.Length) >= Poll) {
            since = 0;

            if (state.Interrupted && state.Scheduler.Check() is Error error) {
                throw new Interruption(error);
            }
        }
    }

    private void Append(long code) {
        if (++characters > Memory.Limit) {
            throw new Interruption(Errors.TooLong());
        }

        if (length + 2 > text.Length) {
            Array.Resize(ref text, text.Length * 2);
        }

        if ((ulong)code < 0xD800) {
            text[length++] = (char)code;
        }
        else {
            length += (code <= 0x10FFFF && Rune.IsValid((int)code) ? new Rune((int)code) : Rune.ReplacementChar).EncodeToUtf16(text.AsSpan(length));
        }
    }

    private Error Invalid(string expected) =>
        Json.Invalid(line, column, expected);

    private Error Ended() =>
        Json.Cut(topLine, topColumn, line, column);

    private static Result Guarded(Func<Result> work) {
        try {
            return work();
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (IOException exception) {
            return new Error(Errors.FileError, $"Unable to read the file: {exception.Message}");
        }
        catch (NotSupportedException) {
            return new Error(Errors.FileError, "Unable to read the file.");
        }
    }
}
