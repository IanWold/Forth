using System.Buffers;
using System.Runtime.CompilerServices;

namespace Forth;

internal static partial class Words {
    private const long ReadOnly = 0;
    private const long WriteOnly = 1;
    private const long ReadWrite = 2;
    private const long Binary = 4;
    private const long Utf8 = 1;
    private const long Strict = 2;

    private static WordSet FileWords() => new("Files", library: Libraries.Files) {
        Lifetimes = {
            ["open-limit"] = Lifetime.Caller("The new file id", "close-file"),
            ["open-slice"] = Lifetime.Caller("The new file id", "close-file"),
            ["open-concat"] = Lifetime.Caller("The new file id", "close-file"),
            ["open-tee"] = Lifetime.Caller("The new file id", "close-file"),
            ["open-fanout"] = Lifetime.Caller("The new file id", "close-file"),
            ["open-counting"] = Lifetime.Caller("The new file id", "close-file"),
            ["open-buffered"] = Lifetime.Caller("The new file id", "close-file"),
            ["memory-pipe"] = Lifetime.Caller("Each file id", "close-file"),
            ["open-limit-execute"] = Lifetime.Lent("new file id", "closed"),
            ["open-slice-execute"] = Lifetime.Lent("new file id", "closed"),
            ["open-concat-execute"] = Lifetime.Lent("new file id", "closed"),
            ["open-tee-execute"] = Lifetime.Lent("new file id", "closed"),
            ["open-fanout-execute"] = Lifetime.Lent("new file id", "closed"),
            ["open-counting-execute"] = Lifetime.Lent("new file id", "closed"),
            ["open-buffered-execute"] = Lifetime.Lent("new file id", "closed"),
        },
        Waits = {
            ["copy-exactly"] = Waiting.When("When fileid1 or fileid2 is a socket, a pipe, a serial port or an end of a MEMORY-PIPE, it waits for the other end."),
        },
        // File access
        ["r/o", """
            ( -- fam )

            Leaves the number that tells OPEN-FILE to open a file for reading only.

                S" missing.txt" R/O OPEN-FILE . DROP  \ -69

            See also: W/O, R/W, OPEN-FILE
            """
        ] =
            Constant(ReadOnly),

        ["w/o", """
            ( -- fam )

            Leaves the number that tells OPEN-FILE or CREATE-FILE to open a file for writing only.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, R/W, CREATE-FILE, OPEN-FILE
            """
        ] =
            Constant(WriteOnly),

        ["r/w", """
            ( -- fam )

            Leaves the number that tells OPEN-FILE or CREATE-FILE to open a file for both reading and writing.

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            See also: R/O, W/O, OPEN-FILE, CREATE-FILE
            """
        ] =
            Constant(ReadWrite),

        ["bin", """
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

            A file opened without BIN is a layer of text, as OPEN-TEXT makes, over the file's bytes, and >BYTES leaves the bytes beneath it.
            Sockets, serial ports and programs' pipes always carry bytes, so OPEN-PIPE and OPEN-PROGRAM take BIN and it changes nothing.

            See also: R/O, W/O, R/W, OPEN-FILE, OPEN-TEXT, >BYTES, >UTF8
            """
        ] =
            Operator(a => a | Binary),

        ["create-file", """
            ( addr u fam -- fileid ior )

            Makes a new file with the name in the string, and opens it.
            If there's already a file with that name, everything in it is deleted.

            The access method fam says what you want to do with the file, and comes from R/O, W/O or R/W.
            It leaves a file id, fileid, that stands for the file, to use with the other file words.
            The ior is 0 if it worked or -63 if it didn't, so you can use THROW after it.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            Under FILE-SYSTEM-EXECUTE, it makes the file in that file system instead of the disk, which only works for DISK, MEMORY-SYSTEM, CREATE-ZIP-SYSTEM and CREATE-TAR-SYSTEM.

            See also: OPEN-FILE, CLOSE-FILE, WRITE-FILE, WRITE-LINE, THROW
            """,
            Lifetime.Caller("The file id", "close-file")
        ] =
            Opening(FileMode.Create, -63),
        ["create-file-execute", """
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
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Scoped("create-file", Releasing("create-file-execute", "close-file")),

        ["open-file", """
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
            Lifetime.Caller("The file id", "close-file")
        ] =
            Opening(FileMode.Open, -69),
        ["open-file-execute", """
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
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Scoped("open-file", Releasing("open-file-execute", "close-file")),

        ["close-file", """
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
                    state.Stack.Push(state.CloseFile(id) ? 0 : state.Ior(state.Unopened(-62, id)));
                }
                catch (Refusal refusal) {
                    state.Stack.Push(state.Ior(refusal.Error));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                return Result.Ok;
            }),

        ["delete-file", """
            ( addr u -- ior )

            Deletes the file with the name in the string.
            The ior is 0 if it worked or -64 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW
                S" example.txt" DELETE-FILE .  \ 0
                S" example.txt" DELETE-FILE .  \ -64

            Given a link, it deletes the link rather than what it leads to, whether that's a file, a folder or nothing.

            Under FILE-SYSTEM-EXECUTE, it deletes the file from that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            See also: CREATE-FILE, RENAME-FILE, FILE-STATUS
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(state, () => state.FileSystem.Delete(name), -64, $"delete {name}", name));

                return Result.Ok;
            }),

        ["rename-file", """
            ( addr1 u1 addr2 u2 -- ior )

            Changes the name of a file from the first string to the second.
            The ior is 0 if it worked or -72 if it didn't.

                S" old.txt" W/O CREATE-FILE THROW CLOSE-FILE THROW
                S" old.txt" S" new.txt" RENAME-FILE .  \ 0
                S" new.txt" DELETE-FILE THROW

            It doesn't work if there's already a file with the new name, so use REPLACE-FILE to replace one, as Gforth's RENAME-FILE does.
            Given a link, it renames the link rather than what it leads to, whether that's a file, a folder or nothing.

            Under FILE-SYSTEM-EXECUTE, it renames the file in that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            See also: DELETE-FILE, FILE-STATUS, REPLACE-FILE
            """
        ] =
            Regions((state, from, fromLength, to, toLength) => {
                var source = ReadText(state, from, fromLength).ToString();
                var target = ReadText(state, to, toLength).ToString();

                state.Stack.Push(Attempt(state, () => Rename(state, source, target), -72, $"rename {source} to {target}", source));

                return Result.Ok;
            }),

        ["replace-file", """
            ( addr1 u1 addr2 u2 -- ior )

            Renames the file named by the first string to the second, replacing the file that already has that name, if there is one.
            The ior is 0 if it worked or -307 if it didn't.

                S" Draft" S" draft.txt" SPIT-FILE
                S" Final" S" final.txt" SPIT-FILE
                S" draft.txt" S" final.txt" REPLACE-FILE .  \ 0
                S" final.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Draft

            On Linux and macOS, it's one rename, which the file system does in one step, so another program that opens the second name finds the old file or the new one, whole, and never neither.
            On Windows, it's MoveFileEx, which doesn't promise that, and it fails while another program has either file open.
            It never copies, so both names have to be on the same file system.
            A file in the system's folder for temporary files often can't replace one in your home folder for that reason, which is why REPLACE-FILE-EXECUTE writes the new file beside the old one.
            It takes the names in the same order as RENAME-FILE, which refuses to replace a file.
            Given a link as the first string, it moves the link into place rather than what it leads to, whether that's a file, a folder or nothing.

            Under FILE-SYSTEM-EXECUTE, it replaces the file in that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            REPLACE-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: REPLACE-FILE-EXECUTE, RENAME-FILE, SYNC-FILE
            """
        ] =
            Regions((state, from, fromLength, to, toLength) => {
                var source = ReadText(state, from, fromLength).ToString();
                var target = ReadText(state, to, toLength).ToString();

                state.Stack.Push(Attempt(state, () => state.FileSystem.Replace(source, target), Errors.ReplaceFileFailed, $"replace {target} with {source}", source));

                return Result.Ok;
            }),
        ["replace-file-execute", """
            ( i*x addr u fam xt -- j*x )

            Writes a new file in place of the one with the name in the string, so that other programs read the old file until the new one is finished.
            It makes a new, hidden file beside the old one, runs the word with the execution token xt with its file id on top of the stack, and when xt returns, closes the new file and renames it over the old one, as REPLACE-FILE does.
            The word takes ( i*x fileid -- j*x ).

                : SAVE-UNITS ( fileid -- )  S" units=metric" ROT WRITE-LINE THROW ;
                S" settings.txt" W/O ' SAVE-UNITS REPLACE-FILE-EXECUTE
                S" settings.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ units=metric

            If xt throws, it deletes the new file, so the old one stays as it was.
            A program stopped partway, even by SIGKILL, leaves the old file whole too, along with the hidden file beside it, which has a name such as .settings.txt.ians-forth-k3x9a2.
            On Linux and macOS, the rename is one step, so nothing reads half a file, but on Windows that isn't promised.

            The fam is W/O or R/W, with BIN to write bytes, as for CREATE-FILE, and the new file starts empty.
            If there's no file with the name yet, it makes one.
            If the name is a link, it replaces the file that the link points to, and the link stays.
            The new file gets the old one's permissions, as FILE-MODE gives them, but it's a new file, so whoever runs the program owns it, and a hard link to the old file keeps the old content.

            A power cut is different, since the system may not have written the new file's bytes to the disk yet, so the file can come back as the old one or, on some file systems, empty.
            SYNC-FILE on the file id before xt returns puts the bytes on the disk first, so the file comes back old or new, and whole.
            It doesn't do that itself, since waiting for the disk takes time that most files don't need.

            It throws CREATE-FILE's ior if it can't make the new file, and CLOSE-FILE's if it can't close it or -307 if it can't rename it, deleting the new file in either case.

            Under FILE-SYSTEM-EXECUTE, it replaces the file in that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            REPLACE-FILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: REPLACE-FILE, SYNC-FILE, CREATE-FILE-EXECUTE, SPIT-FILE
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Replacing(Releasing("replace-file-execute", "close-file")),

        ["file-status", """
            ( addr u -- x ior )

            Tests whether there's a file or folder with the name in the string.
            The ior is 0 if there is, or -67 if there isn't.

                S" missing.txt" FILE-STATUS . DROP  \ -67

            The item x is always 0 in Ian's Forth.
            Other Forths might use it for information about the file.
            A link counts as what it leads to, so a link to nothing isn't there.

            Under FILE-SYSTEM-EXECUTE, it looks in that file system instead of the disk.

            See also: FILE-EXISTS?, DIR-EXISTS?, OPEN-FILE, DELETE-FILE
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(0, state.FileSystem.Status(name) == PathKind.None ? state.Ior(Errors.NotFound(-67, "File or folder", name)) : 0);
                }
                catch (Refusal refusal) {
                    state.Stack.Push(0, state.Ior(refusal.Error));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(0, state.Ior(Errors.Unable(-67, $"find {name}", exception)));
                }

                return Result.Ok;
            }),

        ["file-exists?", """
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

        ["copy-file", """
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
                    state.Stack.Push(state.Ior(refusal.Error));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(state.Ior(Explained(state.FileSystem, Errors.CopyFileFailed, exception, $"copy {source} to {target}", source)));
                }

                return Result.Ok;
            }),

        ["file-modified", """
            ( addr u -- n ior )

            Leaves the time when the file with the name in the string last changed, as Unix time, which NOW leaves too.
            The ior is 0 if it worked or -285 if it didn't.

                S" Hello" S" fresh.txt" SPIT-FILE
                NOW S" fresh.txt" FILE-MODIFIED THROW - 60 < .  \ -1

            With it, a program can do its work again only when a file has changed since it last looked, as make does.
            It works on folders too, which change when a file in them is made, deleted or renamed.

            It leaves -285 under FILE-SYSTEM-EXECUTE with any file system but DISK and a MEMORY-SYSTEM.

            FILE-MODIFIED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: NOW, TIME>S, FILE-STATUS
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(state.FileSystem.Modified(name), 0);
                }
                catch (Interruption interruption) when (interruption is not Refusal) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(0, state.Ior(Explained(state.FileSystem, Errors.FileModifiedFailed, exception, $"find when {name} changed", name, PathKind.None)));
                }

                return Result.Ok;
            }),

        ["file-mode", """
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

            It leaves -286 under FILE-SYSTEM-EXECUTE with any file system but DISK and a MEMORY-SYSTEM.

            FILE-MODE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-FILE-MODE, FILE-STATUS, BASE
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(state.FileSystem.Mode(name), 0);
                }
                catch (Interruption interruption) when (interruption is not Refusal) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(0, state.Ior(Explained(state.FileSystem, Errors.FileModeFailed, exception, $"find the permissions of {name}", name, PathKind.None)));
                }

                return Result.Ok;
            }),

        ["set-file-mode", """
            ( u addr u2 -- ior )

            Sets the permissions of the file named by the string to u, as chmod does.
            The ior is 0 if it worked or -287 if it didn't.

                S\" #!/bin/sh\necho Hello\n" S" hello.sh" SPIT-FILE
                8 BASE !  755 S" hello.sh" SET-FILE-MODE .  DECIMAL  \ 0
                S" ./hello.sh" 1 RUN  2DUP TYPE  DROP FREE THROW  \ Hello

            That turns a script a program wrote into one that can run, as 755 lets everyone read and run it, and only the owner change it.
            FILE-MODE explains the number.
            Only the owner of the file can change its permissions.
            The ior is -287 if u isn't from 0 to 7777 in octal.

            On Windows, files only have a read-only setting, so it makes the file read-only when u doesn't let the owner write to it, and lets anyone write to it otherwise.

            It leaves -287 under FILE-SYSTEM-EXECUTE with any file system but DISK, a MEMORY-SYSTEM, and the ones CREATE-ZIP-SYSTEM and CREATE-TAR-SYSTEM leave, which take 0 to 777 in octal until they write the file.

            SET-FILE-MODE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-MODE, RUN, BASE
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

                stateStack.Push(Attempt(state, () => state.FileSystem.SetMode(name, mode), Errors.SetFileModeFailed, $"change the permissions of {name}", name, PathKind.None));

                return Result.Ok;
            }),

        ["file-position", """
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
            WithFile(-65, "find the position in", "a position", (state, file) => PushDoubleCell(state.Stack, (UInt128)file.Position), 2),

        ["file-size", """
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
            WithFile(-66, "find the size of", "a size", (state, file) => PushDoubleCell(state.Stack, (UInt128)file.Length), 2),

        ["flush-file", """
            ( fileid -- ior )

            Saves anything that's been written to a file but hasn't been saved yet.
            The ior is 0 if it worked or -68 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE FLUSH-FILE THROW
                EXAMPLE CLOSE-FILE THROW

            Closing the file does this too, so you only need FLUSH-FILE if you keep it open.
            It hands what was written to the system, so another program can read it, and a program that stops afterwards doesn't lose it, but the system may not write it to the disk until later, so SYNC-FILE waits for that.

            It's a selector of WRITER, so it also works on a file id made in Forth.

            See also: CLOSE-FILE, WRITE-FILE, WRITER, SYNC-FILE
            """
        ] =
            WithFile(-68, "flush", null, (_, file) => file.Flush(), 0),

        ["sync-file", """
            ( fileid -- ior )

            Saves what's been written to a file, as FLUSH-FILE does, and then waits until it's on the disk, so it survives a power cut or a crash of the whole system.
            The ior is 0 if it worked or -68 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE SYNC-FILE THROW
                EXAMPLE CLOSE-FILE THROW

            The system keeps what's written to a file in memory and writes it to the disk when it suits, often seconds later, so it's lost if the power goes before then.
            SYNC-FILE is for a file that has to be there afterwards, such as a game's saved progress or a file that REPLACE-FILE-EXECUTE is about to put in place of another, where it goes before the word returns.
            It's fsync on Linux, F_FULLFSYNC on macOS, which also asks the drive to save what it holds in its own memory, and FlushFileBuffers on Windows.
            If Ctrl+C, TIMEOUT-EXECUTE or KILL stops it while it waits, the system still goes on to save the file.
            On a file id with no file on the disk beneath it, such as a string from S>FILE, a pipe, a file in MEMORY-SYSTEM or a file id made in Forth, it does what FLUSH-FILE does.

            SYNC-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FLUSH-FILE, REPLACE-FILE-EXECUTE, CLOSE-FILE
            """,
            Waiting.Always
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file)) {
                    state.Stack.Push(state.Ior(state.Unopened(-68, id)));
                    return Result.Ok;
                }

                try {
                    file.Flush();

                    if (file.Beneath is StreamFid { Disk: { } disk }) {
                        var syncing = Task.Run(() => disk.Flush(flushToDisk: true));

                        if (state.Scheduler.Await(syncing, waits: "waits for the disk") is Error error) {
                            return error;
                        }

                        syncing.GetAwaiter().GetResult();
                    }

                    state.Stack.Push(0);
                }
                catch (Refusal refusal) {
                    state.Stack.Push(state.Ior(refusal.Error));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or ObjectDisposedException or UnauthorizedAccessException) {
                    state.Stack.Push(state.Ior(Errors.Unable(-68, $"save {Errors.Fid(id)}", exception)));
                }

                return Result.Ok;
            }),

        ["reposition-file", """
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
            Positioning(-73, "position", (file, position) => file.Position = position),

        ["resize-file", """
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
            Positioning(-74, "size", (file, size) => file.Resize(size)),

        ["read-file", """
            ( addr u1 fileid -- u2 ior )

            Reads up to u1 characters from a file, and stores them in memory at addr.
            The number u2 is how many it read, and it's 0 only at the end of the file.
            The ior is 0 if it worked or -70 if it didn't.

                S" example.txt" R/W CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                0. EXAMPLE REPOSITION-FILE THROW
                PAD 80 EXAMPLE READ-FILE THROW PAD SWAP TYPE  \ Hello
                EXAMPLE CLOSE-FILE THROW

            A file, a string from S>FILE or a file in a file system has all its data already, so READ-FILE reads all u1 characters unless it reaches the end.
            A socket, a pipe, a serial port or standard input leaves what has arrived, which can be fewer, and the next read leaves more, so use READ-EXACTLY to wait for all u1.
            In a file opened with BIN, a socket, a serial port or a pipe, each character is a byte.
            Then u1 and u2 count bytes.
            In a file opened without BIN, they count characters.
            Bytes that aren't UTF-8 read as U+FFFD, the replacement character.
            A layer that fails leaves its own ior in place of -70.
            UTF8 STRICT leaves -273 for bytes that aren't UTF-8.
            OPEN-GUNZIP leaves -39 for gzip data that ends partway.

            It's the selector of READER, so it also reads a file id made in Forth, and then leaves what one READ-FILE of the value left.

            See also: READ-EXACTLY, READ-LINE, OPEN-FILE, WRITE-FILE, READER
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits until something arrives.")
        ] =
            Transferring(-70, false, (state, file, address, length) => state.Stack.Push(Receive(state, file, address, length, exact: false)), 1),

        ["read-exactly", """
            ( addr u1 fileid -- u2 ior )

            Reads u1 characters from a file, waiting for more until it has them all, and stores them in memory at addr.
            The number u2 is how many it read, which is u1 unless the file ended first.
            The ior is 0 if it worked, -39 if the file ended first, or -70 if it couldn't read.

                S" abcdef" S>FILE VALUE LETTERS
                PAD 4 LETTERS READ-EXACTLY THROW  PAD SWAP TYPE  \ abcd
                PAD 4 LETTERS READ-EXACTLY .  PAD SWAP TYPE  \ -39 ef
                LETTERS CLOSE-FILE THROW

            It's how a program reads a message whose length comes before it from a socket, a pipe or a serial port, where READ-FILE leaves what has arrived.
            In a file opened with BIN, a socket, a serial port or a pipe, u1 and u2 count bytes.
            Through OPEN-TEXT or in a file opened without BIN, they count characters.
            When it can't read, u2 is 0.
            A layer that fails leaves its own ior in place of -70, as it does for READ-FILE.
            If it fails, or Ctrl+C, TIMEOUT-EXECUTE or KILL stops it while it waits, what it had read stays in the file for the next read.

            READ-EXACTLY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-FILE, READ-LINE, READ-SOCKET
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var id = stateStack.Pop();
                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetFile(id, out var file)) {
                    stateStack.Push(0, state.Ior(state.Unopened(-70, id)));
                    return Result.Ok;
                }

                file.Mark();

                try {
                    var count = Receive(state, file, address, length, exact: true);

                    stateStack.Push(
                        count,
                        count < length
                            ? state.Ior(new Error(Errors.EndOfFile, $"Requires {length} characters, but the file ended after {count}."))
                            : 0
                    );
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
                    file.Rewind();

                    if (exception is Interruption and not Refusal) {
                        return ((Interruption)exception).Error;
                    }

                    stateStack.Push(0, state.Ior(exception is Refusal refusal ? refusal.Error : Transfer(-70, id, file, writes: false, exception)));
                }
                finally {
                    file.Unmark();
                }

                return Result.Ok;
            }),

        ["read-line", """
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

            A line ends at a line feed, a carriage return, or both, and READ-LINE doesn't wait for a line feed after a carriage return, so a device that ends its lines with a carriage return is answered at once.
            In a file opened with BIN, a socket, a serial port or a pipe, each character is a byte.
            In a file opened without BIN, bytes that aren't UTF-8 read as U+FFFD, the replacement character.
            When it can't read, u2 and the flag are 0.
            A layer that fails leaves its own ior in place of -71, as it does for READ-FILE.
            If it fails, or Ctrl+C, TIMEOUT-EXECUTE or KILL stops it while it waits, the part of the line it had read stays in the file for the next read.
            In other Forths, the memory might need room for two more characters than u1.

            See also: READ-FILE, EACH-LINE, OPEN-FILE, WRITE-LINE
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            Transferring(
                -71,
                false,
                (state, file, address, length) => {
                    file.Mark();

                    try {
                        Line(state, file, address, length);
                    }
                    catch {
                        file.Rewind();
                        throw;
                    }
                    finally {
                        file.Unmark();
                    }

                    static void Line(State state, Fid file, long address, int length) {
                        var bytes = Bytes(file);
                        var atEnd = length == 0 && file.Peek() < 0;
                        var count = 0;

                        while (count < length) {
                            long code;

                            if (bytes is not null) {
                                code = bytes.Ascii(out var ascii) ? ascii : file.Read();
                            }
                            else if (file.Line(state.Memory.Span(address + count, length - count)) is > 0 and var copied) {
                                count += copied;
                                continue;
                            }
                            else {
                                code = file.Read();
                            }

                            if (code is < 0 or '\n') {
                                atEnd = code < 0 && count == 0;
                                break;
                            }

                            if (code == '\r') {
                                AfterReturn(file);
                                break;
                            }

                            state.Memory[address + count++] = code;
                        }

                        state.Stack.Push(count, Flag(!atEnd));
                    }
                },
                2
            ),

        ["write-file", """
            ( addr u fileid -- ior )

            Writes a string to a file.
            The ior is 0 if it worked or -75 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-FILE THROW
                EXAMPLE CLOSE-FILE THROW

            Use WRITE-LINE instead to end the line after the string.
            In a file opened without BIN, it writes the string as UTF-8.
            In a file opened with BIN, a socket, a serial port or a pipe, each character is a byte, and one above 255 throws exception -12 before anything is written, so put OPEN-TEXT over it to write UTF-8 text.
            It writes the whole string or leaves an ior.
            After an ior, part of the string may have gone, as when a socket's other end closes partway through.
            A layer that fails leaves its own ior in place of -75.

            It's a selector of WRITER, so it also writes to a file id made in Forth.

            See also: WRITE-LINE, CREATE-FILE, READ-FILE, WRITER
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            Transferring(-75, true, (state, file, address, length) => file.Write(state.Memory.Span(address, length)), 0),

        ["write-line", """
            ( addr u fileid -- ior )

            Writes a string to a file, and then ends the line.
            The ior is 0 if it worked or -76 if it didn't.

                S" example.txt" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" Hello" EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW

            It writes the string and the line feed together, so a socket sends them as one.
            In a file opened without BIN, it writes the line as UTF-8.
            In a file opened with BIN, a socket, a serial port or a pipe, each character is a byte, and one above 255 throws exception -12 before anything is written, so put OPEN-TEXT over it to write UTF-8 text.
            It writes the whole line or leaves an ior.
            After an ior, part of the line may have gone, as it may for WRITE-FILE.

            See also: WRITE-FILE, CREATE-FILE, READ-LINE, OPEN-TEXT
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            Transferring(
                -76,
                true,
                (state, file, address, length) => {
                    var line = ArrayPool<long>.Shared.Rent(length + 1);

                    try {
                        state.Memory.Span(address, length).CopyTo(line);
                        line[length] = '\n';
                        file.Write(line.AsSpan(0, length + 1));
                    }
                    finally {
                        ArrayPool<long>.Shared.Return(line);
                    }
                },
                0
            ),

        ["include-file", """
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
                state.TryGetFile(id, out var file) && file.Beneath is StreamFid { Path: string path }
                    ? Interpreter.IncludeFile(state, id, path)
                    : file is null
                        ? state.Unopened(Errors.FileError, id)
                        : new Error(Errors.FileError, $"Requires a file id of a file on the disk, not {Errors.Fid(id)}.")),

        ["included", """
            ( i*x addr u -- j*x )

            Runs the Forth program in the file with the name in the string.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                S" example.fth" INCLUDED  \ 5

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            It always loads a file, so S" markdown" INCLUDED loads a file named markdown, where REQUIRED loads the package of that name.
            It throws exception -38 if it can't find the file.

            Under FILE-SYSTEM-EXECUTE, it looks for the file in that file system instead of the disk.

            See also: INCLUDE, REQUIRED, EVALUATE
            """,
            Waiting.When("If another task is still loading the same file, it waits until that's done.")
        ] =
            Text(Interpreter.Include),

        ["include", """
            ( i*x "name" -- j*x )

            Runs the Forth program in the file whose name follows it.

                S" example.fth" W/O CREATE-FILE THROW VALUE EXAMPLE
                S" 2 3 + ." EXAMPLE WRITE-LINE THROW
                EXAMPLE CLOSE-FILE THROW
                INCLUDE example.fth  \ 5

            The name ends at the next space, so use INCLUDED for a file with a space in its name.

            If it's used in a file, it looks for the other file in the same folder first, and then in the current folder.
            It always loads a file, so INCLUDE markdown loads a file named markdown, where REQUIRE loads the package of that name.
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

        ["required", """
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

            If the file throws an exception, REQUIRED throws it too, and runs the file again the next time it's asked for.
            The words the file defined before the exception stay defined.
            A package that fails is different: none of its words join the search order, and its next load starts over with a new word list.

            Under FILE-SYSTEM-EXECUTE, it looks for the file in that file system instead of the disk, but packages still come from the disk.

            See also: REQUIRE, INCLUDED
            """,
            Waiting.When("If another task is still loading the same file, or any file of the same package, it waits until that's done, so it's loaded once and both tasks have its words.\nIf that load fails, it throws the same exception when it asked for the same file.\nWhen it asked for another file of the package, it loads that file itself.\nIt doesn't wait for a load that is waiting on its own task in turn.\nIt goes ahead instead, as one task would.")
        ] =
            Text(Require),

        ["require", """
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
            A name with only lowercase letters, digits and hyphens, such as markdown, is always a package, which is a folder of Forth that ians-forth --get fetched, and never a file.
            It loads the package's main file, which MAIN in the package's project.fth names, or markdown.fth, and a path such as markdown/extras.fth loads another file in the package.
            To load a file with a name like a package's, start it with ./, as in REQUIRE ./markdown.

            In a project, the name has to be one that DEPENDS in the program's project.fth gives a package, and in a package's files, one that the package's own project.fth gives.
            Outside a project, your own packages folder works the same way.
            The first time it loads a package, it checks the package's files against the hash in project.lock.

            A package compiles against the built-in words, so nothing the program defined before REQUIRE changes what its code means.
            While it loads, FORTH has only the words Ian's Forth starts with.
            BASE is decimal and PRECISION is 15.
            The package has data, floating-point, big-integer and return stacks of its own.
            They start empty.
            It isn't inside any loop, even when REQUIRED runs in one.
            It starts interpreting.
            No interface, implementation or C library is open.
            All of those go back to how they were afterwards, even when the package fails.
            A definition that uses REQUIRED in a loop still has its return stack, its loop index and its locals afterwards.
            Its words go in a word list named for the package, which REQUIRE adds to the search order just after FORTH, so the program's own words come first.
            Each task has its own search order, so this is the running task's, and a task that was already running when another loaded the package REQUIREs it too, which adds the word list without loading the package again.
            It warns about each word of the package's that has the same name as a word in another word list in the search order, since one of them hides the other.

            It throws exception -38 if it can't find the file or the package, -37 if a package's files don't match project.lock, -277 if a package needs a newer version of Ian's Forth, and -22 if a package leaves anything on its stacks or ends inside a definition.

            If the file throws an exception, REQUIRE throws it too, and runs the file again the next time it's asked for.
            The words the file defined before the exception stay defined.
            A package that fails is different: none of its words join the search order, and its next load starts over with a new word list.

            Under FILE-SYSTEM-EXECUTE, it looks for the file in that file system instead of the disk, but packages still come from the disk.

            Gforth also calls it NEEDS, and SwiftForth's REQUIRES includes a file from a list of folders that it searches.

            See also: REQUIRED, INCLUDE, DEPENDS, PACKAGE, PACKAGE-PATH
            """,
            Waiting.When("If another task is still loading the same file, or any file of the same package, it waits until that's done, so it's loaded once and both tasks have its words.\nIf that load fails, it throws the same exception when it asked for the same file.\nWhen it asked for another file of the package, it loads that file itself.\nIt doesn't wait for a load that is waiting on its own task in turn.\nIt goes ahead instead, as one task would.")
        ] =
            new(state => {
                var path = state.Tokens.Next().ToString();
                return path.Length == 0 ? Errors.Name() : Require(state, path);
            }),

        // Whole files
        ["slurp-file", """
            ( addr1 u1 -- addr2 u2 )

            Reads the whole file with the name in the string, and leaves what's in it as a string.

                S\" One\nTwo\n" S" example.txt" SPIT-FILE
                S" example.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ One
                \ Two

            It reads the file as UTF-8 text, as READ-FILE does when the file was opened without BIN, so bytes that aren't UTF-8 read as U+FFFD, the replacement character.
            It throws exception -38 if there's no file with that name, -37 if it can't read it, or -59 if it holds more than 16,777,216 characters, the most a string can hold.
            A file bigger than 67,108,864 bytes can't fit, even at 4 bytes a character, so for one of those it throws -59 before reading anything.

            Under FILE-SYSTEM-EXECUTE, it reads the file from that file system instead of the disk.

            SLURP-FILE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SPIT-FILE, SLURP-FID, EACH-LINE, FREE
            """,
            Lifetime.Caller("The string", "free")
        ] =
            Text((state, name) => Reading(state, name, file => Slurp(state, file))),

        ["spit-file", """
            ( addr1 u1 addr2 u2 -- )

            Writes the first string to the file named by the second, replacing everything that was in it.
            If there's no file with that name, it makes one.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello

            It writes the string as UTF-8 text.
            It doesn't add a line break at the end, so put one in the string with S\" if you want one.
            It throws exception -37 if it can't write the file, or the ior that a file id made in Forth leaves when CREATE-ZIP-SYSTEM writes the zip file to one that fails.
            It writes over the file as it goes, so a program stopped partway leaves only part of the string in it, and another program reading the file can see it half-written.
            For a file that something else reads, such as settings, REPLACE-FILE-EXECUTE puts the whole new file in place in one step instead.

            Under FILE-SYSTEM-EXECUTE, it writes the file to that file system instead of the disk, which only works for DISK, MEMORY-SYSTEM, CREATE-ZIP-SYSTEM and CREATE-TAR-SYSTEM.

            SPIT-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SLURP-FILE, WRITE-FILE, CREATE-FILE, REPLACE-FILE-EXECUTE
            """
        ] =
            Regions((state, text, length, address, nameLength) => {
                var name = ReadText(state, address, nameLength).ToString();

                try {
                    using var stream = state.FileSystem.Create(name, FileMode.Create, FileAccess.Write);
                    Fid.Of(stream, binary: false).Write(state.Memory.Span(text, length));

                    return Result.Ok;
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return new Error(Errors.FileError, $"Unable to write {name}: {exception.Message}");
                }
            }),

        ["slurp-fid", """
            ( fileid -- addr u )

            Reads the rest of an open file, and leaves it as a string.
            The file id fileid comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE SLURP-FID  2DUP TYPE  DROP FREE THROW  \ Hello
                EXAMPLE CLOSE-FILE THROW

            STDIN SLURP-FID reads everything that's piped into Ian's Forth as text, and STDIN >BYTES SLURP-FID reads it as bytes.
            It reads text from a file opened without BIN, and bytes from a socket, a pipe, a serial port or a file opened with BIN.
            It throws exception -37 if it can't read the file.

            SLURP-FID is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SLURP-FILE, EACH-LINE, STDIN, FREE
            """,
            Lifetime.Caller("The string", "free"),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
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

        ["each-line", """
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

            Copy it with SAVE-MEM if you need it for longer.
            It reads text from a file opened without BIN, as SLURP-FID does.
            From a socket, a pipe, a serial port or a file opened with BIN, it reads bytes.
            It doesn't wait for a line feed after a carriage return, as READ-LINE doesn't.
            A line can be as long as a string can, so use EACH-LINE-UP-TO for a file that might have lines too long to keep.

            If it can't read a line, it throws exception -37, or the exception that the file gave, such as -273 for text that isn't UTF-8 under UTF8 STRICT, with the line's number in front of the message:

                S" 6f6b0a636166e90a" HEX> S>FILE UTF8 STRICT OPEN-TEXT THROW VALUE LATIN
                LATIN ' 2DROP ' EACH-LINE CATCH ERROR$ TYPE 2DROP  \ Unable to read line 2: Requires UTF-8 under utf8 strict, not a malformed character.

            An exception that the word throws comes out as it is, without the line's number.

            EACH-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-LINE-UP-TO, READ-LINE, SLURP-FID, STDIN, MOVE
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
                    return state.Unopened(Errors.FileError, id);
                }

                return Lines(state, file, visit, long.MaxValue);
            }),

        ["each-line-up-to", """
            ( fileid u xt -- )

            Reads the rest of an open file a line at a time, as EACH-LINE does, but keeps at most u characters of each line, and runs the word with the execution token xt on each one.
            The word takes ( addr u flag -- ), where the flag is true if the line was longer than u, so the string is the start of it.

                S\" short\nmuch too long\nok\n" S>FILE VALUE NOTES
                : .LINE ( addr u flag -- )  IF  ." [cut] "  THEN  TYPE SPACE ;
                NOTES 5 ' .LINE EACH-LINE-UP-TO  \ short [cut] much  ok
                NOTES CLOSE-FILE THROW

            It reads the rest of a long line and leaves it out, so the next line starts in the right place, and the memory it uses stays at u characters however long a line is.
            That's what a program needs for a file it didn't write, such as a log or what a client sends, where one line could be bigger than the program should keep.
            It throws as EACH-LINE does if it can't read a line, with the line's number in front of the message, and exception -24 if u is less than 0.

            EACH-LINE-UP-TO isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-LINE, READ-LINE
            """,
            Lifetime.Owner("The string", "EACH-LINE-UP-TO's", "the word finishes, since EACH-LINE-UP-TO uses the same memory for the next line"),
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var token = stateStack.Pop();
                var limit = stateStack.Pop();
                var id = stateStack.Pop();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                if (limit < 0) {
                    return Errors.Argument("Requires a length of 0 or more.");
                }

                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                return Lines(state, file, visit, limit);
            }),

        ["s>file", """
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
            It gives the characters as they are, so it reads text, and the bytes from HEX> or BASE64>, alike, and OPEN-TEXT over it reads those bytes as UTF-8.
            A cell that isn't a character, such as -1, throws exception -12 when it's read.
            Writing to it fails with the usual ior, and INCLUDE-FILE throws exception -37, so use EVALUATE to run a string instead.
            Since it reads a copy, the string can change or be given back with FREE straight away.
            CLOSE-FILE gives back the copy.

            S>FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $>FILE, EACH-LINE, EACH-ROW, READ-LINE, CLOSE-FILE
            """,
            Lifetime.Caller("The file id", "close-file")
        ] =
            Region((state, address, length) => {
                state.Stack.Push(state.OpenFile(new StringFid(state.Memory.Span(address, length).ToArray())));

                return Result.Ok;
            }),
        ["s>file-execute", """
            ( i*x addr u xt -- j*x )

            Makes a file id that reads a copy of the string, as S>FILE does, runs the word with the execution token xt with the file id on top of the stack, and closes it when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).

                : .LINES ( fileid -- )  [: TYPE ." !" SPACE ;] EACH-LINE ;
                S\" one\ntwo" ' .LINES S>FILE-EXECUTE  \ one! two!

            S>FILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>FILE, $>FILE-EXECUTE, CLOSE-LATER, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Scoped("s>file", Releasing("s>file-execute", "close-file"), ior: false),

        ["$>file", """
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
            Lifetime.Caller("The file id", "close-file")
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
        ["$>file-execute", """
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
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Scoped("$>file", Releasing("$>file-execute", "close-file"), ior: false),

        ["copy-fid", """
            ( fileid1 fileid2 -- ior )

            Copies the rest of the open file fileid1 into the open file fileid2.
            The ior is 0 if it worked or -290 if it didn't, unless reading fileid1 or writing fileid2 failed with an ior of its own, such as -39 from OPEN-GUNZIP for gzip data that ends partway, and then it's that one.

                S" Hello" S" example.txt" SPIT-FILE
                S" example.txt" R/O OPEN-FILE THROW VALUE EXAMPLE
                EXAMPLE STDOUT COPY-FID THROW  \ Hello
                EXAMPLE CLOSE-FILE THROW

            Either file can be a socket, a pipe from OPEN-PIPE, or a string from S>FILE or $>FILE, so it saves a download to a file, or sends a file down a socket, without a loop.
            When both files carry bytes, as files, sockets, pipes and serial ports do, beneath any text from OPEN-TEXT or a file opened without BIN, it copies the bytes exactly as they are.
            Otherwise it copies characters, so text from S>FILE becomes UTF-8 in a file opened without BIN, and throws exception -12 at a character above 255 in a file opened with BIN or a socket.
            A layer from UTF8 STRICT is copied a character at a time too, so the copy is checked.
            TIMEOUT-EXECUTE and Ctrl+C stop it partway, even when fileid1 never ends and always has more to read.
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
                    stateStack.Push(state.Ior(state.Unopened(Errors.CopyFidFailed, state.TryGetFile(source, out _) ? target : source)));
                    return Result.Ok;
                }

                try {
                    if (Raw(from) is { } input && Raw(to) is { } output) {
                        var bytes = new byte[1 << 16];

                        for (var read = input.ReadBytes(bytes); read > 0; read = input.ReadBytes(bytes)) {
                            output.WriteBytes(bytes.AsSpan(0, read));

                            if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                                return interrupted;
                            }
                        }
                    }
                    else {
                        var codes = new long[4096];

                        for (var read = from.Read(codes); read > 0; read = from.Read(codes)) {
                            to.Write(codes.AsSpan(0, read));

                            if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                                return interrupted;
                            }
                        }
                    }

                    stateStack.Push(0);
                }
                catch (Refusal refusal) {
                    stateStack.Push(state.Ior(refusal.Error));
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
                    stateStack.Push(
                        state.Ior(
                            Errors.Own(exception)
                            ? new Error(Errors.CopyFidFailed, exception.Message)
                            : !from.CanRead
                                ? Errors.Unreadable(Errors.CopyFidFailed, source, from)
                                : !to.CanWrite
                                    ? Errors.Unwritable(Errors.CopyFidFailed, target, to)
                                    : Errors.Unable(Errors.CopyFidFailed, $"copy {Errors.Fid(source)} to {Errors.Fid(target)}", exception)
                        )
                    );
                }

                return Result.Ok;
            }),

        ["open-text", """
            ( fileid1 encoding -- fileid2 ior )

            Puts a layer of text over the file id fileid1, and leaves fileid2 for it, which decodes the bytes it reads as text and encodes the text written to it as bytes.
            The encoding comes from UTF8, which puts U+FFFD, the replacement character, in place of bytes that aren't UTF-8, or UTF8 STRICT, which leaves -273 for them instead.

                S" 636166c3a9" HEX> S>FILE VALUE PRINTED
                PRINTED UTF8 OPEN-TEXT THROW VALUE CAFE
                PAD 80 CAFE READ-FILE THROW  PAD SWAP TYPE  \ café
                CAFE CLOSE-FILE THROW  PRINTED CLOSE-FILE THROW

            Sockets, serial ports and programs' pipes carry bytes, so OPEN-TEXT is how a program reads and writes UTF-8 text on them, where é is two bytes.
            The layer reads from the buffer of fileid1 and never ahead of what it gives, so a program can read a header through it as text and the rest from fileid1 as bytes.
            Its FILE-POSITION, REPOSITION-FILE and FILE-SIZE are those of fileid1, in bytes, so it's a value of SEEKER only when fileid1 is.
            Over a file opened without BIN, it puts the new layer over the file's bytes.

            The file id fileid1 stays yours and stays open, as it does for OPEN-GUNZIP, so close fileid2 first and then fileid1.
            The ior is 0 if it worked, -21 for STDIN, STDOUT or STDERR, which are text already, -37 if fileid1 isn't open, and -269 if fileid1 neither reads nor writes.
            Then fileid2 is 0.
            It throws exception -24 if encoding didn't come from UTF8.

            OPEN-TEXT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UTF8, STRICT, OPEN-TEXT-EXECUTE, >BYTES, BIN, OPEN-GUNZIP
            """,
            Lifetime.Caller("The new file id", "close-file")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var encoding = stateStack.Pop();
                var id = stateStack.Pop();

                if ((encoding & ~Strict) != Utf8) {
                    return Errors.Argument($"Requires an encoding from utf8, not {encoding}.");
                }

                if (!state.TryGetFile(id, out var file)) {
                    stateStack.Push(0, state.Ior(state.Unopened(Errors.FileError, id)));
                }
                else if (id is >= State.StandardInput and <= State.StandardError) {
                    stateStack.Push(0, state.Ior(new Error(Errors.Unsupported, $"Requires a file id other than stdin, stdout or stderr, not {Errors.Fid(id)}.")));
                }
                else if (!file.CanRead && !file.CanWrite) {
                    stateStack.Push(0, state.Ior(new Error(Errors.InvalidHandle, $"Requires a file id that reads or writes, not {Errors.Fid(id)}.")));
                }
                else {
                    stateStack.Push(state.OpenFile(new TextFid(file is TextFid text ? text.Inner : file, (encoding & Strict) != 0, owns: false)), 0);
                }

                return Result.Ok;
            }),
        ["open-text-execute", """
            ( i*x fileid1 encoding xt -- j*x )

            Puts a layer of text over fileid1, as OPEN-TEXT does, runs the word with the execution token xt with the new file id on top of the stack, and closes the layer when xt ends, whether it returns or throws.
            The word takes ( i*x fileid2 -- j*x ).

                : FIRST-LINE ( fileid -- )  PAD 80 ROT READ-LINE THROW DROP  PAD SWAP TYPE ;
                : AS-TEXT ( fileid -- )  UTF8 ['] FIRST-LINE OPEN-TEXT-EXECUTE ;
                S" 636166c3a90a" HEX> ' AS-TEXT S>FILE-EXECUTE  \ café

            The file id fileid1 stays open, as it does for OPEN-TEXT, so close it afterwards, as S>FILE-EXECUTE does here.
            It throws OPEN-TEXT's ior if it can't make the layer.

            OPEN-TEXT-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-TEXT, UTF8, OPEN-GUNZIP-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("new file id", "closed")
        ] =
            Scoped("open-text", Releasing("open-text-execute", "close-file")),

        ["utf8", """
            ( -- encoding )

            Leaves the encoding that tells OPEN-TEXT to read and write UTF-8, in which a character takes from one to four bytes.

                S" 636166c3a9" HEX> S>FILE VALUE PRINTED
                PRINTED UTF8 OPEN-TEXT THROW VALUE CAFE
                CAFE SLURP-FID  2DUP TYPE  DROP FREE THROW  \ café
                CAFE CLOSE-FILE THROW  PRINTED CLOSE-FILE THROW

            Reading puts U+FFFD, the replacement character, in place of each sequence of bytes that isn't UTF-8, as a file opened without BIN does, so one bad byte doesn't stop a program reading the rest.
            Writing puts U+FFFD in place of a cell that isn't a character, such as a surrogate, as TYPE does.
            STRICT after it checks the text instead.

            UTF8 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-TEXT, STRICT, UTF8>, >UTF8
            """
        ] =
            Constant(Utf8),

        ["strict", """
            ( encoding1 -- encoding2 )

            Goes after UTF8 to make OPEN-TEXT check the text, as UTF8> does, rather than put U+FFFD in place of bad bytes.

                S" 636166c328" HEX> S>FILE VALUE GARBLED
                GARBLED UTF8 STRICT OPEN-TEXT THROW VALUE CHECKED
                PAD 80 CHECKED READ-FILE THROW  PAD SWAP TYPE  \ caf
                PAD 80 CHECKED READ-FILE . .  \ -273 0
                CHECKED CLOSE-FILE THROW  GARBLED CLOSE-FILE THROW

            READ-FILE leaves the text before the first bad byte with an ior of 0, and the next read leaves 0 and -273, with the bad bytes still in the file beneath.
            READ-LINE leaves -273 for a line with a bad byte in it, and both leave -39 when the file ends partway through a character.
            Writing a cell that isn't a character, such as a surrogate or a number above $10FFFF, throws exception -12 and writes nothing.

            STRICT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UTF8, OPEN-TEXT, UTF8>
            """
        ] =
            Operator(encoding => encoding | Strict),

        [">bytes", """
            ( fileid1 -- fileid2 )

            Leaves a file id for the bytes beneath the text of fileid1, so a program can read or write them as they are.

                S" café" S" menu.txt" SPIT-FILE
                S" menu.txt" R/O OPEN-FILE THROW VALUE MENU
                PAD 80 MENU >BYTES READ-FILE THROW .  \ 5
                MENU CLOSE-FILE THROW

            A file opened without BIN, a layer from OPEN-TEXT, and STDIN, STDOUT and STDERR read and write text over bytes, as Python's text files do over their buffer, and fileid2 is those bytes.
            So STDIN >BYTES SLURP-FID reads what's piped into Ian's Forth as bytes, for SHA256 or GUNZIP, and STDOUT >BYTES writes bytes to standard output as they are.
            Any other file id carries bytes, or characters as they are, already, so fileid2 is fileid1.
            The text and the bytes share one buffer, so a program can read the start of a file as text and the rest as bytes.
            Close fileid1, not fileid2, when you've finished with both, since CLOSE-FILE on a fileid2 that isn't fileid1 does nothing and leaves 0.
            It throws exception -37 if fileid1 isn't open.

            >BYTES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-TEXT, BIN, STDIN, STDOUT, SLURP-FID
            """,
            Lifetime.Owner("The file id", "fileid1's", "fileid1 is closed")
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file)) {
                    return state.Unopened(Errors.FileError, id);
                }

                state.Stack.Push(ReferenceEquals(file.Beneath, file) ? id : state.View(id, file.Beneath));

                return Result.Ok;
            }),

        ["reader", """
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
            READ-FILE on the value leaves what one call of the method left, so a value that reads a socket passes on each piece as it arrives.
            A nonzero ior from the method comes out of READ-FILE and READ-LINE as their ior, and words without one, such as EACH-LINE, throw it.

            READER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-FILE, WRITER, CLOSER, SEEKER, IMPLEMENTATION
            """
        ] =
            Interface.Reader,

        ["writer", """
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

        ["closer", """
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

        ["seeker", """
            ( -- interface )

            An interface for moving around in a file, with FILE-POSITION, REPOSITION-FILE, FILE-SIZE and RESIZE-FILE as its selectors.
            Files from OPEN-FILE and strings from S>FILE are values of SEEKER, but pipes, sockets and STDIN aren't, so a word can check before it moves:

                : REWIND ( fileid -- )
                    DUP SEEKER IMPLEMENTS? IF  0. ROT REPOSITION-FILE THROW  ELSE  DROP  THEN ;
                S" Hello" S>FILE VALUE GREETING
                GREETING SLURP-FID TYPE  GREETING REWIND  GREETING SLURP-FID TYPE  \ HelloHello

            A layer from OPEN-TEXT is one when the file id beneath it is, and a value of an implementation of SEEKER in Forth is one too.
            The words that read it keep what they've read ahead, so FILE-POSITION leaves where the next read starts, and REPOSITION-FILE and writing drop what was read ahead.

            SEEKER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-POSITION, REPOSITION-FILE, FILE-SIZE, RESIZE-FILE, READER, IMPLEMENTS?
            """
        ] =
            Interface.Seeker,
    };

    private static Result Require(State state, string path) {
        Location? location;

        try {
            location = Interpreter.Resolve(state, path, true);
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }

        if (location is not { } found) {
            return Interpreter.Missing(path, true);
        }

        var key = Interpreter.Key(found.Path, found.Bundled, found.FileSystem);

        if (Interpreter.Await(state, key, found.Package, true, out var joined) is not Ok and var waited) {
            return waited;
        }

        if (state.Included.Contains(key) || state.Loading.TryGetValue(key, out var loading) && (loading.Job == state.Job || loading == joined)) {
            return found.Package is null ? Result.Ok : Packages.Use(state, found);
        }

        return Interpreter.Include(state, found, path, key, joined);
    }

    private static Word Replacing(Word release) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 4) {
            return Errors.Underflow(4);
        }

        if (!state.TryGetWord(stateStack.Pop(), out var word)) {
            return Errors.Token();
        }

        var method = stateStack.Pop();

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        var name = ReadText(state, address, length).ToString();
        var system = state.FileSystem;
        (Stream Stream, string Temporary, string Target) beside;

        try {
            beside = system.Beside(name, (method & ~Binary) == WriteOnly ? FileAccess.Write : FileAccess.ReadWrite);
        }
        catch (Refusal refusal) {
            return refusal.Error;
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return new Error(-63, $"Unable to make a file beside {name}: {exception.Message}");
        }

        stateStack.Push(state.OpenFile(Fid.Of(beside.Stream, (method & Binary) != 0, (beside.Stream as FileStream)?.Name)));

        var depth = OpenScope(state.Job);

        Register(state, stateStack.Peek(), release);

        var result = EndScope(state, depth, word.Call(state));

        try {
            if (result is Ok) {
                system.Replace(beside.Temporary, beside.Target);
                return result;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            result = new Error(Errors.ReplaceFileFailed, $"Unable to replace {name}: {exception.Message}");
        }

        TemporaryFiles.Delete(system, beside.Temporary);

        return result;
    });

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
                stateStack.Push(state.OpenFile(Fid.Of(stream, binary, (stream as FileStream)?.Name)), 0);
            }
        }
        catch (Refusal refusal) {
            stateStack.Push(0, state.Ior(refusal.Error));
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException && mode == FileMode.Open) {
            stateStack.Push(0, state.Ior(new Error(failure, $"File not found: {name}")));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            stateStack.Push(0, state.Ior(Errors.Unable(failure, $"{(mode == FileMode.Open ? "open" : "create")} {name}", exception)));
        }

        return Result.Ok;
    });

    [Inline]
    private static Word WithFile(long failure, string doing, string? needs, Action<State, Fid> action, int results) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var id = state.Stack.Pop();
        long ior;

        if (state.TryGetFile(id, out var file)) {
            try {
                action(state, file);
                state.Stack.Push(0);
                return Result.Ok;
            }
            catch (Refusal refusal) {
                ior = state.Ior(refusal.Error);
            }
            catch (Interruption interruption) {
                return interruption.Error;
            }
            catch (NotSupportedException exception) when (needs is not null && !Errors.Own(exception)) {
                ior = state.Ior(new Error(failure, $"Requires a file id with {needs}, but {Errors.Fid(id)} has none."));
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException or ObjectDisposedException) {
                ior = state.Ior(Errors.Unable(failure, $"{doing} {Errors.Fid(id)}", exception));
            }
        }
        else {
            ior = state.Ior(state.Unopened(failure, id));
        }

        for (var i = 0; i < results; i++) {
            state.Stack.Push(0);
        }

        state.Stack.Push(ior);
        return Result.Ok;
    });

    [Inline]
    private static Word Positioning(long failure, string what, Action<Fid, long> action) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var id = stateStack.Pop();
        var high = stateStack.Pop();
        var position = DoubleCell(stateStack.Pop(), high);

        if (!state.TryGetFile(id, out var file)) {
            stateStack.Push(state.Ior(state.Unopened(failure, id)));
            return Result.Ok;
        }

        if (position > long.MaxValue) {
            stateStack.Push(state.Ior(new Error(failure, $"Requires a {what} from 0 to {long.MaxValue}, not {(Int128)position}.")));
            return Result.Ok;
        }

        try {
            action(file, (long)position);
            stateStack.Push(0);
        }
        catch (Refusal refusal) {
            stateStack.Push(state.Ior(refusal.Error));
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or ObjectDisposedException) {
            stateStack.Push(
                state.Ior(
                    Errors.Own(exception)
                    ? new Error(failure, exception.Message)
                    : what == "size" && !file.CanWrite
                        ? Errors.Unwritable(failure, id, file)
                        : exception is NotSupportedException
                            ? new Error(failure, $"Requires a file id with a {what}, but {Errors.Fid(id)} has none.")
                            : Errors.Unable(failure, $"set the {what} of {Errors.Fid(id)}", exception)
                )
            );
        }

        return Result.Ok;
    });

    [Inline]
    private static Word Transferring(long failure, bool writes, Action<State, Fid, long, int> transfer, int results) => new(state => {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var id = stateStack.Pop();
        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        long ior;

        if (state.TryGetFile(id, out var file)) {
            var depth = stateStack.Count;
            try {
                transfer(state, file, address, length);
                stateStack.Push(0);
                return Result.Ok;
            }
            catch (Refusal refusal) {
                ior = state.Ior(refusal.Error);
            }
            catch (Interruption interruption) {
                return interruption.Error;
            }
            catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
                ior = state.Ior(Transfer(failure, id, file, writes, exception));
            }

            while (stateStack.Count > depth) {
                stateStack.Pop();
            }
        }
        else {
            ior = state.Ior(state.Unopened(failure, id));
        }

        for (var i = 0; i < results; i++) {
            stateStack.Push(0);
        }

        stateStack.Push(ior);
        return Result.Ok;
    });

    private static Error Transfer(long failure, long id, Fid file, bool writes, Exception exception) =>
        Errors.Own(exception)
        ? new Error(failure, exception.Message)
        : writes && !file.CanWrite
            ? Errors.Unwritable(failure, id, file)
            : !writes && !file.CanRead
                ? Errors.Unreadable(failure, id, file)
                : Errors.Unable(failure, $"{(writes ? "write to" : "read")} {Errors.Fid(id)}", exception);

    private static long Attempt(State state, Action action, long failure, string doing, string name, PathKind kind = PathKind.File) {
        try {
            action();
            return 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return state.Ior(Explained(state.FileSystem, failure, exception, doing, name, kind));
        }
    }

    private static Error Explained(FileSystem system, long failure, Exception exception, string doing, string name, PathKind kind = PathKind.File) =>
        exception is Refusal refusal
        ? refusal.Error
        : exception is FileNotFoundException or DirectoryNotFoundException
            ? system.Kind(name) switch {
                PathKind.None => Errors.NotFound(failure, kind == PathKind.Folder ? "Folder" : "File", name),
                PathKind.Folder when kind == PathKind.File => new Error(failure, $"Requires a file, but {name} is a folder."),
                PathKind.File when kind == PathKind.Folder => new Error(failure, $"Requires a folder, but {name} is a file."),
                _ => Errors.Unable(failure, doing, exception),
            }
            : Errors.Unable(failure, doing, exception);

    private static void Rename(State state, string source, string target) {
        try {
            state.FileSystem.Rename(source, target);
        }
        catch (IOException exception) when (exception is not (FileNotFoundException or DirectoryNotFoundException or Interruption) && !Errors.Own(exception) && state.FileSystem.Kind(target) != PathKind.None) {
            throw new IOException($"Requires a new name, but there's already {target}.");
        }
    }

    private static Result Reading(State state, string name, Func<Fid, Result> read) {
        try {
            var id = state.FileSystem.Open(name, binary: false);

            try {
                return state.TryGetFile(id, out var file) ? read(file) : state.Unopened(Errors.FileError, id);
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
        var left = file.CanSeek ? file.Length - file.Position : -1;

        if (left > 4L * Memory.Limit) {
            return new Error(Errors.AllocateFailed, $"Requires a file of at most {Memory.Limit} characters, but it has {left} bytes, more than that many characters can take even at 4 bytes each.");
        }

        var codes = new long[left >= 0 ? (int)Math.Clamp(left + 1, 1, Memory.Limit) : 4096];
        var count = 0;

        while (true) {
            if (count == codes.Length) {
                if (count == Memory.Limit) {
                    return file.Read(new long[1]) == 0 ? Done() : Errors.TooLong();
                }

                Array.Resize(ref codes, Math.Min(count * 2, Memory.Limit));
            }

            var read = file.Read(codes.AsSpan(count));

            if (read == 0) {
                return Done();
            }

            count += read;
        }

        Result Done() {
            if (!state.Memory.TryHand(count, out var address)) {
                return Errors.Unallocated(count);
            }

            codes.AsSpan(0, count).CopyTo(state.Memory.Span(address, count));
            state.Stack.Push(address, count);

            return Result.Ok;
        }
    }

    private static int Receive(State state, Fid file, long address, int length, bool exact) {
        var chunk = ArrayPool<long>.Shared.Rent(Math.Clamp(length, 1, 1 << 16));

        try {
            var count = 0;

            while (count < length) {
                int read;

                try {
                    read = file.Read(chunk.AsSpan(0, Math.Min(length - count, chunk.Length)));
                }
                catch (Refusal) when (count > 0 && !exact) {
                    break;
                }

                if (read == 0) {
                    break;
                }

                chunk.AsSpan(0, read).CopyTo(state.Memory.Span(address + count, read));
                count += read;

                if (!exact && !file.Fills && !(read == chunk.Length && file.Ready)) {
                    break;
                }
            }

            return count;
        }
        finally {
            ArrayPool<long>.Shared.Return(chunk);
        }
    }

    private static Result Lines(State state, Fid file, Word visit, long limit) {
        static Error Numbered(Error error, long number) =>
            error with { Text = $"Unable to read line {number}: {error.Text}" };

        [MethodImpl(MethodImplOptions.NoInlining)]
        static long Fill(Fid file, StreamFid? bytes, Memory memory, long line, ref long capacity, long limit, ref long code, out bool cut) {
            var room = capacity;
            var next = code;
            var length = 0L;
            var over = false;

            for (; next is >= 0 and not ('\n' or '\r'); next = bytes is not null && bytes.Ascii(out var ascii) ? ascii : file.Read()) {
                if (length == limit) {
                    over = true;
                    continue;
                }

                if (length == room && !memory.TryResize(line, room = Math.Min(room * 2, limit))) {
                    capacity = room;
                    cut = over;
                    return -1;
                }

                memory[line + length++] = next;

                if (bytes is null) {
                    length += file.Line(memory.Span(line + length, (int)(room - length)));
                }
            }

            capacity = room;
            code = next;
            cut = over;
            return length;
        }

        var stack = state.Stack;
        var memory = state.Memory;
        var capacity = Math.Clamp(limit, 1, 256);
        var bytes = Bytes(file);
        var number = 1L;

        var line = memory.Allocate(capacity);

        try {
            var code = file.Read();

            while (code >= 0) {
                var length = Fill(file, bytes, memory, line, ref capacity, limit, ref code, out var cut);

                if (length < 0) {
                    return Numbered(capacity > Memory.Limit ? Errors.TooLong() : Errors.NoBlocks(), number);
                }

                if (code == '\r') {
                    AfterReturn(file);
                }

                stack.Push(line, length);

                if (limit < long.MaxValue) {
                    stack.Push(Flag(cut));
                }

                if (visit.Call(state) is not Ok and var result) {
                    return result;
                }

                if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                    return interrupted;
                }

                number++;

                if (code >= 0) {
                    code = file.Read();
                }
            }

            return Result.Ok;
        }
        catch (Refusal refusal) {
            return Numbered(refusal.Error, number);
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (IOException exception) {
            return Numbered(new Error(Errors.FileError, exception.Message), number);
        }
        catch (NotSupportedException) {
            return Numbered(new Error(Errors.FileError, "Requires a file that can be read."), number);
        }
        finally {
            memory.TryFree(line);
        }
    }

    private static void AfterReturn(Fid file) {
        if (file.Fills || file.Ready) {
            if (file.Peek() == '\n') {
                file.Read();
            }
        }
        else {
            file.Returned = true;
        }
    }

    private static StreamFid? Bytes(Fid file) =>
        file as StreamFid ?? (file as TextFid)?.Inner as StreamFid;

    private static StreamFid? Raw(Fid file) =>
        file is not TextFid { Strict: true } && file.Beneath is StreamFid stream ? stream : null;
}
