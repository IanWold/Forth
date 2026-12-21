namespace Forth;

public static partial class Words {
    private static WordSet DirectoryWords() => new("Directories and paths") {
        ["GET-DIR", """
            ( addr1 u1 -- addr2 u2 )

            Puts the name of the current folder in the buffer at addr1, which has room for u1 characters, and leaves it as a string.
            It leaves 0 0 if the name doesn't fit.

                S" notes" MAKE-DIR THROW  S" notes" SET-DIR THROW
                PAD 256 GET-DIR  + 5 -  5 TYPE  \ notes
                S" .." SET-DIR THROW

            PAD 256 GET-DIR TYPE prints the whole name, such as /home/ada/notes.
            File names that aren't full paths, such as notes.txt or data/notes.txt, are in the current folder.
            It starts as the folder where you ran ians-forth, and SET-DIR changes it.

            GET-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-DIR, OPEN-DIR, PAD
            """
        ] =
            Region((state, address, capacity) => {
                try {
                    var fits = TryPlace(state, address, capacity, Environment.CurrentDirectory, out var length);
                    state.Stack.Push(fits ? address : 0, fits ? length : 0);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    state.Stack.Push(0, 0);
                }
            }),

        ["SET-DIR", """
            ( addr u -- ior )

            Changes the current folder to the one with the name in the string.
            The ior is 0 if it worked or -262 if it didn't.

                S" notes" MAKE-DIR THROW
                S" Hello" S" notes/hello.txt" SPIT-FILE
                S" notes" SET-DIR THROW
                S" hello.txt" FILE-EXISTS? .  \ -1
                S" .." SET-DIR THROW

            After it, every word that takes a file name, such as OPEN-FILE, looks for names that aren't full paths in the new folder.
            INCLUDED and INCLUDE still look in the folder of the file that uses them first, so the files of a program can find each other.
            Commands that SYSTEM, SH-GET and OPEN-PIPE run start in the new folder too.
            Blocks stay in blocks.blk in the folder where Ian's Forth was started.

            SET-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GET-DIR, MAKE-DIR, INCLUDED
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(() => Directory.SetCurrentDirectory(name), Errors.SetDirFailed));
                return Result.Ok;
            }),

        ["OPEN-DIR", """
            ( addr u -- dirid ior )

            Opens the folder with the name in the string, so READ-DIR can read the names of the files and folders in it.
            The folder id dirid stands for the folder until CLOSE-DIR closes it.
            The ior is 0 if it worked or -263 if it didn't.

                S" letters" MAKE-DIR THROW
                S" Bee" S" letters/b.txt" SPIT-FILE
                S" Ant" S" letters/a.txt" SPIT-FILE
                S" letters" OPEN-DIR THROW VALUE LETTERS
                PAD 256 LETTERS READ-DIR THROW DROP  PAD SWAP TYPE  \ a.txt
                LETTERS CLOSE-DIR THROW

            It reads all the names when it opens the folder, so READ-DIR doesn't see files made after that.
            The names are sorted by the numbers of their characters, so B.txt comes before a.txt.

            Under FILE-SYSTEM-EXECUTE, it reads the folder from that file system instead of the disk.

            OPEN-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-DIR, CLOSE-DIR, GLOB
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(state.OpenFolder(new Queue<string>(state.FileSystem.List(name))), 0);
                }
                catch (Refusal refusal) {
                    state.Stack.Push(0, refusal.Error.Code);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    state.Stack.Push(0, Errors.OpenDirFailed);
                }

                return Result.Ok;
            }),
        ["OPEN-DIR-EXECUTE", """
            ( i*x addr u xt -- j*x )

            Opens the folder with the name in the string, as OPEN-DIR does, runs the word with the execution token xt with the folder id on top of the stack, and closes the folder when xt ends, whether it returns or throws.
            The word takes ( i*x dirid -- j*x ).

                S" shelf" MAKE-DIR THROW
                S" Ant" S" shelf/a.txt" SPIT-FILE
                : FIRST-NAME ( dirid -- )  PAD 256 ROT READ-DIR THROW DROP  PAD SWAP TYPE ;
                S" shelf" ' FIRST-NAME OPEN-DIR-EXECUTE  \ a.txt

            It throws OPEN-DIR's ior if it can't open the folder, and CLOSE-DIR's if it can't close it, as SCOPE-EXECUTE throws any release's.

            OPEN-DIR-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DIR, CLOSE-DIR, READ-DIR, SCOPE-EXECUTE
            """
        ] =
            Scoped("OPEN-DIR", Releasing("OPEN-DIR-EXECUTE", "CLOSE-DIR")),

        ["READ-DIR", """
            ( addr u1 dirid -- u2 flag ior )

            Reads the name of the next file or folder in the folder that dirid stands for, which came from OPEN-DIR.
            It puts the name in the buffer at addr, which has room for u1 characters, and leaves its length u2 and true.
            When there are no more names, it leaves 0 and false.
            The ior is 0 if it worked or -264 if it didn't.

                S" fruit" MAKE-DIR THROW
                S" fruit/apples" MAKE-DIR THROW
                S" Ripe" S" fruit/pear.txt" SPIT-FILE
                : .NAMES ( dirid -- )  BEGIN  PAD 256 2 PICK READ-DIR THROW  WHILE  PAD SWAP TYPE SPACE  REPEAT  2DROP ;
                S" fruit" OPEN-DIR THROW  DUP .NAMES  \ apples pear.txt
                CLOSE-DIR THROW

            If the name doesn't fit, it puts as much as fits in the buffer, and leaves u1, true and -264.
            The next READ-DIR reads the same name again, so you can try again with a bigger buffer.
            The names don't include . and .., which some other Forths give for the folder itself and the folder it's in.

            READ-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DIR, CLOSE-DIR, DIR-EXISTS?
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var id = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var capacity)) {
                    return Errors.Range();
                }

                if (!state.TryGetFolder(id, out var entries)) {
                    stateStack.Push(0, 0, Errors.ReadDirFailed);
                }
                else if (!entries.TryPeek(out var name)) {
                    stateStack.Push(0, 0, 0);
                }
                else if (TryPlace(state, address, capacity, name, out var length)) {
                    entries.Dequeue();
                    stateStack.Push(length, -1, 0);
                }
                else {
                    stateStack.Push(length, -1, Errors.ReadDirFailed);
                }

                return Result.Ok;
            }),

        ["CLOSE-DIR", """
            ( dirid -- ior )

            Closes the folder that dirid stands for, which came from OPEN-DIR.
            The ior is 0 if it worked or -265 if it didn't.

                S" boxes" MAKE-DIR THROW
                S" boxes" OPEN-DIR THROW  DUP CLOSE-DIR .  \ 0
                CLOSE-DIR .  \ -265

            CLOSE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DIR, READ-DIR
            """
        ] =
            Take((state, id) => state.Stack.Push(state.CloseFolder(id) ? 0 : Errors.CloseDirFailed)),

        ["MAKE-DIR", """
            ( addr u -- ior )

            Makes a folder with the name in the string, along with any folders it goes in that aren't there yet.
            The ior is 0 if it worked or -266 if it didn't.

                S" reports/2026/december" MAKE-DIR .  \ 0
                S" reports/2026" DIR-EXISTS? .  \ -1

            The ior is also 0 if the folder is already there, but it's -266 if there's a file with that name.

            Under FILE-SYSTEM-EXECUTE, it makes the folder in that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            MAKE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's MKDIR-PARENTS does the same, but also takes the folder's permissions.

            See also: DELETE-DIR, DIR-EXISTS?, SET-DIR
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(() => state.FileSystem.MakeFolder(name), Errors.MakeDirFailed));
                return Result.Ok;
            }),

        ["DELETE-DIR", """
            ( addr u -- ior )

            Deletes the folder with the name in the string.
            The ior is 0 if it worked or -267 if it didn't.

                S" empty" MAKE-DIR THROW
                S" empty" DELETE-DIR .  \ 0
                S" empty" DELETE-DIR .  \ -267

            It only deletes a folder that's empty, so a wrong name can't delete a whole tree of files.
            Delete what's in it first with DELETE-FILE and DELETE-DIR.

            Under FILE-SYSTEM-EXECUTE, it deletes the folder from that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            DELETE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAKE-DIR, DELETE-FILE, GLOB
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(() => state.FileSystem.DeleteFolder(name, recursive: false), Errors.DeleteDirFailed));

                return Result.Ok;
            }),

        ["DELETE-TREE", """
            ( addr u -- ior )

            Deletes the folder with the name in the string, and everything in it.
            The ior is 0 if it worked or -284 if it didn't.

                S" build/pages" MAKE-DIR THROW
                S" Done" S" build/pages/log.txt" SPIT-FILE
                S" build" DELETE-TREE .  \ 0
                S" build" DIR-EXISTS? .  \ 0

            There's no getting the files back, so check the name first.
            It only deletes folders, so use DELETE-FILE for a file.
            A link to another folder is deleted, but not the files in the folder it points to.
            If something in the folder can't be deleted, it leaves -284, and the files it had already deleted are gone.

            Under FILE-SYSTEM-EXECUTE, it deletes the folder from that file system instead of the disk, which only works for DISK and MEMORY-SYSTEM.

            DELETE-TREE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DELETE-DIR, TEMP-DIR, DELETE-FILE
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(() => state.FileSystem.DeleteFolder(name, recursive: true), Errors.DeleteTreeFailed));

                return Result.Ok;
            }),

        ["DIR-EXISTS?", """
            ( addr u -- flag )

            Leaves true if there's a folder with the name in the string, or false if there isn't.

                S" photos" DIR-EXISTS? .  \ 0
                S" photos" MAKE-DIR THROW
                S" photos" DIR-EXISTS? .  \ -1

            It leaves false for a file, so use FILE-EXISTS? to test for a file, or FILE-STATUS to test for either.

            Under FILE-SYSTEM-EXECUTE, it looks in that file system instead of the disk.

            DIR-EXISTS? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-EXISTS?, FILE-STATUS, MAKE-DIR
            """
        ] =
            Text((state, name) => {
                try {
                    state.Stack.Push(Flag(state.FileSystem.Kind(name) == PathKind.Folder));
                    return Result.Ok;
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
            }),

        ["FILENAME-MATCH?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves true if the name in the first string matches the pattern in the second, or false if it doesn't.
            In the pattern, * matches any number of characters, ? matches any one character, and every other character only matches itself.

                S" notes.txt" S" *.txt" FILENAME-MATCH? .  \ -1
                S" notes.md" S" *.txt" FILENAME-MATCH? .  \ 0
                S" day7.log" S" day?.log" FILENAME-MATCH? .  \ -1

            Capital and small letters are different, so *.txt doesn't match NOTES.TXT.
            It only compares strings, so there doesn't need to be a file with the name.

            FILENAME-MATCH? isn't part of the Forth 2012 standard, and Gforth calls it FILENAME-MATCH.

            See also: GLOB, READ-DIR
            """
        ] =
            Regions((state, name, nameLength, pattern, patternLength) => {
                var text = ReadText(state, name, nameLength).ToString();

                state.Stack.Push(Flag(Glob.Matches(text, ReadText(state, pattern, patternLength))));
                return Result.Ok;
            }),

        ["GLOB", """
            ( addr u xt -- )

            Runs the word with the execution token xt on the name of every file and folder that matches the pattern in the string.
            The word gets each name as a string, so it takes ( addr u -- ).

                S" site/posts" MAKE-DIR THROW
                S" Home" S" site/index.md" SPIT-FILE
                S" Hello" S" site/posts/first.md" SPIT-FILE
                S" Plain" S" site/style.css" SPIT-FILE
                : .NAME ( addr u -- )  TYPE SPACE ;
                S" site/*.md" ' .NAME GLOB  \ site/index.md
                S" site/**/*.md" ' .NAME GLOB  \ site/index.md site/posts/first.md

            In the pattern, * matches any number of characters in a name and ? matches any one, as in FILENAME-MATCH?.
            A ** between slashes matches any number of folders, even none, so site/**/*.md finds the .md files in site and in every folder inside it.
            A ** at the end matches everything inside the folder before it.
            Use / between folders, on Windows too.

            It gives the names in sorted order, by the numbers of their characters.
            It finds all of them before it runs the word, so the word can make or delete files.
            A * or ? doesn't match a name that starts with a dot, such as .git, unless the pattern starts with a dot too.
            A ** doesn't go into folders that start with a dot, or follow links to other folders.

            The word can also use what's under the string on the stack, as with EACH-LINE.
            The string only lasts until the word finishes, because GLOB uses the same memory for the next name.

            Under FILE-SYSTEM-EXECUTE, it finds the names in that file system instead of the disk.

            GLOB isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILENAME-MATCH?, OPEN-DIR, EACH-LINE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var token = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var pattern = ReadText(state, address, length).ToString();

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                Result stopped = Result.Ok;
                SortedSet<string> found;

                try {
                    found = state.FileSystem.Glob(pattern, () => state.Interrupted && (stopped = Interrupt(state)) is not Ok);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                if (stopped is not Ok) {
                    return stopped;
                }

                var memory = state.Memory;
                memory.TryAllocate(256, out var buffer);

                try {
                    foreach (var path in found) {
                        stateStack.Push(buffer, memory.Store(buffer, path));

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }
                    }

                    return Result.Ok;
                }
                finally {
                    memory.TryFree(buffer);
                }
            }),

        ["BASENAME", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the name at the end of a path, without the folders before it.

                S" photos/2026/beach.jpg" BASENAME TYPE  \ beach.jpg
                S" notes.txt" BASENAME TYPE  \ notes.txt

            It leaves what comes after the last / in the string, so it's empty if the path ends with /.
            On Windows, \ separates folders too.
            The string is the end of the one it was given, as -TRAILING leaves part of its string, so nothing is copied.

            BASENAME isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's the same as Gforth's BASENAME.

            See also: DIRNAME, EXTENSION, PATH-JOIN
            """
        ] =
            Region((state, address, length) => {
                var start = LastSeparator(state.Memory.Span(address, length)) + 1;

                state.Stack.Push(address + start, length - start);
            }),

        ["DIRNAME", """
            ( addr1 u1 -- addr1 u2 )

            Leaves the folders at the start of a path, up to and including the last /.

                S" photos/2026/beach.jpg" DIRNAME TYPE  \ photos/2026/
                S" notes.txt" DIRNAME NIP .  \ 0

            It's empty when there's no / in the path, which means the name is in the current folder.
            DIRNAME and BASENAME split a path in two, so the two strings together make the whole path.
            On Windows, \ separates folders too.
            The string is the start of the one it was given, so nothing is copied.

            DIRNAME isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's the same as Gforth's DIRNAME, which keeps the / at the end too.

            See also: BASENAME, PATH-JOIN, GET-DIR
            """
        ] =
            Region((state, address, length) => state.Stack.Push(address, LastSeparator(state.Memory.Span(address, length)) + 1)),

        ["EXTENSION", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the end of the name in a path from its last dot, such as .jpg, which usually says what kind of file it is.

                S" photos/beach.jpg" EXTENSION TYPE  \ .jpg
                S" backup.tar.gz" EXTENSION TYPE  \ .gz
                S" README" EXTENSION NIP .  \ 0

            It's empty when the name has no dot, or when its only dot is the first character, as in .gitignore.
            A dot in the name of a folder before it doesn't count.
            Like BASENAME, it leaves part of the string it was given, so subtracting its length leaves the path without it:

                S" notes/report.md" 2DUP EXTENSION NIP - TYPE  \ notes/report

            EXTENSION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BASENAME, DIRNAME, STRING-SUFFIX?
            """
        ] =
            Region((state, address, length) => {
                var path = state.Memory.Span(address, length);
                var start = LastSeparator(path) + 1;
                var dot = path[start..].LastIndexOf('.');

                if (dot > 0) {
                    state.Stack.Push(address + start + dot, length - start - dot);
                }
                else {
                    state.Stack.Push(address + length, 0);
                }
            }),

        ["PATH-JOIN", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the path made of the first path and then the second, with a / between them.

                S" photos" S" beach.jpg" PATH-JOIN TYPE  \ photos/beach.jpg
                S" photos/" S" 2026/beach.jpg" PATH-JOIN TYPE  \ photos/2026/beach.jpg

            It only adds the / when the first path doesn't end with one already, and leaves the other path as it is when either is empty.
            When the second path is a full path, such as /etc/hosts, it leaves the second path alone, because the first doesn't change where it leads.
            It only puts strings together, so the files don't need to exist, and .. stays as it is.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            PATH-JOIN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIRNAME, BASENAME, HOME-DIR, $+!
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                var memory = state.Memory;
                var start = memory.Span(first, firstLength);
                var end = memory.Span(second, secondLength);

                if (start.IsEmpty || end.IsEmpty || Path.IsPathRooted(ReadText(state, second, secondLength))) {
                    return PushCodes(state, end.IsEmpty ? start : end);
                }

                var joined = new long[firstLength + secondLength + 1];
                var at = firstLength;

                start.CopyTo(joined);

                if (!IsSeparator(start[^1])) {
                    joined[at++] = '/';
                }

                end.CopyTo(joined.AsSpan(at));

                return PushCodes(state, joined.AsSpan(0, at + secondLength));
            }),

        ["PROGRAM-PATH", """
            ( addr1 u1 -- addr2 u2 )

            Turns a path relative to the program's main file into a full path that the file words read, so a program finds its data files wherever it's run from.

                S" Hello" S" motd.txt" SPIT-FILE
                S" motd.txt" PROGRAM-PATH SLURP-FILE  2DUP TYPE  DROP FREE THROW  \ Hello

            Before the program is built, the path leads to the file in the main file's folder.
            At the prompt, or in code given with -e before any file, it's relative to the current folder instead.

            In a program made by ians-forth --build, it leads to the file that EMBED or --embed put inside the program, as if the program were a folder that held its files.
            OPEN-FILE, SLURP-FILE, TEMPLATE-FILE, INCLUDED and the other words that read files read them from there, and GLOB, OPEN-DIR and FILE-STATUS find them, so the program works the same before and after it's built.
            They can't be changed, so OPEN-FILE with W/O or R/W leaves an ior, as do the words that write or delete files.

            Paths without PROGRAM-PATH always lead to files on the disk, relative to the current folder, so a built program can still read the user's own files with the same names as the ones inside it.
            A path that's already full, such as /etc/hosts, stays as it is.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            PROGRAM-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EMBED, PATH-JOIN, SLURP-FILE, GLOB, PACKAGE-PATH
            """
        ] =
            Text((state, path) => path.Contains('\0')
                ? Errors.Argument("Requires a path without a null character.")
                : PushText(state, Path.GetFullPath(path, state.Bundle?.Executable ?? Path.GetDirectoryName(state.Main) ?? Environment.CurrentDirectory))
            ),

        ["PACKAGE-PATH", """
            ( addr1 u1 -- addr2 u2 )

            Turns a path relative to a package's folder into a full path that the file words read, so a package finds its own data files wherever the program that uses it is.

                S" motd.txt" ' PACKAGE-PATH CATCH NIP NIP .  \ -21

            It's for a package's own files, as PROGRAM-PATH is for a program's.
            A package with motd.txt in its folder reads it with S" motd.txt" PACKAGE-PATH SLURP-FILE, wherever the program that loads the package is.
            Used while REQUIRE loads a package, it leads to that package's folder.
            In a definition, it leads to the folder of the package that the definition is in, whenever the definition runs, so the program can call it later.

            In a program made by ians-forth --build, it leads inside the program, to the files that EMBED in the package's own project.fth put there, and the words that read files read them from there.
            A path that's already full, such as /etc/hosts, stays as it is.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -21 outside a package's files, as in the example, where PROGRAM-PATH is the one to use.

            PACKAGE-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROGRAM-PATH, REQUIRE, EMBED, SLURP-FILE
            """
        ] =
            Immediate(state => {
                if (state.PackageFolder is not { } folder) {
                    return new Error(Errors.Unsupported, "Only valid in a package's files, while REQUIRE loads them. A program finds its own files with PROGRAM-PATH.");
                }

                if (!state.IsCompiling) {
                    return Joined(state, folder);
                }

                state.Compile(running => Joined(running, folder), new Effect(2, 2));

                return Result.Ok;

                static Result Joined(State state, string folder) {
                    if (state.Stack.Count < 2) {
                        return Errors.Underflow(2);
                    }

                    if (!TryPopRegion(state, out var address, out var length)) {
                        return Errors.Range();
                    }

                    var path = ReadText(state, address, length).ToString();

                    return path.Contains('\0')
                        ? Errors.Argument("Requires a path without a null character.")
                        : PushText(state, Path.GetFullPath(path, folder));
                }
            }),

        ["TEMP-FILE", """
            ( -- addr u )

            Makes a new empty file in the system's folder for temporary files, with a name that no other file has, and leaves its path.

                TEMP-FILE 2DUP FILE-EXISTS? .  \ -1
                DELETE-FILE THROW

            Use it for a file that a program only needs while it runs, such as one to hand to a command.
            Delete it when you've finished with it, because nothing else will.
            On Linux and macOS, only you can read it or write to it.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -37 if it can't make the file.

            TEMP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-DIR, DELETE-FILE
            """
        ] =
            new(state => {
                try {
                    return PushText(state, Path.GetTempFileName());
                }
                catch (IOException exception) {
                    return new Error(Errors.FileError, $"Unable to make a temporary file: {exception.Message}");
                }
            }),

        ["TEMP-DIR", """
            ( -- addr u )

            Makes a new empty folder in the system's folder for temporary files, with a name that nothing else there has, and leaves its path.

                TEMP-DIR 2DUP DIR-EXISTS? .  \ -1
                DELETE-TREE THROW

            Use it for files that a program only needs while it runs, and delete it and everything in it with DELETE-TREE when you've finished.
            On Linux and macOS, only you can see what's in it.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -37 if it can't make the folder.

            TEMP-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-FILE, DELETE-TREE, PATH-JOIN
            """
        ] =
            new(state => {
                try {
                    return PushText(state, Directory.CreateTempSubdirectory("ians-forth-").FullName);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    return new Error(Errors.FileError, $"Unable to make a temporary folder: {exception.Message}");
                }
            }),

        ["HOME-DIR", """
            ( -- addr u )

            Leaves the path of your home folder, such as /home/ada on Linux, /Users/ada on macOS or C:\Users\ada on Windows.

                HOME-DIR NIP 0> .  \ -1

            It comes from the environment variable HOME, or USERPROFILE on Windows.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -21 if that variable isn't set.

            HOME-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CONFIG-DIR, CACHE-DIR, PATH-JOIN, GETENV
            """
        ] =
            new(state => UserFolder(state, "USERPROFILE")),

        ["CONFIG-DIR", """
            ( -- addr u )

            Leaves the path of the folder where programs keep their settings for you, such as ~/.config on Linux, ~/Library/Application Support on macOS, or AppData\Roaming on Windows.

                : SETTINGS ( -- addr u )  CONFIG-DIR S" weather/settings.json" PATH-JOIN ;
                SETTINGS BASENAME TYPE  \ settings.json

            Keep a program's files in a folder of its own in there, named after the program, and make that folder with MAKE-DIR the first time.
            On Linux, the environment variable XDG_CONFIG_HOME can name another folder, as Go's os.UserConfigDir allows too.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -21 if the environment doesn't say where your home folder is.

            CONFIG-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CACHE-DIR, HOME-DIR, PATH-JOIN, MAKE-DIR
            """
        ] =
            new(state => UserFolder(state, "APPDATA", "XDG_CONFIG_HOME", "Library/Application Support", ".config")),

        ["CACHE-DIR", """
            ( -- addr u )

            Leaves the path of the folder where programs keep files they can make again, such as downloads, so they don't have to fetch them every time.
            It's ~/.cache on Linux, ~/Library/Caches on macOS, or AppData\Local on Windows.

                CACHE-DIR NIP 0> .  \ -1

            Keep a program's files in a folder of its own in there, as in CONFIG-DIR, and expect that someone might delete them to make room.
            On Linux, the environment variable XDG_CACHE_HOME can name another folder.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -21 if the environment doesn't say where your home folder is.

            CACHE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CONFIG-DIR, HOME-DIR, PATH-JOIN
            """
        ] =
            new(state => UserFolder(state, "LOCALAPPDATA", "XDG_CACHE_HOME", "Library/Caches", ".cache")),
    };

    private static bool IsSeparator(long code) =>
        code == '/' || code == '\\' && OperatingSystem.IsWindows();

    private static int LastSeparator(ReadOnlySpan<long> path) {
        for (var i = path.Length - 1; i >= 0; i--) {
            if (IsSeparator(path[i])) {
                return i;
            }
        }

        return -1;
    }

    private static Result UserFolder(State state, string windows, string? xdg = null, string? mac = null, string? other = null) =>
        UserPath(windows, xdg, mac, other) is { } path
        ? PushText(state, path)
        : new Error(Errors.Unsupported, $"Requires the environment variable {(OperatingSystem.IsWindows() ? windows : "HOME")}.");

    public static string CacheFolder() =>
        UserPath("LOCALAPPDATA", "XDG_CACHE_HOME", "Library/Caches", ".cache") ?? Path.GetTempPath();

    private static string? UserPath(string windows, string? xdg, string? mac, string? other) {
        var home = Environment.GetEnvironmentVariable(OperatingSystem.IsWindows() ? windows : "HOME");

        if (xdg is not null && !OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable(xdg) is { } set && Path.IsPathRooted(set)) {
            return set;
        }

        if (string.IsNullOrEmpty(home)) {
            return null;
        }

        var under = OperatingSystem.IsWindows() ? null : OperatingSystem.IsMacOS() ? mac : other;

        return under is null ? home : Path.Combine(home, under);
    }
}
