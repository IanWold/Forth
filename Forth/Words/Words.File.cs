using System.Buffers;
using System.Text;

namespace Forth;

public static partial class Words {
    private const long ReadOnly = 0;
    private const long WriteOnly = 1;
    private const long ReadWrite = 2;
    private const long Binary = 4;

    private static Dictionary<string, Word> FileWords() => new(StringComparer.OrdinalIgnoreCase) {
        // File access
        ["R/O"] = Constant(ReadOnly),
        ["W/O"] = Constant(WriteOnly),
        ["R/W"] = Constant(ReadWrite),
        ["BIN"] = Operator(a => a | Binary),

        ["CREATE-FILE"] = Opening(FileMode.Create, -63),
        ["OPEN-FILE"] = Opening(FileMode.Open, -69),

        ["CLOSE-FILE"] = Take((state, id) => state.Stack.Push(state.CloseFile(id) ? 0 : -62)),

        ["DELETE-FILE"] = Text((state, name) => {
            state.Stack.Push(Attempt(
                () => {
                    if (!File.Exists(name)) {
                        throw new FileNotFoundException();
                    }

                    File.Delete(name);
                },
                -64
            ));

            return Result.Ok;
        }),

        ["RENAME-FILE"] = Regions((state, from, fromLength, to, toLength) => {
            var source = ReadText(state, from, fromLength).ToString();
            var target = ReadText(state, to, toLength).ToString();

            state.Stack.Push(Attempt(() => File.Move(source, target), -72));

            return Result.Ok;
        }),

        ["FILE-STATUS"] = Text((state, name) => {
            state.Stack.Push(0, File.Exists(name) || Directory.Exists(name) ? 0 : -67);
            return Result.Ok;
        }),

        ["FILE-POSITION"] = WithFile(-65, (state, stream) => PushDoubleCell(state.Stack, (UInt128)stream.Position), 2),
        ["FILE-SIZE"] = WithFile(-66, (state, stream) => PushDoubleCell(state.Stack, (UInt128)stream.Length), 2),
        ["FLUSH-FILE"] = WithFile(-68, (_, stream) => stream.Flush(), 0),

        ["REPOSITION-FILE"] = Positioning(-73, (stream, position) => stream.Position = position),
        ["RESIZE-FILE"] = Positioning(-74, (stream, size) => stream.SetLength(size)),

        ["READ-FILE"] = Transferring(
            -70,
            (state, stream, address, length) => {
                var count = 0;
                while (count < length && ReadCode(stream) is var code && code >= 0) {
                    state.Memory[address + count++] = code;
                }

                state.Stack.Push(count);
            },
            1
        ),

        ["READ-LINE"] = Transferring(
            -71,
            (state, stream, address, length) => {
                var atEnd = length == 0 && stream.Position >= stream.Length;
                var count = 0;

                while (count < length) {
                    var code = ReadCode(stream);
                    if (code is < 0 or '\n') {
                        atEnd = code < 0 && count == 0;
                        break;
                    }

                    if (code == '\r') {
                        var mark = stream.Position;
                        if (ReadCode(stream) != '\n') {
                            stream.Position = mark;
                        }

                        break;
                    }

                    state.Memory[address + count++] = code;
                }

                state.Stack.Push(count, Flag(!atEnd));
            },
            2
        ),

        ["WRITE-FILE"] = Transferring(-75, (state, stream, address, length) => WriteText(stream, ReadText(state, address, length)), 0),

        ["WRITE-LINE"] = Transferring(
            -76,
            (state, stream, address, length) => {
                WriteText(stream, ReadText(state, address, length));
                stream.WriteByte((byte)'\n');
            },
            0
        ),

        ["INCLUDE-FILE"] = Take((state, id) =>
            state.TryGetFile(id, out var stream) ? Interpreter.IncludeFile(state, id, stream.Name) : new Error(Errors.FileError, "Invalid file.")),

        ["INCLUDED"] = Text(Interpreter.Include),
        ["INCLUDE"] = new(state => {
            var path = state.Tokens.Next().ToString();
            return path.Length == 0 ? Errors.Name() : Interpreter.Include(state, path);
        }),

        ["REQUIRED"] = Text(Require),
        ["REQUIRE"] = new(state => {
            var path = state.Tokens.Next().ToString();
            return path.Length == 0 ? Errors.Name() : Require(state, path);
        }),
    };

    private static Result Require(State state, string path) {
        var resolved = Interpreter.Resolve(state, path);
        return resolved is not null && state.Included.Contains(Path.GetFullPath(resolved)) ? Result.Ok : Interpreter.Include(state, path);
    }

    private static Word Opening(FileMode mode, long failure) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var access = (stateStack.Pop() & ~Binary) switch {
            WriteOnly => FileAccess.Write,
            ReadWrite => FileAccess.ReadWrite,
            _ => mode == FileMode.Create ? FileAccess.ReadWrite : FileAccess.Read,
        };

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        var name = ReadText(state, address, length).ToString();
        try {
            stateStack.Push(state.OpenFile(new FileStream(name, mode, access, FileShare.ReadWrite | FileShare.Delete)), 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            stateStack.Push(0, failure);
        }

        return Result.Ok;
    });

    private static Word WithFile(long failure, Action<State, FileStream> action, int results) => Take((state, id) => {
        if (state.TryGetFile(id, out var stream)) {
            try {
                action(state, stream);
                state.Stack.Push(0);
                return Result.Ok;
            }
            catch (IOException) {
            }
        }

        for (var i = 0; i < results; i++) {
            state.Stack.Push(0);
        }

        state.Stack.Push(failure);
        return Result.Ok;
    });

    private static Word Positioning(long failure, Action<FileStream, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var id = stateStack.Pop();
        var high = stateStack.Pop();
        var position = DoubleCell(stateStack.Pop(), high);

        stateStack.Push(Attempt(
            () => {
                if (!state.TryGetFile(id, out var stream) || position > long.MaxValue) {
                    throw new IOException();
                }

                action(stream, (long)position);
            },
            failure
        ));

        return Result.Ok;
    });

    private static Word Transferring(long failure, Action<State, FileStream, long, int> transfer, int results) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var id = stateStack.Pop();
        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        if (state.TryGetFile(id, out var stream)) {
            var depth = stateStack.Count;
            try {
                transfer(state, stream, address, length);
                stateStack.Push(0);
                return Result.Ok;
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException) {
                while (stateStack.Count > depth) {
                    stateStack.Pop();
                }
            }
        }

        for (var i = 0; i < results; i++) {
            stateStack.Push(0);
        }

        stateStack.Push(failure);
        return Result.Ok;
    });

    private static long Attempt(Action action, long failure) {
        try {
            action();
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return failure;
        }
    }

    private static void WriteText(FileStream stream, ReadOnlySpan<char> text) {
        var bytes = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetMaxByteCount(text.Length));
        
        stream.Write(bytes, 0, Encoding.UTF8.GetBytes(text, bytes));
        ArrayPool<byte>.Shared.Return(bytes);
    }

    private static long ReadCode(FileStream stream) {
        var first = stream.ReadByte();
        if (first < 0x80) {
            return first;
        }

        var extra = first >= 0xF0 ? 3 : first >= 0xE0 ? 2 : first >= 0xC0 ? 1 : 0;
        if (extra == 0) {
            return first;
        }

        var start = stream.Position;
        var value = first & (0x3F >> extra);

        for (var i = 0; i < extra; i++) {
            var next = stream.ReadByte();
            if (next < 0 || (next & 0xC0) != 0x80) {
                stream.Position = start;
                return first;
            }

            value = (value << 6) | (next & 0x3F);
        }

        return value;
    }
}
