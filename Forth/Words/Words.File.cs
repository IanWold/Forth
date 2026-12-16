namespace Forth;

public static partial class Words {
    private const long ReadOnly = 0;
    private const long WriteOnly = 1;
    private const long ReadWrite = 2;
    private const long Binary = 4;

    private static WordSet FileWords() => new("Files") {
        // File access
        ["R/O", """
            ( -- n )

            Leaves the number that tells OPEN-FILE to open a file for reading only.

                S" missing.txt" R/O OPEN-FILE . DROP  \ -69

            See also: W/O, R/W, OPEN-FILE
            """
        ] =
            Constant(ReadOnly),

        ["W/O", """
            ( -- n )

            Leaves the number that tells OPEN-FILE or CREATE-FILE to open a file for writing only.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, R/W, CREATE-FILE, OPEN-FILE
            """
        ] =
            Constant(WriteOnly),

        ["R/W", """
            ( -- n )

            Leaves the number that tells OPEN-FILE or CREATE-FILE to open a file for both reading and writing.

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, W/O, OPEN-FILE, CREATE-FILE
            """
        ] =
            Constant(ReadWrite),

        ["BIN", """
            ( n1 -- n2 )

            Goes after R/O, W/O or R/W to open a file as bytes instead of text.

            Without BIN, Ian's Forth reads and writes files as UTF-8 text, where a character such as é takes two bytes.
            With BIN, each character it reads is one byte, from 0 to 255, and each character it writes becomes one byte, keeping only its lowest 8 bits.

            This shows the two bytes that make up é:

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" é" EXAMPLE WRITE-FILE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.txt" R/O BIN OPEN-FILE THROW TO EXAMPLE
                PAD 80 EXAMPLE READ-FILE THROW .  \ 2
                PAD C@ . PAD CHAR+ C@ .  \ 195 169
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, W/O, R/W, OPEN-FILE
            """
        ] =
            Operator(a => a | Binary),

        ["CREATE-FILE", """
            ( addr u n1 -- n2 ior )

            Makes a new file with the name in the string, and opens it.
            If there's already a file with that name, everything in it is deleted.

            The number n1 says what you want to do with the file, and comes from R/O, W/O or R/W.
            It leaves a number n2 that stands for the file, to use with the other file words.
            The ior is 0 if it worked or -63 if it didn't, so you can use THROW after it.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: OPEN-FILE, CLOSE-FILE, WRITE-FILE, WRITE-LINE, THROW
            """
        ] =
            Opening(FileMode.Create, -63),

        ["OPEN-FILE", """
            ( addr u n1 -- n2 ior )

            Opens the file with the name in the string.

            The number n1 says what you want to do with the file, and comes from R/O, W/O or R/W.
            It leaves a number n2 that stands for the file, to use with the other file words.
            The ior is 0 if it worked or -69 if it didn't, so you can use THROW after it.

            This makes a file, then opens it and prints its first line:

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.txt" R/O OPEN-FILE THROW TO EXAMPLE
                PAD 80 EXAMPLE READ-LINE THROW DROP PAD SWAP TYPE  \ Hello
                EXAMPLE CLOSE-FILE THROW

            See also: CREATE-FILE, CLOSE-FILE, READ-LINE, READ-FILE, THROW
            """
        ] =
            Opening(FileMode.Open, -69),

        ["CLOSE-FILE", """
            ( n -- ior )

            Closes a file that was opened by OPEN-FILE or CREATE-FILE.
            The ior is 0 if it worked or -62 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            What you write to a file might not be saved until you close it.

            See also: OPEN-FILE, CREATE-FILE, FLUSH-FILE
            """
        ] =
            Take((state, id) => {
                try {
                    state.Stack.Push(state.CloseFile(id) ? 0 : -62);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                return Result.Ok;
            }),

        ["DELETE-FILE", """
            ( addr u -- ior )

            Deletes the file with the name in the string.
            The ior is 0 if it worked or -64 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW
                S" example.txt" DELETE-FILE .  \ 0
                S" example.txt" DELETE-FILE .  \ -64

            See also: CREATE-FILE, RENAME-FILE, FILE-STATUS
            """
        ] =
            Text((state, name) => {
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

        ["RENAME-FILE", """
            ( addr1 u1 addr2 u2 -- ior )

            Changes the name of a file from the first string to the second.
            The ior is 0 if it worked or -72 if it didn't.

                S" old.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW
                S" old.txt" S" new.txt" RENAME-FILE .  \ 0
                S" new.txt" DELETE-FILE THROW

            It doesn't work if there's already a file with the new name.

            See also: DELETE-FILE, FILE-STATUS
            """
        ] =
            Regions((state, from, fromLength, to, toLength) => {
                var source = ReadText(state, from, fromLength).ToString();
                var target = ReadText(state, to, toLength).ToString();

                state.Stack.Push(Attempt(() => File.Move(source, target), -72));

                return Result.Ok;
            }),

        ["FILE-STATUS", """
            ( addr u -- x ior )

            Tests whether there's a file or folder with the name in the string.
            The ior is 0 if there is, or -67 if there isn't.

                S" missing.txt" FILE-STATUS . DROP  \ -67

            The item x is always 0 in Ian's Forth.
            Other Forths might use it for information about the file.

            See also: FILE-EXISTS?, DIR-EXISTS?, OPEN-FILE, DELETE-FILE
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(0, File.Exists(name) || Directory.Exists(name) || state.Bundle?.EmbeddedFile(name) is not null || state.Bundle?.EmbeddedFolder(name) is not null ? 0 : -67);
                return Result.Ok;
            }),

        ["FILE-POSITION", """
            ( n -- ud ior )

            Leaves the position in a file where the next read or write will be.
            It's a double-cell number of bytes from the start of the file.
            The ior is 0 if it worked or -65 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE FILE-POSITION THROW D.  \ 5
                EXAMPLE CLOSE-FILE THROW

            See also: REPOSITION-FILE, FILE-SIZE
            """
        ] =
            WithFile(-65, (state, file) => PushDoubleCell(state.Stack, (UInt128)file.Position), 2),

        ["FILE-SIZE", """
            ( n -- ud ior )

            Leaves the size of a file.
            It's a double-cell number of bytes.
            The ior is 0 if it worked or -66 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE FILE-SIZE THROW D.  \ 5
                EXAMPLE CLOSE-FILE THROW

            See also: RESIZE-FILE, FILE-POSITION
            """
        ] =
            WithFile(-66, (state, file) => PushDoubleCell(state.Stack, (UInt128)file.Length), 2),

        ["FLUSH-FILE", """
            ( n -- ior )

            Saves anything that's been written to a file but hasn't been saved yet.
            The ior is 0 if it worked or -68 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE FLUSH-FILE THROW
                EXAMPLE CLOSE-FILE THROW

            Closing the file does this too, so you only need FLUSH-FILE if you keep it open.

            See also: CLOSE-FILE, WRITE-FILE
            """
        ] =
            WithFile(-68, (_, file) => file.Flush(), 0),

        ["REPOSITION-FILE", """
            ( ud n -- ior )

            Sets the position in a file where the next read or write will be.
            The position ud is a double-cell number of bytes from the start of the file.
            The ior is 0 if it worked or -73 if it didn't.

            This goes back to the start of a file, to read what was written:

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                PAD 80 EXAMPLE READ-FILE THROW PAD SWAP TYPE  \ Hello
                EXAMPLE CLOSE-FILE THROW

            See also: FILE-POSITION, FILE-SIZE
            """
        ] =
            Positioning(-73, (file, position) => file.Position = position),

        ["RESIZE-FILE", """
            ( ud n -- ior )

            Changes the size of a file.
            The size ud is a double-cell number of bytes.
            The ior is 0 if it worked or -74 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                2. EXAMPLE RESIZE-FILE THROW
                EXAMPLE FILE-SIZE THROW D.  \ 2
                EXAMPLE CLOSE-FILE THROW

            If the new size is smaller, the end of the file is lost.

            See also: FILE-SIZE, REPOSITION-FILE
            """
        ] =
            Positioning(-74, (file, size) => file.Resize(size)),

        ["READ-FILE", """
            ( addr u1 n -- u2 ior )

            Reads up to u1 characters from a file, and stores them in memory at addr.
            The number u2 is how many it read, which is less than u1 if it reached the end of the file.
            The ior is 0 if it worked or -70 if it didn't.

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                PAD 80 EXAMPLE READ-FILE THROW PAD SWAP TYPE  \ Hello
                EXAMPLE CLOSE-FILE THROW

            See also: READ-LINE, OPEN-FILE, WRITE-FILE
            """
        ] =
            Transferring(
                -70,
                (state, file, address, length) => {
                    var count = 0;
                    while (count < length && file.Read() is var code && code >= 0) {
                        state.Memory[address + count++] = code;
                    }

                    state.Stack.Push(count);
                },
                1
            ),

        ["READ-LINE", """
            ( addr u1 n -- u2 flag ior )

            Reads a line from a file, and stores it in memory at addr.

            It reads up to u1 characters, and leaves the rest of the line for next time if it's longer than that.
            The number u2 is how many characters it read, not including the end of the line.
            The flag is -1 if there was something to read, or 0 at the end of the file.
            The ior is 0 if it worked or -71 if it didn't.

            This prints every line of a file:

                : .LINES ( n -- )
                  {: file :}
                  BEGIN PAD 80 file READ-LINE THROW WHILE
                    PAD SWAP TYPE SPACE
                  REPEAT DROP ;
                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" One" EXAMPLE WRITE-LINE THROW
                S" Two" EXAMPLE WRITE-LINE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                EXAMPLE .LINES  \ One Two
                EXAMPLE CLOSE-FILE THROW

            In other Forths, the memory might need room for two more characters than u1.

            See also: READ-FILE, EACH-LINE, OPEN-FILE, WRITE-LINE
            """
        ] =
            Transferring(
                -71,
                (state, file, address, length) => {
                    var atEnd = length == 0 && file.Peek() < 0;
                    var count = 0;

                    while (count < length) {
                        var code = file.Read();
                        if (code is < 0 or '\n') {
                            atEnd = code < 0 && count == 0;
                            break;
                        }

                        if (code == '\r') {
                            if (file.Peek() == '\n') {
                                file.Read();
                            }

                            break;
                        }

                        state.Memory[address + count++] = code;
                    }

                    state.Stack.Push(count, Flag(!atEnd));
                },
                2
            ),

        ["WRITE-FILE", """
            ( addr u n -- ior )

            Writes a string to a file.
            The ior is 0 if it worked or -75 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE CLOSE-FILE THROW

            Use WRITE-LINE instead to end the line after the string.

            See also: WRITE-LINE, CREATE-FILE, READ-FILE
            """
        ] =
            Transferring(-75, (state, file, address, length) => file.Write(state.Memory.Span(address, length)), 0),

        ["WRITE-LINE", """
            ( addr u n -- ior )

            Writes a string to a file, and then ends the line.
            The ior is 0 if it worked or -76 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: WRITE-FILE, CREATE-FILE, READ-LINE
            """
        ] =
            Transferring(
                -76,
                (state, file, address, length) => {
                    file.Write(state.Memory.Span(address, length));
                    file.Write(['\n']);
                },
                0
            ),

        ["INCLUDE-FILE", """
            ( n -- )

            Runs the rest of a file that's already open as a Forth program, and then closes it.

                S" example.fth" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                EXAMPLE INCLUDE-FILE  \ 5

            To run a file from the start, INCLUDED and INCLUDE are easier to use.

            See also: INCLUDED, INCLUDE, OPEN-FILE
            """
        ] =
            Take((state, id) =>
                state.TryGetFile(id, out var file) && file is StreamFid { Path: string path }
                    ? Interpreter.IncludeFile(state, id, path)
                    : new Error(Errors.FileError, "Invalid file.")),

        ["INCLUDED", """
            ( addr u -- )

            Runs the Forth program in the file with the name in the string.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.fth" INCLUDED  \ 5

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            If the file isn't in either, it looks for a package, as REQUIRE does.
            It throws exception -38 if it can't find the file.

            See also: INCLUDE, REQUIRED, EVALUATE
            """
        ] =
            Text(Interpreter.Include),

        ["INCLUDE", """
            ( "name" -- )

            Runs the Forth program in the file whose name follows it.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                INCLUDE example.fth  \ 5

            The name ends at the next space, so use INCLUDED for a file with a space in its name.

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            If the file isn't in either, it looks for a package, as REQUIRE does.
            It throws exception -38 if it can't find the file.

            See also: INCLUDED, REQUIRE
            """
        ] =
            new(state => {
                var path = state.Tokens.Next().ToString();
                return path.Length == 0 ? Errors.Name() : Interpreter.Include(state, path);
            }),

        ["REQUIRED", """
            ( addr u -- )

            Runs the Forth program in the file with the name in the string, unless it's already been run.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.fth" REQUIRED  \ 5
                S" example.fth" REQUIRED

            If several files need the words in another one, they can all use REQUIRED and it will only run once.
            It looks for packages too, as REQUIRE does.
            It throws exception -38 if it can't find the file.

            See also: REQUIRE, INCLUDED
            """
        ] =
            Text(Require),

        ["REQUIRE", """
            ( "name" -- )

            Runs the Forth program in the file whose name follows it, unless it's already been run.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                REQUIRE example.fth  \ 5
                REQUIRE example.fth

            If several files need the words in another one, they can all use REQUIRE and it will only run once.
            The name ends at the next space, so use REQUIRED for a file with a space in its name.

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            If the file isn't in either, it looks for a package, which is a folder of Forth that ians-forth --get fetched.
            A package's name, such as sqlite, loads its main file, sqlite/sqlite.fth, and a path such as sqlite/extras.fth loads another file in it.
            It looks in the packages folder beside the program's project.fth first, and then in your own packages folder.
            A package loads with only FORTH in the search order, new words going into FORTH, and BASE in decimal, and all three go back to how they were afterwards.

            It throws exception -38 if it can't find the file, and -277 if a package needs a newer version of Ian's Forth.

            See also: REQUIRED, INCLUDE, DEPENDS, PACKAGE
            """
        ] =
            new(state => {
                var path = state.Tokens.Next().ToString();
                return path.Length == 0 ? Errors.Name() : Require(state, path);
            }),
    };

    private static Result Require(State state, string path) =>
        Interpreter.Resolve(state, path) is { } found && state.Included.Contains(Interpreter.Key(found.Path, found.Bundled))
            ? Result.Ok
            : Interpreter.Include(state, path);

    private static Word Opening(FileMode mode, long failure) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var method = stateStack.Pop();
        var access = (method & ~Binary) switch {
            WriteOnly => FileAccess.Write,
            ReadWrite => FileAccess.ReadWrite,
            _ => mode == FileMode.Create ? FileAccess.ReadWrite : FileAccess.Read,
        };

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        var name = ReadText(state, address, length).ToString();
        try {
            if (state.Bundle?.EmbeddedFile(name) is string embedded) {
                if (mode == FileMode.Open && access == FileAccess.Read) {
                    stateStack.Push(state.OpenFile(new StreamFid(state.Bundle.Open(embedded), (method & Binary) != 0, Path.GetFullPath(name))), 0);
                }
                else {
                    stateStack.Push(0, failure);
                }

                return Result.Ok;
            }

            var stream = new FileStream(name, mode, access, FileShare.ReadWrite | FileShare.Delete);
            stateStack.Push(state.OpenFile(new StreamFid(stream, (method & Binary) != 0, stream.Name)), 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            stateStack.Push(0, failure);
        }

        return Result.Ok;
    });

    [Inline]
    private static Word WithFile(long failure, Action<State, Fid> action, int results) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        if (state.TryGetFile(state.Stack.Pop(), out var file)) {
            try {
                action(state, file);
                state.Stack.Push(0);
                return Result.Ok;
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException) {
            }
        }

        for (var i = 0; i < results; i++) {
            state.Stack.Push(0);
        }

        state.Stack.Push(failure);
        return Result.Ok;
    });

    [Inline]
    private static Word Positioning(long failure, Action<Fid, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var id = stateStack.Pop();
        var high = stateStack.Pop();
        var position = DoubleCell(stateStack.Pop(), high);

        stateStack.Push(Attempt(
            () => {
                if (!state.TryGetFile(id, out var file) || position > long.MaxValue) {
                    throw new IOException();
                }

                action(file, (long)position);
            },
            failure
        ));

        return Result.Ok;
    });

    [Inline]
    private static Word Transferring(long failure, Action<State, Fid, long, int> transfer, int results) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var id = stateStack.Pop();
        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        if (state.TryGetFile(id, out var file)) {
            var depth = stateStack.Count;
            try {
                transfer(state, file, address, length);
                stateStack.Push(0);
                return Result.Ok;
            }
            catch (Interruption interruption) {
                return interruption.Error;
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
}
