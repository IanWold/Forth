namespace Forth;

internal static partial class Words {
    private const long ReadOnly = 0;
    private const long WriteOnly = 1;
    private const long ReadWrite = 2;
    private const long Binary = 4;

    private static WordSet FileWords() => new("Files") {
        // File access
        ["R/O", """
            ( -- fam )

            Leaves the number that tells OPEN-FILE to open a file for reading only.

                S" missing.txt" R/O OPEN-FILE . DROP  \ -69

            See also: W/O, R/W, OPEN-FILE
            """
        ] =
            Constant(ReadOnly),

        ["W/O", """
            ( -- fam )

            Leaves the number that tells OPEN-FILE or CREATE-FILE to open a file for writing only.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, R/W, CREATE-FILE, OPEN-FILE
            """
        ] =
            Constant(WriteOnly),

        ["R/W", """
            ( -- fam )

            Leaves the number that tells OPEN-FILE or CREATE-FILE to open a file for both reading and writing.

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, W/O, OPEN-FILE, CREATE-FILE
            """
        ] =
            Constant(ReadWrite),

        ["BIN", """
            ( fam1 -- fam2 )

            Goes after R/O, W/O or R/W to open a file as bytes instead of text.

            Without BIN, Ian's Forth reads and writes files as UTF-8 text, where a character such as é takes two bytes.
            Bytes that aren't UTF-8 read as U+FFFD, the replacement character, one for each broken sequence.
            With BIN, each character it reads is one byte, from 0 to 255, and each character it writes becomes one byte.
            Writing a character above 255 to it throws exception -12 and writes nothing, so turn text into bytes with >UTF8 or >UTF16 first.

            This shows the two bytes that make up é:

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" é" EXAMPLE WRITE-FILE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.txt" R/O BIN OPEN-FILE THROW TO EXAMPLE
                PAD 80 EXAMPLE READ-FILE THROW .  \ 2
                PAD C@ . PAD CHAR+ C@ .  \ 195 169
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, W/O, R/W, OPEN-FILE, >UTF8
            """
        ] =
            Operator(a => a | Binary),

        ["CREATE-FILE", """
            ( addr u fam -- fileid ior )

            Makes a new file with the name in the string, and opens it.
            If there's already a file with that name, everything in it is deleted.

            The access method fam says what you want to do with the file, and comes from R/O, W/O or R/W.
            It leaves a file id, fileid, that stands for the file, to use with the other file words.
            The ior is 0 if it worked or -63 if it didn't, so you can use THROW after it.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            Under FILE-SYSTEM-EXECUTE, it makes the file in that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            See also: OPEN-FILE, CLOSE-FILE, WRITE-FILE, WRITE-LINE, THROW
            """,
            Lifetime.Caller("The file id", "CLOSE-FILE")
        ] =
            Opening(FileMode.Create, -63),
        ["CREATE-FILE-EXECUTE", """
            ( i*x addr u fam xt -- j*x )

            Makes a new file with the name in the string and opens it, as CREATE-FILE does, runs the word with the execution token xt with the file id on top of the stack, and closes the file when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).

                : GREET ( fileid -- )  S" Hello" ROT WRITE-LINE THROW ;
                S" made.txt" W/O ' GREET CREATE-FILE-EXECUTE
                S" made.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello

            It throws CREATE-FILE's ior if it can't make the file.
            It closes the file as CLOSE-LATER does in a SCOPE-EXECUTE, so a close that fails is reported as SCOPE-EXECUTE reports any release.

            CREATE-FILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CREATE-FILE, OPEN-FILE-EXECUTE, CLOSE-LATER, SCOPE-EXECUTE
            """
        ] =
            Scoped("CREATE-FILE", Releasing("CREATE-FILE-EXECUTE", "CLOSE-FILE")),

        ["OPEN-FILE", """
            ( addr u fam -- fileid ior )

            Opens the file with the name in the string.

            The access method fam says what you want to do with the file, and comes from R/O, W/O or R/W.
            It leaves a file id, fileid, that stands for the file, to use with the other file words.
            The ior is 0 if it worked or -69 if it didn't, so you can use THROW after it.

            This makes a file, then opens it and prints its first line:

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.txt" R/O OPEN-FILE THROW TO EXAMPLE
                PAD 80 EXAMPLE READ-LINE THROW DROP PAD SWAP TYPE  \ Hello
                EXAMPLE CLOSE-FILE THROW

            Under FILE-SYSTEM-EXECUTE, it opens the file in that file system instead of the disk, and only DISK and MEMORY-SYSTEM let it open a file with W/O or R/W.

            See also: CREATE-FILE, CLOSE-FILE, READ-LINE, READ-FILE, THROW
            """,
            Lifetime.Caller("The file id", "CLOSE-FILE")
        ] =
            Opening(FileMode.Open, -69),
        ["OPEN-FILE-EXECUTE", """
            ( i*x addr u fam xt -- j*x )

            Opens the file with the name in the string, as OPEN-FILE does, runs the word with the execution token xt with the file id on top of the stack, and closes the file when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).

                S" Hello" S" greeting.txt" SPIT-FILE
                : FIRST-LINE ( fileid -- )  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
                S" greeting.txt" R/O ' FIRST-LINE OPEN-FILE-EXECUTE  \ Hello

            It throws OPEN-FILE's ior if it can't open the file.
            It closes the file as CLOSE-LATER does in a SCOPE-EXECUTE, so a close that fails is reported as SCOPE-EXECUTE reports any release.

            OPEN-FILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-FILE, CREATE-FILE-EXECUTE, CLOSE-LATER, SCOPE-EXECUTE
            """
        ] =
            Scoped("OPEN-FILE", Releasing("OPEN-FILE-EXECUTE", "CLOSE-FILE")),

        ["CLOSE-FILE", """
            ( fileid -- ior )

            Closes a file that was opened by OPEN-FILE or CREATE-FILE.
            The ior is 0 if it worked or -62 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            What you write to a file might not be saved until you close it.

            It's the selector of CLOSER, so it also closes a file id made in Forth, and then gives back its value, so don't FREE it afterwards.

            See also: OPEN-FILE, CREATE-FILE, FLUSH-FILE, CLOSER
            """,
            Waiting.When("When fileid is a pipe, it waits for the command to finish.")
        ] =
            Take((state, id) => {
                try {
                    state.Stack.Push(state.CloseFile(id) ? 0 : -62);
                }
                catch (Refusal refusal) {
                    state.Stack.Push(refusal.Error.Code);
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

            Under FILE-SYSTEM-EXECUTE, it deletes the file from that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            See also: CREATE-FILE, RENAME-FILE, FILE-STATUS
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(() => state.FileSystem.Delete(name), -64));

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

            Under FILE-SYSTEM-EXECUTE, it renames the file in that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            See also: DELETE-FILE, FILE-STATUS
            """
        ] =
            Regions((state, from, fromLength, to, toLength) => {
                var source = ReadText(state, from, fromLength).ToString();
                var target = ReadText(state, to, toLength).ToString();

                state.Stack.Push(Attempt(() => state.FileSystem.Rename(source, target), -72));

                return Result.Ok;
            }),

        ["FILE-STATUS", """
            ( addr u -- x ior )

            Tests whether there's a file or folder with the name in the string.
            The ior is 0 if there is, or -67 if there isn't.

                S" missing.txt" FILE-STATUS . DROP  \ -67

            The item x is always 0 in Ian's Forth.
            Other Forths might use it for information about the file.

            Under FILE-SYSTEM-EXECUTE, it looks in that file system instead of the disk.

            See also: FILE-EXISTS?, DIR-EXISTS?, OPEN-FILE, DELETE-FILE
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(0, state.FileSystem.Status(name) == PathKind.None ? -67 : 0);
                }
                catch (Refusal refusal) {
                    state.Stack.Push(0, refusal.Error.Code);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(0, -67);
                }

                return Result.Ok;
            }),

        ["FILE-EXISTS?", """
            ( addr u -- flag )

            Leaves true if there's a file with the name in the string, or false if there isn't.

                S" todo.txt" FILE-EXISTS? .  \ 0
                S" Buy milk" S" todo.txt" SPIT-FILE
                S" todo.txt" FILE-EXISTS? .  \ -1

            It leaves false for a folder, so use DIR-EXISTS? to test for a folder, or FILE-STATUS to test for either.

            Under FILE-SYSTEM-EXECUTE, it looks in that file system instead of the disk.

            FILE-EXISTS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIR-EXISTS?, FILE-STATUS
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(Flag(state.FileSystem.Kind(name) == PathKind.File));
                    return Result.Ok;
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
            }),

        ["COPY-FILE", """
            ( addr1 u1 addr2 u2 -- ior )

            Copies the file named by the first string to a file named by the second.
            The ior is 0 if it worked or -283 if it didn't.

                S" Hello" S" original.txt" SPIT-FILE
                S" original.txt" S" copy.txt" COPY-FILE .  \ 0
                S" copy.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello

            It takes the names in the same order as RENAME-FILE.
            If there's already a file with the second name, the copy replaces it.
            The copy gets the same permissions as the file, as FILE-MODE gives them.

            Under FILE-SYSTEM-EXECUTE, it copies the file within that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            COPY-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COPY-FID, RENAME-FILE, DELETE-FILE, FILE-MODE
            """
        ] =
            Regions((state, from, fromLength, to, toLength) => {
                var source = ReadText(state, from, fromLength).ToString();
                var target = ReadText(state, to, toLength).ToString();

                try {
                    state.FileSystem.Copy(source, target);
                    state.Stack.Push(0);
                }
                catch (Refusal refusal) {
                    state.Stack.Push(refusal.Error.Code);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(Errors.CopyFileFailed);
                }

                return Result.Ok;
            }),

        ["FILE-MODIFIED", """
            ( addr u -- n ior )

            Leaves the time when the file with the name in the string last changed, as Unix time, which NOW leaves too.
            The ior is 0 if it worked or -285 if it didn't.

                S" Hello" S" fresh.txt" SPIT-FILE
                NOW S" fresh.txt" FILE-MODIFIED THROW - 60 < .  \ -1

            With it, a program can do its work again only when a file has changed since it last looked, as make does.
            It works on folders too, which change when a file in them is made, deleted or renamed.

            It leaves -285 under FILE-SYSTEM-EXECUTE with any file system but DISK.

            FILE-MODIFIED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NOW, TIME>S, FILE-STATUS
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(state.FileSystem.Modified(name), 0);
                    return Result.Ok;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }

                state.Stack.Push(0, Errors.FileModifiedFailed);

                return Result.Ok;
            }),

        ["FILE-MODE", """
            ( addr u -- u2 ior )

            Leaves the permissions of the file with the name in the string, as the number that chmod takes.
            The ior is 0 if it worked or -286 if it didn't.

                S" echo Hello" S" hello.sh" SPIT-FILE
                8 BASE !  644 S" hello.sh" SET-FILE-MODE THROW
                S" hello.sh" FILE-MODE THROW .  DECIMAL  \ 644

            The number is usually written in octal, which is base 8, as there.
            Its three digits are for the file's owner, then the owner's group, then everyone else, and each adds up 4 to read the file, 2 to write it and 1 to run it.
            So 644 lets the owner read and write the file, and everyone else only read it.

            On Windows, files only have a read-only setting, so it leaves 444 in octal for a read-only file and 666 for any other.

            It leaves -286 under FILE-SYSTEM-EXECUTE with any file system but DISK.

            FILE-MODE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-FILE-MODE, FILE-STATUS, BASE
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(state.FileSystem.Mode(name), 0);
                    return Result.Ok;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }

                state.Stack.Push(0, Errors.FileModeFailed);

                return Result.Ok;
            }),

        ["SET-FILE-MODE", """
            ( u addr u2 -- ior )

            Sets the permissions of the file named by the string to u, as chmod does.
            The ior is 0 if it worked or -287 if it didn't.

                S" echo Hello" S" hello.sh" SPIT-FILE
                8 BASE !  755 S" hello.sh" SET-FILE-MODE .  DECIMAL  \ 0
                S" ./hello.sh" SYSTEM  \ Hello

            That turns a script a program wrote into one that can run, as 755 lets everyone read and run it, and only the owner change it.
            FILE-MODE explains the number.
            Only the owner of the file can change its permissions.
            The ior is -287 if u isn't from 0 to 7777 in octal.

            On Windows, files only have a read-only setting, so it makes the file read-only when u doesn't let the owner write to it, and lets anyone write to it otherwise.

            It leaves -287 under FILE-SYSTEM-EXECUTE with any file system but DISK.

            SET-FILE-MODE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-MODE, SYSTEM, BASE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var valid = TryPopRegion(state, out var address, out var length);
                var mode = stateStack.Pop();

                if (!valid) {
                    return Errors.Range();
                }

                var name = ReadText(state, address, length).ToString();

                stateStack.Push(Attempt(() => state.FileSystem.SetMode(name, mode), Errors.SetFileModeFailed));

                return Result.Ok;
            }),

        ["FILE-POSITION", """
            ( fileid -- ud ior )

            Leaves the position in a file where the next read or write will be.
            It's a double-cell number of bytes from the start of the file.
            The ior is 0 if it worked or -65 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE FILE-POSITION THROW D.  \ 5
                EXAMPLE CLOSE-FILE THROW

            It's a selector of SEEKER, so it also works on a file id made in Forth.

            See also: REPOSITION-FILE, FILE-SIZE, SEEKER
            """
        ] =
            WithFile(-65, (state, file) => PushDoubleCell(state.Stack, (UInt128)file.Position), 2),

        ["FILE-SIZE", """
            ( fileid -- ud ior )

            Leaves the size of a file.
            It's a double-cell number of bytes.
            The ior is 0 if it worked or -66 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE FILE-SIZE THROW D.  \ 5
                EXAMPLE CLOSE-FILE THROW

            It's a selector of SEEKER, so it also works on a file id made in Forth.

            See also: RESIZE-FILE, FILE-POSITION, SEEKER
            """
        ] =
            WithFile(-66, (state, file) => PushDoubleCell(state.Stack, (UInt128)file.Length), 2),

        ["FLUSH-FILE", """
            ( fileid -- ior )

            Saves anything that's been written to a file but hasn't been saved yet.
            The ior is 0 if it worked or -68 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE FLUSH-FILE THROW
                EXAMPLE CLOSE-FILE THROW

            Closing the file does this too, so you only need FLUSH-FILE if you keep it open.

            It's a selector of WRITER, so it also works on a file id made in Forth.

            See also: CLOSE-FILE, WRITE-FILE, WRITER
            """
        ] =
            WithFile(-68, (_, file) => file.Flush(), 0),

        ["REPOSITION-FILE", """
            ( ud fileid -- ior )

            Sets the position in a file where the next read or write will be.
            The position ud is a double-cell number of bytes from the start of the file.
            The ior is 0 if it worked or -73 if it didn't.

            This goes back to the start of a file, to read what was written:

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                PAD 80 EXAMPLE READ-FILE THROW PAD SWAP TYPE  \ Hello
                EXAMPLE CLOSE-FILE THROW

            It's a selector of SEEKER, so it also works on a file id made in Forth.

            See also: FILE-POSITION, FILE-SIZE, SEEKER
            """
        ] =
            Positioning(-73, (file, position) => file.Position = position),

        ["RESIZE-FILE", """
            ( ud fileid -- ior )

            Changes the size of a file.
            The size ud is a double-cell number of bytes.
            The ior is 0 if it worked or -74 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                2. EXAMPLE RESIZE-FILE THROW
                EXAMPLE FILE-SIZE THROW D.  \ 2
                EXAMPLE CLOSE-FILE THROW

            If the new size is smaller, the end of the file is lost.

            It's a selector of SEEKER, so it also works on a file id made in Forth.

            See also: FILE-SIZE, REPOSITION-FILE, SEEKER
            """
        ] =
            Positioning(-74, (file, size) => file.Resize(size)),

        ["READ-FILE", """
            ( addr u1 fileid -- u2 ior )

            Reads up to u1 characters from a file, and stores them in memory at addr.
            The number u2 is how many it read, which is less than u1 if it reached the end of the file.
            The ior is 0 if it worked or -70 if it didn't.

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                PAD 80 EXAMPLE READ-FILE THROW PAD SWAP TYPE  \ Hello
                EXAMPLE CLOSE-FILE THROW

            In a file opened without BIN, bytes that aren't UTF-8 read as U+FFFD, the replacement character.

            It's the selector of READER, so it also reads a file id made in Forth.

            See also: READ-LINE, OPEN-FILE, WRITE-FILE, READER
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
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
            ( addr u1 fileid -- u2 flag ior )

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
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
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
            ( addr u fileid -- ior )

            Writes a string to a file.
            The ior is 0 if it worked or -75 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE CLOSE-FILE THROW

            Use WRITE-LINE instead to end the line after the string.
            In a file opened with BIN, each character is a byte, and one above 255 throws exception -12 before anything is written.

            It's a selector of WRITER, so it also writes to a file id made in Forth.

            See also: WRITE-LINE, CREATE-FILE, READ-FILE, WRITER
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            Transferring(-75, (state, file, address, length) => file.Write(state.Memory.Span(address, length)), 0),

        ["WRITE-LINE", """
            ( addr u fileid -- ior )

            Writes a string to a file, and then ends the line.
            The ior is 0 if it worked or -76 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            In a file opened with BIN, each character is a byte, and one above 255 throws exception -12 before anything is written.

            See also: WRITE-FILE, CREATE-FILE, READ-LINE
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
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
            ( i*x fileid -- j*x )

            Runs the rest of a file that's already open as a Forth program, and then closes it.

                S" example.fth" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                EXAMPLE INCLUDE-FILE  \ 5

            To run a file from the start, INCLUDED and INCLUDE are easier to use.

            See also: INCLUDED, INCLUDE, OPEN-FILE
            """,
            Waiting.When("If another task is still loading the same file, it waits until that's done.")
        ] =
            Take((state, id) =>
                state.TryGetFile(id, out var file) && file is StreamFid { Path: string path }
                    ? Interpreter.IncludeFile(state, id, path)
                    : new Error(Errors.FileError, "Invalid file.")),

        ["INCLUDED", """
            ( i*x addr u -- j*x )

            Runs the Forth program in the file with the name in the string.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.fth" INCLUDED  \ 5

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            It always loads a file, so S" sqlite" INCLUDED loads a file named sqlite, where REQUIRED loads the package of that name.
            It throws exception -38 if it can't find the file.

            Under FILE-SYSTEM-EXECUTE, it looks for the file in that file system instead of the disk.

            See also: INCLUDE, REQUIRED, EVALUATE
            """,
            Waiting.When("If another task is still loading the same file, it waits until that's done.")
        ] =
            Text(Interpreter.Include),

        ["INCLUDE", """
            ( i*x "name" -- j*x )

            Runs the Forth program in the file whose name follows it.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                INCLUDE example.fth  \ 5

            The name ends at the next space, so use INCLUDED for a file with a space in its name.

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            It always loads a file, so INCLUDE sqlite loads a file named sqlite, where REQUIRE loads the package of that name.
            It throws exception -38 if it can't find the file.

            Under FILE-SYSTEM-EXECUTE, it looks for the file in that file system instead of the disk.

            See also: INCLUDED, REQUIRE
            """,
            Waiting.When("If another task is still loading the same file, it waits until that's done.")
        ] =
            new(state => {
                var path = state.Tokens.Next().ToString();
                return path.Length == 0 ? Errors.Name() : Interpreter.Include(state, path);
            }),

        ["REQUIRED", """
            ( i*x addr u -- i*x )

            Runs the Forth program in the file with the name in the string, unless it's already been run.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.fth" REQUIRED  \ 5
                S" example.fth" REQUIRED

            If several files need the words in another one, they can all use REQUIRED and it will only run once.
            It looks for packages too, as REQUIRE does.
            It throws exception -38 if it can't find the file.

            Under FILE-SYSTEM-EXECUTE, it looks for the file in that file system instead of the disk, but packages still come from the disk.

            See also: REQUIRE, INCLUDED
            """,
            Waiting.When("If another task is still loading the same file or package, it waits until that's done, so it's loaded once and both tasks have its words.")
        ] =
            Text(Require),

        ["REQUIRE", """
            ( i*x "name" -- i*x )

            Runs the Forth program in the file whose name follows it, unless it's already been run.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                REQUIRE example.fth  \ 5
                REQUIRE example.fth

            If several files need the words in another one, they can all use REQUIRE and it will only run once.
            The name ends at the next space, so use REQUIRED for a file with a space in its name.

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            A name with only lowercase letters, digits and hyphens, such as sqlite, is always a package, which is a folder of Forth that ians-forth --get fetched, and never a file.
            It loads the package's main file, which MAIN in the package's project.fth names, or sqlite.fth, and a path such as sqlite/extras.fth loads another file in the package.
            To load a file with a name like a package's, start it with ./, as in REQUIRE ./sqlite.

            In a project, the name has to be one that DEPENDS in the program's project.fth gives a package, and in a package's files, one that the package's own project.fth gives.
            Outside a project, your own packages folder works the same way.
            The first time it loads a package, it checks the package's files against the hash in project.lock.

            A package compiles against the built-in words, so nothing the program defined before REQUIRE changes what its code means.
            While it loads, FORTH has only the words Ian's Forth starts with, BASE is decimal, the stack is empty, and no interface or implementation is open, and all of those go back to how they were afterwards.
            Its words go in a word list named for the package, which REQUIRE adds to the search order just after FORTH, so the program's own words come first.
            Each task has its own search order, so this is the running task's, and a task that was already running when another loaded the package REQUIREs it too, which adds the word list without loading the package again.
            It warns about each word of the package's that has the same name as a word in another word list in the search order, since one of them hides the other.

            It throws exception -38 if it can't find the file or the package, -37 if a package's files don't match project.lock, -277 if a package needs a newer version of Ian's Forth, and -22 if a package leaves anything on the stack.

            Under FILE-SYSTEM-EXECUTE, it looks for the file in that file system instead of the disk, but packages still come from the disk.

            See also: REQUIRED, INCLUDE, DEPENDS, PACKAGE, PACKAGE-PATH
            """,
            Waiting.When("If another task is still loading the same file or package, it waits until that's done, so it's loaded once and both tasks have its words.")
        ] =
            new(state => {
                var path = state.Tokens.Next().ToString();
                return path.Length == 0 ? Errors.Name() : Require(state, path);
            }),

        // Whole files
        ["SLURP-FILE", """
            ( addr1 u1 -- addr2 u2 )

            Reads the whole file with the name in the string, and leaves what's in it as a string.

                S\" One\nTwo\n" S" example.txt" SPIT-FILE
                S" example.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ One
                \ Two

            It reads the file as UTF-8 text, as READ-FILE does when the file was opened without BIN, so bytes that aren't UTF-8 read as U+FFFD, the replacement character.
            It throws exception -38 if there's no file with that name, -37 if it can't read it, or -59 if it holds more than 16,777,216 characters, the most a string can hold.

            Under FILE-SYSTEM-EXECUTE, it reads the file from that file system instead of the disk.

            SLURP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SPIT-FILE, SLURP-FID, EACH-LINE, FREE
            """,
            Lifetime.Caller("The string", "FREE")
        ] =
            Text((state, name) => Reading(state, name, file => Slurp(state, file))),

        ["SPIT-FILE", """
            ( addr1 u1 addr2 u2 -- )

            Writes the first string to the file named by the second, replacing everything that was in it.
            If there's no file with that name, it makes one.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello

            It writes the string as UTF-8 text.
            It doesn't add a line break at the end, so put one in the string with S\" if you want one.
            It throws exception -37 if it can't write the file.

            Under FILE-SYSTEM-EXECUTE, it writes the file to that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            SPIT-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SLURP-FILE, WRITE-FILE, CREATE-FILE
            """
        ] =
            Regions((state, text, length, address, nameLength) => {
                var name = ReadText(state, address, nameLength).ToString();

                try {
                    using var stream = state.FileSystem.Create(name, FileMode.Create, FileAccess.Write);
                    new StreamFid(stream, binary: false).Write(state.Memory.Span(text, length));

                    return Result.Ok;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return new Error(Errors.FileError, $"Unable to write {name}: {exception.Message}");
                }
            }),

        ["SLURP-FID", """
            ( fileid -- addr u )

            Reads the rest of an open file, and leaves it as a string.
            The file id fileid comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE SLURP-FID  2DUP TYPE  DROP FREE THROW  \ Hello
                EXAMPLE CLOSE-FILE THROW

            STDIN SLURP-FID reads everything that's piped into Ian's Forth.
            It reads text, or bytes if the file was opened with BIN.
            It throws exception -37 if it can't read the file.

            SLURP-FID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SLURP-FILE, EACH-LINE, STDIN, FREE
            """,
            Lifetime.Caller("The string", "FREE"),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                try {
                    return Slurp(state, file);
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
            }),

        ["EACH-LINE", """
            ( fileid xt -- )

            Reads the rest of an open file a line at a time, and runs the word with the execution token xt on each line.
            The file id fileid comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.
            The word gets the line as a string, without the end of the line, so it takes ( addr u -- ).

                S\" One\nTwo\n" S" example.txt" SPIT-FILE
                : .LINE ( addr u -- )  TYPE ." !" SPACE ;
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE ' .LINE EACH-LINE  \ One! Two!
                EXAMPLE CLOSE-FILE THROW

            In a definition, a quotation can be the word, right where it's used:

                : .LINES ( n -- )  [: TYPE ." ?" SPACE ;] EACH-LINE ;
                S" example.txt" R/O OPEN-FILE THROW TO EXAMPLE
                EXAMPLE .LINES  \ One? Two?
                EXAMPLE CLOSE-FILE THROW

            The word can also use what's under the string on the stack, so this counts the lines that are piped into Ian's Forth:

                : COUNT-LINE ( n1 addr u -- n2 )  2DROP 1+ ;
                : COUNT-LINES ( -- n )  0 STDIN ['] COUNT-LINE EACH-LINE ;

            When you run ians-forth count.fth < notes.txt, and count.fth uses COUNT-LINES ., it prints how many lines notes.txt has.

            Copy it with MOVE if you need it for longer.
            It throws exception -37 if it can't read the file.

            EACH-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-LINE, SLURP-FID, STDIN, MOVE
            """,
            Lifetime.Owner("The string", "EACH-LINE's", "the word finishes, since EACH-LINE uses the same memory for the next line"),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var token = stateStack.Pop();
                var id = stateStack.Pop();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                if (!state.TryGetFile(id, out var file)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                var memory = state.Memory;
                var capacity = 256L;

                memory.TryAllocate(capacity, out var line);

                try {
                    var code = file.Read();

                    while (code >= 0) {
                        var length = 0L;

                        for (; code is >= 0 and not ('\n' or '\r'); code = file.Read()) {
                            if (length == capacity && !memory.TryResize(line, capacity *= 2)) {
                                return capacity > Memory.Limit ? Errors.TooLong() : Errors.Thrown(-59);
                            }

                            memory[line + length++] = code;
                        }

                        if (code == '\r' && file.Peek() == '\n') {
                            file.Read();
                        }

                        stateStack.Push(line, length);

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }

                        if (code >= 0) {
                            code = file.Read();
                        }
                    }

                    return Result.Ok;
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
                finally {
                    memory.TryFree(line);
                }
            }),

        ["S>FILE", """
            ( addr u -- fileid )

            Leaves a file id, fileid, for a file that reads a copy of the string, so the words that read files read the string too.

                S\" name,born\nAda,1815\nGrace,1906\n" S>FILE VALUE PEOPLE
                : .ROW ( addr1 u1 addr2 u2 2 -- )  DROP 2SWAP TYPE ." : " TYPE CR ;
                PEOPLE ' .ROW EACH-ROW
                \ name: born
                \ Ada: 1815
                \ Grace: 1906
                PEOPLE CLOSE-FILE THROW

            It works with READ-LINE, READ-FILE, EACH-LINE, EACH-ROW, SLURP-FID, COPY-FID and OPEN-GUNZIP, so they read text from HTTP-GET or SH-GET as they read a file.
            FILE-POSITION, REPOSITION-FILE and FILE-SIZE count characters, from 0 at the start of the string.
            It gives the characters as they are, so it reads text, and the bytes from HEX> or BASE64>, alike.
            Writing to it fails with the usual ior, and INCLUDE-FILE throws exception -37, so use EVALUATE to run a string instead.
            Since it reads a copy, the string can change or be given back with FREE straight away.
            CLOSE-FILE gives back the copy.

            S>FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $>FILE, EACH-LINE, EACH-ROW, READ-LINE, CLOSE-FILE
            """,
            Lifetime.Caller("The file id", "CLOSE-FILE")
        ] =
            Region((state, address, length) => {
                state.Stack.Push(state.OpenFile(new StringFid(state.Memory.Span(address, length).ToArray())));

                return Result.Ok;
            }),
        ["S>FILE-EXECUTE", """
            ( i*x addr u xt -- j*x )

            Makes a file id that reads a copy of the string, as S>FILE does, runs the word with the execution token xt with the file id on top of the stack, and closes it when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).

                : .LINES ( fileid -- )  [: TYPE ." !" SPACE ;] EACH-LINE ;
                S\" one\ntwo" ' .LINES S>FILE-EXECUTE  \ one! two!

            S>FILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>FILE, $>FILE-EXECUTE, CLOSE-LATER, SCOPE-EXECUTE
            """
        ] =
            Scoped("S>FILE", Releasing("S>FILE-EXECUTE", "CLOSE-FILE"), ior: false),

        ["$>FILE", """
            ( $addr -- fileid )

            Leaves a file id, fileid, for a file that adds what's written to it to the end of the string in the variable at $addr, as $+! does.

                VARIABLE REPORT
                REPORT $>FILE VALUE OUT
                S" one" OUT WRITE-LINE THROW
                S" two" OUT WRITE-LINE THROW
                OUT CLOSE-FILE THROW
                REPORT $@ TYPE
                \ one
                \ two

            Words that print go into the string when OUTFILE-EXECUTE sends them there:

                VARIABLE CSV-TEXT
                : .PERSON ( addr1 u1 addr2 u2 -- )  2SWAP .QUOTED-CSV  CSV-SEPARATOR EMIT  .QUOTED-CSV CR ;
                : .PEOPLE ( -- )  S" Hopper, Grace" S" 1906" .PERSON  S" Lovelace, Ada" S" 1815" .PERSON ;
                CSV-TEXT $>FILE VALUE CSV
                ' .PEOPLE CSV OUTFILE-EXECUTE  CSV CLOSE-FILE THROW
                CSV-TEXT $@ TYPE
                \ "Hopper, Grace","1906"
                \ "Lovelace, Ada","1815"

            It keeps the characters as they're written, so it works for text and bytes alike.
            CLOSE-FILE leaves the string in the variable, so give it back with $FREE when you've finished with it.
            Reading from it, or asking for its position or size, fails with the usual ior.

            $>FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>FILE, $+!, $@, $FREE, OUTFILE-EXECUTE, WRITE-FILE
            """,
            Lifetime.Caller("The file id", "CLOSE-FILE")
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var variable = state.Stack.Pop();

                if (!state.Memory.Contains(variable)) {
                    return Errors.Address();
                }

                if (GetStringBuffer(state, variable, out _, out _) is Error error) {
                    return error;
                }

                state.Stack.Push(state.OpenFile(new AppendFid(text => StoreString(state, variable, text.ToArray(), append: true))));

                return Result.Ok;
            }),
        ["$>FILE-EXECUTE", """
            ( i*x $addr xt -- j*x )

            Makes a file id that adds what's written to it to the string in the variable at $addr, as $>FILE does, runs the word with the execution token xt with the file id on top of the stack, and closes it when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).

                VARIABLE NOTES
                : JOT ( fileid -- )  S" first" ROT WRITE-LINE THROW ;
                NOTES ' JOT $>FILE-EXECUTE
                NOTES $@ TYPE  \ first

            Closing it leaves the string in the variable, so give it back with $FREE when you've finished with it.

            $>FILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $>FILE, S>FILE-EXECUTE, OUTFILE-EXECUTE, SCOPE-EXECUTE
            """
        ] =
            Scoped("$>FILE", Releasing("$>FILE-EXECUTE", "CLOSE-FILE"), ior: false),

        ["COPY-FID", """
            ( fileid1 fileid2 -- ior )

            Copies the rest of the open file fileid1 into the open file fileid2.
            The ior is 0 if it worked or -290 if it didn't.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE STDOUT COPY-FID THROW  \ Hello
                EXAMPLE CLOSE-FILE THROW

            Either file can be a socket, a pipe from OPEN-PIPE, or a string from S>FILE or $>FILE, so it saves a download to a file, or sends a file down a socket, without a loop.
            It copies characters as it reads them, so text stays text, and bytes stay as they are when both files were opened with BIN.
            Text copied into a file opened with BIN throws exception -12 when it comes to a character above 255.
            It doesn't close either file.

            COPY-FID isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: COPY-FILE, SLURP-FID, S>FILE, $>FILE, STDOUT
            """,
            Waiting.When("When either file is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var target = stateStack.Pop();
                var source = stateStack.Pop();

                if (!state.TryGetFile(source, out var from) || !state.TryGetFile(target, out var to)) {
                    stateStack.Push(Errors.CopyFidFailed);
                    return Result.Ok;
                }

                try {
                    if (from is StreamFid input && to is StreamFid output && input.Binary == output.Binary) {
                        var bytes = new byte[1 << 16];

                        for (var read = input.ReadBytes(bytes); read > 0; read = input.ReadBytes(bytes)) {
                            output.WriteBytes(bytes.AsSpan(0, read));
                        }
                    }
                    else {
                        var codes = new long[4096];
                        var ended = false;

                        while (!ended) {
                            var count = 0;

                            while (count < codes.Length) {
                                var code = from.Read();

                                if (code < 0) {
                                    ended = true;
                                    break;
                                }

                                codes[count++] = code;

                                if (from is StreamFid { Buffered: false } or ForthFid { Buffered: false }) {
                                    break;
                                }
                            }

                            if (count > 0) {
                                to.Write(codes.AsSpan(0, count));
                            }
                        }
                    }

                    stateStack.Push(0);
                }
                catch (Refusal refusal) {
                    stateStack.Push(refusal.Error.Code);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException) {
                    stateStack.Push(Errors.CopyFidFailed);
                }

                return Result.Ok;
            }),

        ["READER", """
            ( -- interface )

            An interface for reading, with READ-FILE as its selector.
            Every file id that can be read is a value of READER, and so is a value of an implementation of READER in Forth, which READ-LINE, EACH-LINE, SLURP-FID and the other words that read files then read too.

            This one reads another file and gives its text in capitals:

                BEGIN-IMPLEMENTATION SHOUTING
                    READER IMPLEMENTATION
                    : READ-FILE ( addr u1 fileid -- u2 ior )
                        {: addr u1 file :}  addr u1 file READ-FILE  OVER addr SWAP UPPER  addr SWAP MOVE ;
                END-IMPLEMENTATION
                S" quiet, please" S>FILE SHOUTING  SLURP-FID TYPE  \ QUIET, PLEASE

            The method stores up to u1 characters at addr, and leaves how many it stored, with 0 for the end of the file.
            It can store fewer than u1 and more the next time, so it suits text that arrives in pieces.
            The words that read the value ask for a few thousand characters at a time, and keep what they don't use yet for the next read.
            A nonzero ior from the method comes out of READ-FILE and READ-LINE as their ior, and words without one, such as EACH-LINE, throw it.

            READER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-FILE, WRITER, CLOSER, SEEKER, IMPLEMENTATION
            """
        ] =
            Interface.Reader,

        ["WRITER", """
            ( -- interface )

            An interface for writing, with WRITE-FILE and FLUSH-FILE as its selectors.
            Every file id that can be written to is a value of WRITER, and so is a value of an implementation of WRITER in Forth, which WRITE-LINE, OUTFILE-EXECUTE, LOG-FID and the other words that write to files then write to too.

            This one writes to another file in capitals:

                BEGIN-IMPLEMENTATION LOUD
                    WRITER IMPLEMENTATION
                    : WRITE-FILE ( addr u fileid -- ior )  >R UPPER R> WRITE-FILE ;
                    : FLUSH-FILE ( fileid -- ior )  FLUSH-FILE ;
                END-IMPLEMENTATION
                : GREET ( -- )  ." Hello, world" CR ;
                ' GREET  STDOUT LOUD  OUTFILE-EXECUTE  \ HELLO, WORLD

            The WRITE-FILE method writes the u characters at addr, and leaves an ior.
            A nonzero ior from either method comes out of WRITE-FILE, WRITE-LINE and FLUSH-FILE as their ior, and words without one, such as OUTFILE-EXECUTE, throw it.

            WRITER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: WRITE-FILE, FLUSH-FILE, READER, CLOSER, OUTFILE-EXECUTE
            """
        ] =
            Interface.Writer,

        ["CLOSER", """
            ( -- interface )

            An interface for closing, with CLOSE-FILE as its selector.
            Every file id is a value of CLOSER, and so is a value of an implementation of CLOSER in Forth, which CLOSE-FILE then closes:

                BEGIN-IMPLEMENTATION NOISY
                    CLOSER IMPLEMENTATION
                    : CLOSE-FILE ( fileid -- ior )  ." Closing "  CLOSE-FILE ;
                END-IMPLEMENTATION
                S" Hello" S>FILE NOISY  CLOSE-FILE .  \ Closing 0

            CLOSE-FILE gives back the value once its method has run, so closing it is one step, as it is for every other file id.

            CLOSER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CLOSE-FILE, READER, WRITER, SEEKER, FREE
            """
        ] =
            Interface.Closer,

        ["SEEKER", """
            ( -- interface )

            An interface for moving around in a file, with FILE-POSITION, REPOSITION-FILE, FILE-SIZE and RESIZE-FILE as its selectors.
            Files from OPEN-FILE and strings from S>FILE are values of SEEKER, but pipes, sockets and STDIN aren't, so a word can check before it moves:

                : REWIND ( fileid -- )
                    DUP SEEKER IMPLEMENTS? IF  0. ROT REPOSITION-FILE THROW  ELSE  DROP  THEN ;
                S" Hello" S>FILE VALUE GREETING
                GREETING SLURP-FID TYPE  GREETING REWIND  GREETING SLURP-FID TYPE  \ HelloHello

            A value of an implementation of SEEKER in Forth is one too.
            The words that read it keep what they've read ahead, so FILE-POSITION leaves where the next read starts, and REPOSITION-FILE and writing drop what was read ahead.

            SEEKER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-POSITION, REPOSITION-FILE, FILE-SIZE, RESIZE-FILE, READER, IMPLEMENTS?
            """
        ] =
            Interface.Seeker,
    };

    private static Result Require(State state, string path) {
        try {
            if (Interpreter.Resolve(state, path, true) is { } found) {
                var key = Interpreter.Key(found.Path, found.Bundled, found.FileSystem);

                if (Interpreter.Await(state, key) is Error error) {
                    return error;
                }

                if (state.Included.Contains(key)) {
                    return found.Package is null ? Result.Ok : Packages.Use(state, found);
                }
            }
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }

        return Interpreter.Include(state, path, true);
    }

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
        var binary = (method & Binary) != 0;

        try {
            if (mode == FileMode.Open && access == FileAccess.Read) {
                stateStack.Push(state.FileSystem.Open(name, binary), 0);
            }
            else {
                var stream = state.FileSystem.Create(name, mode, access);
                stateStack.Push(state.OpenFile(new StreamFid(stream, binary, (stream as FileStream)?.Name)), 0);
            }
        }
        catch (Refusal refusal) {
            stateStack.Push(0, refusal.Error.Code);
        }
        catch (Interruption interruption) {
            return interruption.Error;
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

        var ior = failure;

        if (state.TryGetFile(state.Stack.Pop(), out var file)) {
            try {
                action(state, file);
                state.Stack.Push(0);
                return Result.Ok;
            }
            catch (Refusal refusal) {
                ior = refusal.Error.Code;
            }
            catch (Interruption interruption) {
                return interruption.Error;
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException) {
            }
        }

        for (var i = 0; i < results; i++) {
            state.Stack.Push(0);
        }

        state.Stack.Push(ior);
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

        if (!state.TryGetFile(id, out var file) || position > long.MaxValue) {
            stateStack.Push(failure);
            return Result.Ok;
        }

        try {
            action(file, (long)position);
            stateStack.Push(0);
        }
        catch (Refusal refusal) {
            stateStack.Push(refusal.Error.Code);
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            stateStack.Push(failure);
        }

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

        var ior = failure;

        if (state.TryGetFile(id, out var file)) {
            var depth = stateStack.Count;
            try {
                transfer(state, file, address, length);
                stateStack.Push(0);
                return Result.Ok;
            }
            catch (Refusal refusal) {
                ior = refusal.Error.Code;
            }
            catch (Interruption interruption) {
                return interruption.Error;
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException) { }

            while (stateStack.Count > depth) {
                stateStack.Pop();
            }
        }

        for (var i = 0; i < results; i++) {
            stateStack.Push(0);
        }

        stateStack.Push(ior);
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

    private static Result Reading(State state, string name, Func<Fid, Result> read) {
        try {
            var id = state.FileSystem.Open(name, binary: false);

            try {
                return state.TryGetFile(id, out var file) ? read(file) : new Error(Errors.FileError, "Invalid file.");
            }
            finally {
                state.CloseFile(id);
            }
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
            return new Error(Errors.MissingFile, $"File not found: {name}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return new Error(Errors.FileError, $"Unable to read {name}: {exception.Message}");
        }
    }

    private static Result Slurp(State state, Fid file) {
        var codes = new long[4096];
        var count = 0;

        for (var code = file.Read(); code >= 0; code = file.Read()) {
            if (count == codes.Length) {
                if (count == Memory.Limit) {
                    return Errors.TooLong();
                }

                Array.Resize(ref codes, Math.Min(count * 2, Memory.Limit));
            }

            codes[count++] = code;
        }

        if (!state.Memory.TryHand(count, out var address)) {
            return Errors.Thrown(-59);
        }

        codes.AsSpan(0, count).CopyTo(state.Memory.Span(address, count));
        state.Stack.Push(address, count);

        return Result.Ok;
    }
}
