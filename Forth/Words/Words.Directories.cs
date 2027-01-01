namespace Forth;

internal static partial class Words {
    private static WordSet DirectoryWords() => new("Directories and paths") {
        ["get-dir", """
            ( addr1 u1 -- addr2 u2 )

            Puts the name of the current folder in the buffer at addr1, which has room for u1 characters, and leaves it as a string.
            It leaves 0 0 if the name doesn't fit, or if the current folder has been deleted.

                S" notes" MAKE-DIR THROW  S" notes" SET-DIR THROW
                PAD 256 GET-DIR  + 5 -  5 TYPE  \ notes
                S" .." SET-DIR THROW

            PAD 256 GET-DIR TYPE prints the whole name, such as /home/ada/notes.
            File names that aren't full paths, such as notes.txt or data/notes.txt, are in the current folder.
            It starts as the folder where you ran ians-forth, and SET-DIR changes it.

            GET-DIR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SET-DIR, OPEN-DIR, PAD
            """,
            Lifetime.View("The string", "the buffer it was given")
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

        ["set-dir", """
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
            RUN, SYSTEM, OPEN-PROGRAM and the words like them start their programs in the new folder too.
            The current folder belongs to the whole process, so it changes for every task at once.
            PROGRAM-DIR-EXECUTE starts one word's programs in another folder without changing it.
            Blocks stay in blocks.blk in the folder where Ian's Forth was started.

            If the current folder is deleted, by the program or by anything else, names that aren't full paths lead nowhere until SET-DIR is given a full path.
            The words that take a name then leave the ior they leave for a missing file, such as -69 from OPEN-FILE, and FULL-PATH and RELATIVE-PATH throw -263.
            Everything else carries on as before, so an error still shows where it happened.

            SET-DIR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GET-DIR, MAKE-DIR, PROGRAM-DIR-EXECUTE, INCLUDED
            """
        ] =
            Text((state, name) => {
                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                state.Stack.Push(Attempt(state, () => WorkingFolder.Set(name), Errors.SetDirFailed, $"enter {name}", name, PathKind.Folder));
                return Result.Ok;
            }),

        ["open-dir", """
            ( addr u -- dirid ior )

            Opens the folder with the name in the string, so READ-DIR can read the names of the files and folders in it.
            The ior is 0 if it worked, -263 if there's no folder with that name, or -306 if there is but it can't be read.

                S" letters" MAKE-DIR THROW
                S" Bee" S" letters/b.txt" SPIT-FILE
                S" Ant" S" letters/a.txt" SPIT-FILE
                S" letters" OPEN-DIR THROW VALUE LETTERS
                PAD 256 LETTERS READ-DIR THROW DROP  PAD SWAP TYPE  \ a.txt
                LETTERS CLOSE-DIR THROW

            It reads all the names when it opens the folder, so READ-DIR doesn't see files made after that.
            The names are sorted by the numbers of their characters, so B.txt comes before a.txt.

            Under FILE-SYSTEM-EXECUTE, it reads the folder from that file system instead of the disk.

            OPEN-DIR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-DIR, CLOSE-DIR, GLOB
            """,
            Lifetime.Caller("The folder id", "close-dir")
        ] =
            Text((state, name) => {
                var system = state.FileSystem;
                IReadOnlyList<string>? names;
                long ior;

                try {
                    ior = Listed(system, name, system.List, out names) is { } error ? state.Ior(error) : 0;
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                state.Stack.Push(names is null ? 0 : state.OpenFolder(new Queue<string>(names)), ior);

                return Result.Ok;
            }),
        ["open-dir-execute", """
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
            """,
            Lifetime.Lent("folder id", "closed")
        ] =
            Scoped("open-dir", Releasing("open-dir-execute", "close-dir")),

        ["read-dir", """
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

            READ-DIR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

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
                    stateStack.Push(0, 0, state.Ior(state.UnopenedFolder(Errors.ReadDirFailed, id)));
                }
                else if (!entries.TryPeek(out var name)) {
                    stateStack.Push(0, 0, 0);
                }
                else if (TryPlace(state, address, capacity, name, out var length)) {
                    entries.Dequeue();
                    stateStack.Push(length, -1, 0);
                }
                else {
                    stateStack.Push(length, -1, state.Ior(Errors.ReadDirFailed, $"Requires room for {name.EnumerateRunes().Count()} characters, not {capacity}."));
                }

                return Result.Ok;
            }),

        ["close-dir", """
            ( dirid -- ior )

            Closes the folder that dirid stands for, which came from OPEN-DIR.
            The ior is 0 if it worked or -265 if it didn't.

                S" boxes" MAKE-DIR THROW
                S" boxes" OPEN-DIR THROW  DUP CLOSE-DIR .  \ 0
                CLOSE-DIR .  \ -265

            CLOSE-DIR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DIR, READ-DIR
            """
        ] =
            Take((state, id) => state.Stack.Push(state.CloseFolder(id) ? 0 : state.Ior(state.UnopenedFolder(Errors.CloseDirFailed, id)))),

        ["make-dir", """
            ( addr u -- ior )

            Makes a folder with the name in the string, along with any folders it goes in that aren't there yet.
            The ior is 0 if it worked or -266 if it didn't.

                S" reports/2026/december" MAKE-DIR .  \ 0
                S" reports/2026" DIR-EXISTS? .  \ -1

            The ior is also 0 if the folder is already there, but it's -266 if there's a file with that name.

            Under FILE-SYSTEM-EXECUTE, it makes the folder in that file system instead of the disk, which only works for DISK, MEMORY-SYSTEM, CREATE-ZIP-SYSTEM and CREATE-TAR-SYSTEM.

            MAKE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's MKDIR-PARENTS does the same, but also takes the folder's permissions.

            See also: DELETE-DIR, DIR-EXISTS?, SET-DIR
            """
        ] =
            Text((state, name) => {
                state.Stack.Push(Attempt(state, () => MakeFolder(state, name), Errors.MakeDirFailed, $"make {name}", name, PathKind.Folder));
                return Result.Ok;
            }),

        ["delete-dir", """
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
                state.Stack.Push(Attempt(state, () => DeleteFolder(state, name), Errors.DeleteDirFailed, $"delete {name}", name, PathKind.Folder));

                return Result.Ok;
            }),

        ["delete-tree", """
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
                state.Stack.Push(Attempt(state, () => state.FileSystem.DeleteFolder(name, recursive: true), Errors.DeleteTreeFailed, $"delete {name}", name, PathKind.Folder));

                return Result.Ok;
            }),

        ["dir-exists?", """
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

        ["filename-match?", """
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

        ["glob", """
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
            A folder it can't read looks empty to it, with no error, so use EACH-PATH to hear about each folder it can't read.

            The word can also use what's under the string on the stack, as with EACH-LINE.

            Under FILE-SYSTEM-EXECUTE, it finds the names in that file system instead of the disk.

            GLOB isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILENAME-MATCH?, EACH-PATH, OPEN-DIR, EACH-LINE
            """,
            Lifetime.Owner("The string", "GLOB's", "the word finishes, since GLOB uses the same memory for the next name")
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
                var buffer = memory.Allocate(256);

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

        ["each-path", """
            ( addr u xt -- ior )

            Runs the word with the execution token xt on every file, folder and link in the folder named by the string, and in every folder inside it.
            The word takes ( addr2 u2 kind ior1 -- n ), and gets the path, PATH-FILE, PATH-DIR or PATH-LINK, and 0 or an ior that says what went wrong with the path.

                S" pantry/jars" MAKE-DIR THROW
                S" Honey" S" pantry/jars/honey.txt" SPIT-FILE
                S" Rice" S" pantry/rice.txt" SPIT-FILE
                : .PATH ( addr u kind ior -- n )  2DROP TYPE SPACE 0 ;
                S" pantry" ' .PATH EACH-PATH .  \ pantry/jars pantry/jars/honey.txt pantry/rice.txt 0

            The word leaves 0 to go on, which goes into a folder after the word has seen it, SKIP-DIR to skip what's in the folder, or SKIP-ALL to stop the walk with an ior of 0.
            Any other number stops it too, and EACH-PATH leaves that number as its ior, so the word can stop with an ior of its own.
            SKIP-DIR given for a file or a link skips the rest of the folder it's in, as Go's WalkDir does.

            It gives each folder before what's in it, and the names in each folder in sorted order, by the numbers of their characters.
            It gives names that start with a dot too, and doesn't follow links, so a link to a folder comes as PATH-LINK and nothing in it comes at all.
            It reads a folder's names just before it runs the word on the folder, so the word can make or delete files as it goes.

            A folder it can't read comes once, as PATH-DIR with ior1 -306, and the word decides whether to go on, so one folder that only another user can read doesn't stop the walk.
            A folder that went away before EACH-PATH could read it comes with -263, and in a file system made in Forth, a path whose FS-STATUS failed comes as PATH-FILE with that ior.
            The ior is 0 if it worked, -263 if there's no folder with the name in the string, or -306 if there is but it can't be read, and then it doesn't run the word.

            Name the current folder with . or an empty string, and the paths then start with the names in it.
            GLOB finds the paths that match a pattern, but a folder it can't read looks empty to it, while EACH-PATH gives every path with what went wrong.

            Under FILE-SYSTEM-EXECUTE, it walks that file system instead of the disk.

            EACH-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GLOB, FS-DIR, SKIP-DIR, SKIP-ALL, PATH-FILE, PATH-DIR, PATH-LINK, OPEN-DIR
            """,
            Lifetime.Owner("The path", "EACH-PATH's", "the word finishes, since EACH-PATH uses the same memory for the next path")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var start = ReadText(state, address, length).ToString();
                var prefix = Path.TrimEndingDirectorySeparator(start) is "." ? "" : Path.TrimEndingDirectorySeparator(start);
                var system = state.FileSystem;
                IReadOnlyList<PathEntry>? entries;
                long ior;

                try {
                    ior = Listed(system, prefix.Length == 0 ? "." : prefix, system.Entries, out entries) is { } error ? state.Ior(error) : 0;
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                if (entries is null) {
                    stateStack.Push(ior);
                    return Result.Ok;
                }

                var memory = state.Memory;
                var buffer = memory.Allocate(Job.TransientSize);
                List<(string Folder, IReadOnlyList<PathEntry> Entries, int Next)> frames = [(prefix, entries, 0)];

                try {
                    while (frames.Count > 0) {
                        var (folder, listed, next) = frames[^1];

                        if (next == listed.Count) {
                            frames.RemoveAt(frames.Count - 1);
                            continue;
                        }

                        frames[^1] = (folder, listed, next + 1);

                        var entry = listed[next];
                        var path = folder.Length == 0 ? entry.Name : IsSeparator(folder[^1]) ? folder + entry.Name : $"{folder}/{entry.Name}";
                        var error = entry.Error;
                        IReadOnlyList<PathEntry>? inside = null;
                        Error? reason = null;

                        if (entry.Kind == PathKind.Folder) {
                            try {
                                reason = Listed(system, path, system.Entries, out inside);
                                error = reason?.Code ?? 0;
                            }
                            catch (Interruption interruption) {
                                return interruption.Error;
                            }
                        }

                        stateStack.Push(buffer, memory.Store(buffer, path));
                        stateStack.Push(entry.Kind switch { PathKind.Folder => PathDir, PathKind.Link => PathLink, _ => PathFile }, error);

                        if (reason is not null) {
                            state.Given(reason);
                        }

                        var visited = visit.Call(state);

                        if (state.CaughtDepth > state.Depth) {
                            state.Forget(state.Depth + 1);
                        }

                        if (visited is not Ok) {
                            return visited;
                        }

                        if (stateStack.Count < 1) {
                            return Errors.Underflow(1);
                        }

                        var decision = stateStack.Pop();

                        if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }

                        if (decision == 0 && inside is not null) {
                            frames.Add((path, inside, 0));
                        }
                        else if (decision == SkipDir && entry.Kind != PathKind.Folder) {
                            frames.RemoveAt(frames.Count - 1);
                        }
                        else if (decision is not (0 or SkipDir)) {
                            stateStack.Push(decision == SkipAll ? 0 : decision);
                            return Result.Ok;
                        }
                    }

                    stateStack.Push(0);
                    return Result.Ok;
                }
                finally {
                    memory.TryFree(buffer);
                }
            }),

        ["path-file", """
            ( -- n )

            Leaves the number that EACH-PATH gives its word for a file, which is 1.

                S" shed/tools" MAKE-DIR THROW
                S" Spade" S" shed/tools/spade.txt" SPIT-FILE
                : .FILE ( addr u kind ior -- n )  DROP PATH-FILE = IF TYPE ELSE 2DROP THEN 0 ;
                S" shed" ' .FILE EACH-PATH DROP  \ shed/tools/spade.txt

            PATH-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-PATH, PATH-DIR, PATH-LINK
            """
        ] =
            Constant(PathFile),

        ["path-dir", """
            ( -- n )

            Leaves the number that EACH-PATH gives its word for a folder, which is 2.

                S" attic/boxes" MAKE-DIR THROW
                S" Lamp" S" attic/boxes/lamp.txt" SPIT-FILE
                : .FOLDER ( addr u kind ior -- n )  DROP PATH-DIR = IF TYPE ELSE 2DROP THEN 0 ;
                S" attic" ' .FOLDER EACH-PATH DROP  \ attic/boxes

            PATH-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-PATH, PATH-FILE, PATH-LINK, DIR-EXISTS?
            """
        ] =
            Constant(PathDir),

        ["path-link", """
            ( -- n )

            Leaves the number that EACH-PATH gives its word for a link, which is 3.

                PATH-LINK .  \ 3

            A link can lead to a file, to a folder or to nothing at all, and EACH-PATH doesn't follow it, so it gives the link as PATH-LINK whatever it leads to.
            FILE-STATUS and DIR-EXISTS? follow a link, and REAL-PATH leaves the path that it leads to.
            Only the disk has links.

            PATH-LINK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-PATH, PATH-FILE, PATH-DIR, REAL-PATH
            """
        ] =
            Constant(PathLink),

        ["skip-dir", """
            ( -- n )

            Leaves 4, which the word that EACH-PATH runs leaves to skip what's in the folder it was just given.
            Given for a file or a link, it skips the rest of the folder that the file or link is in.

                S" project/.git" MAKE-DIR THROW
                S" [core]" S" project/.git/config" SPIT-FILE
                S" Hello" S" project/readme.txt" SPIT-FILE
                : .SOURCE ( addr u kind ior -- n )  DROP DROP  2DUP S" /.git" STRING-SUFFIX? IF 2DROP SKIP-DIR EXIT THEN  TYPE SPACE 0 ;
                S" project" ' .SOURCE EACH-PATH .  \ project/readme.txt 0

            SKIP-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's named after Go's fs.SkipDir, which does the same.

            See also: EACH-PATH, SKIP-ALL
            """
        ] =
            Constant(SkipDir),

        ["skip-all", """
            ( -- n )

            Leaves 5, which the word that EACH-PATH runs leaves to stop the walk, and EACH-PATH then leaves 0, as it does when it reaches the end.

                S" library/a" MAKE-DIR THROW
                S" Atlas" S" library/a/atlas.txt" SPIT-FILE
                S" Bible" S" library/b.txt" SPIT-FILE
                : FIRST-FILE ( addr u kind ior -- n )  DROP PATH-FILE = IF TYPE SPACE SKIP-ALL ELSE 2DROP 0 THEN ;
                S" library" ' FIRST-FILE EACH-PATH .  \ library/a/atlas.txt 0

            A word that stops with any other number makes it EACH-PATH's ior instead, which suits an ior that says why it stopped.

            SKIP-ALL isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's named after Go's fs.SkipAll, which does the same.

            See also: EACH-PATH, SKIP-DIR
            """
        ] =
            Constant(SkipAll),

        ["basename", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the name at the end of a path, without the folders before it.

                S" photos/2026/beach.jpg" BASENAME TYPE  \ beach.jpg
                S" notes.txt" BASENAME TYPE  \ notes.txt

            It leaves what comes after the last / in the string, so it's empty if the path ends with /.
            On Windows, \ separates folders too.
            The string is the end of the one it was given, as -TRAILING leaves part of its string, so nothing is copied.

            BASENAME is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIRNAME, EXTENSION, PATH-JOIN
            """,
            Lifetime.View()
        ] =
            Region((state, address, length) => {
                var start = LastSeparator(state.Memory.Span(address, length)) + 1;

                state.Stack.Push(address + start, length - start);
            }),

        ["dirname", """
            ( addr1 u1 -- addr1 u2 )

            Leaves the folders at the start of a path, up to and including the last /.

                S" photos/2026/beach.jpg" DIRNAME TYPE  \ photos/2026/
                S" notes.txt" DIRNAME NIP .  \ 0

            It's empty when there's no / in the path, which means the name is in the current folder.
            DIRNAME and BASENAME split a path in two, so the two strings together make the whole path.
            On Windows, \ separates folders too.
            The string is the start of the one it was given, so nothing is copied.

            DIRNAME is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BASENAME, PATH-JOIN, GET-DIR
            """,
            Lifetime.View()
        ] =
            Region((state, address, length) => state.Stack.Push(address, LastSeparator(state.Memory.Span(address, length)) + 1)),

        ["extension", """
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
            """,
            Lifetime.View()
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

        ["path-join", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the path made of the first path and then the second, with a / between them.

                S" photos" S" beach.jpg" PATH-JOIN TYPE  \ photos/beach.jpg
                S" photos/" S" 2026/beach.jpg" PATH-JOIN TYPE  \ photos/2026/beach.jpg

            It only adds the / when the first path doesn't end with one already, and leaves the other path as it is when either is empty.
            When the second path is a full path, such as /etc/hosts, it leaves the second path alone, because the first doesn't change where it leads.
            It only puts strings together, so the files don't need to exist, and .. stays as it is.


            PATH-JOIN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIRNAME, BASENAME, HOME-DIR, $+!
            """,
            Lifetime.ShortLived()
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

        ["path-clean", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the shortest path that leads where the path in the string does, worked out from the text alone, as Go's filepath.Clean does.

                S" notes//2026/./first.txt" PATH-CLEAN TYPE  \ notes/2026/first.txt
                S" notes/drafts/../first.txt" PATH-CLEAN TYPE  \ notes/first.txt
                S" ../notes/" PATH-CLEAN TYPE  \ ../notes

            It leaves out each . and each extra /, and each .. along with the name before it.
            A .. at the start of a relative path stays, since it leads out of the current folder, while one just after the / of a full path goes, since nothing is above the top.
            It leaves . for an empty path, or one that cleans away to nothing, such as a/.., and keeps a full path full.

            The file words read a path as PATH-CLEAN leaves it, but a program given the path doesn't, and follows a link before the .. after it.
            So if notes/drafts is a link to a folder somewhere else, a program reads notes/drafts/../first.txt from that folder's parent, which REAL-PATH finds.

            On Windows, \ separates folders too, and it leaves / between them.

            PATH-CLEAN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FULL-PATH, RELATIVE-PATH, REAL-PATH, PATH-JOIN
            """,
            Lifetime.ShortLived()
        ] =
            Text((state, path) => {
                var windows = OperatingSystem.IsWindows();
                var root = windows ? Path.GetPathRoot(path) ?? "" : path.StartsWith('/') ? "/" : "";
                var full = root.Length > 0 && (root[0] is '/' or '\\' || Path.IsPathFullyQualified(path));
                List<string> parts = [];

                foreach (var part in path[root.Length..].Split(windows ? ['/', '\\'] : ['/'])) {
                    switch (part) {
                        case "" or ".":
                            break;
                        case "..":
                            if (parts.Count > 0 && parts[^1] != "..") {
                                parts.RemoveAt(parts.Count - 1);
                            }
                            else if (!full) {
                                parts.Add("..");
                            }

                            break;
                        default:
                            parts.Add(part);
                            break;
                    }
                }

                var start = root.Replace('\\', '/');
                var clean = full && parts.Count > 0 && !start.EndsWith('/') ? $"{start}/{string.Join('/', parts)}" : start + string.Join('/', parts);

                return PushText(state, clean.Length == 0 ? "." : clean);
            }),

        ["full-path", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the full path of the path in the string, which starts from the top of the disk, so it leads to the same place from any folder.
            A path that isn't full is in the current folder, which SET-DIR changes.

                S" /usr/local/../bin/" FULL-PATH TYPE  \ /usr/bin
                S" notes.txt" FULL-PATH  2DUP BASENAME TYPE  \ notes.txt
                DIRNAME 1- PAD 256 GET-DIR COMPARE .  \ 0

            It cleans the path as PATH-CLEAN does, from the text alone, so .. takes away the name before it even if that's a link, and REAL-PATH follows links instead.
            It doesn't need the file to exist.

            It always works on the disk, even under FILE-SYSTEM-EXECUTE, since other file systems have no current folder.
            On Windows, it starts with the drive, such as C:\, and leaves \ between folders, as the system does.
            It throws exception -24 if the path has a null character in it, or -263 if the path isn't full and the current folder has been deleted.

            FULL-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PATH-CLEAN, RELATIVE-PATH, REAL-PATH, GET-DIR, PROGRAM-PATH
            """,
            Lifetime.ShortLived()
        ] =
            Text((state, path) => path.Contains('\0')
                ? Errors.Argument("Requires a path without a null character.")
                : WorkingFolder.TryFull(path.Length == 0 ? "." : path, out var full)
                    ? PushText(state, Path.TrimEndingDirectorySeparator(full))
                    : WorkingFolder.Gone()
            ),

        ["relative-path", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the path that leads from the folder in the second string to the place that the first leads to, so the first path is written from the second.

                S" site/posts/first.md" S" site" RELATIVE-PATH TYPE  \ posts/first.md
                S" site/style.css" S" site/posts" RELATIVE-PATH TYPE  \ ../style.css
                S" site" S" site" RELATIVE-PATH TYPE  \ .

            It takes the path first and the folder second, as Python's os.path.relpath does, which is the other way round from Go's filepath.Rel.
            Either can be full or in the current folder, since it makes both full first, as FULL-PATH does, so the files don't need to exist.
            It leaves / between folders, on Windows too.

            On Windows and macOS, capital and small letters count as the same, as their file systems usually take them.
            It throws exception -24 if no path leads from one to the other, as for two paths on different drives on Windows, or if a path has a null character in it.
            It throws -263 if a path isn't full and the current folder has been deleted.

            RELATIVE-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FULL-PATH, PATH-CLEAN, PATH-JOIN
            """,
            Lifetime.ShortLived()
        ] =
            Regions((state, path, pathLength, folder, folderLength) => {
                var target = ReadText(state, path, pathLength).ToString();
                var from = ReadText(state, folder, folderLength).ToString();

                if (target.Contains('\0') || from.Contains('\0')) {
                    return Errors.Argument("Requires paths without a null character.");
                }

                if (!WorkingFolder.TryFull(from.Length == 0 ? "." : from, out var start) || !WorkingFolder.TryFull(target.Length == 0 ? "." : target, out var end)) {
                    return WorkingFolder.Gone();
                }

                var relative = Path.TrimEndingDirectorySeparator(Path.GetRelativePath(start, end));

                return Path.IsPathRooted(relative)
                    ? Errors.Argument($"Requires two paths that a relative path joins, but {target} and {from} are on different drives.")
                    : PushText(state, OperatingSystem.IsWindows() ? relative.Replace('\\', '/') : relative);
            }),

        ["real-path", """
            ( addr1 u1 -- addr2 u2 ior )

            Leaves the full path of the file or folder that the path in the string leads to, asking the system at each step, so it follows every link on the way, as other programs do.
            The ior is 0 if it worked or -67 if the path doesn't lead to a file or folder, as for a link to nothing, and then the string is empty.

                S" cellar/wine" MAKE-DIR THROW
                S" ln" S" -s" S" cellar/wine" S" racks" 4 RUN DROP FREE THROW
                S" racks/.." REAL-PATH THROW BASENAME TYPE  \ cellar
                S" racks/.." PATH-CLEAN TYPE  \ .

            The file words read racks/.. as PATH-CLEAN leaves it, the current folder, while a program goes into the folder that racks leads to and then up, to cellar.
            So give a path to REAL-PATH before handing it to a program and to the file words both, when it might go through a link.

            It always asks the disk, even under FILE-SYSTEM-EXECUTE, since other file systems have no links.
            On Windows, it follows symbolic links and junctions.
            It throws exception -24 if the path has a null character in it.

            REAL-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FULL-PATH, PATH-CLEAN, PATH-LINK, EACH-PATH
            """,
            Lifetime.ShortLived()
        ] =
            Text((state, path) => {
                if (path.Contains('\0')) {
                    return Errors.Argument("Requires a path without a null character.");
                }

                var real = state.Bundle?.EmbeddedFile(path) is not null || state.Bundle?.EmbeddedFolder(path) is not null ? Path.GetFullPath(path) : Resolve(path);

                if (real is null) {
                    state.Stack.Push(0, 0, state.Ior(Errors.NotFound(-67, "File or folder", path)));
                    return Result.Ok;
                }

                if (PushText(state, real) is not Ok and var failed) {
                    return failed;
                }

                state.Stack.Push(0);
                return Result.Ok;

                static string? Resolve(string path) {
                    var full = Path.IsPathFullyQualified(path) ? path : Path.IsPathRooted(path) ? Path.GetFullPath(path) : WorkingFolder.Remember() is { } folder ? Path.Join(folder, path) : null;

                    if (full is null) {
                        return null;
                    }

                    var root = Path.GetPathRoot(full) ?? "";
                    List<string> pending = [];
                    var current = root;
                    var links = 0;

                    Push(full[root.Length..]);

                    try {
                        while (pending.Count > 0) {
                            var part = pending[^1];
                            pending.RemoveAt(pending.Count - 1);

                            if (part is "" or ".") {
                                continue;
                            }

                            if (part == "..") {
                                if (!Directory.Exists(current)) {
                                    return null;
                                }

                                current = Path.GetDirectoryName(current) ?? current;
                                continue;
                            }

                            var next = Path.Join(current, part);
                            var file = new FileInfo(next);

                            if (file.LinkTarget is not { } target) {
                                if (!file.Exists && !Directory.Exists(next)) {
                                    return null;
                                }

                                current = next;
                            }
                            else if (++links > 40) {
                                return null;
                            }
                            else if (Path.IsPathFullyQualified(target)) {
                                current = Path.GetPathRoot(target) ?? "";
                                Push(target[current.Length..]);
                            }
                            else {
                                Push(target);
                            }
                        }
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                        return null;
                    }

                    return current;

                    void Push(string rest) {
                        var parts = rest.Split(OperatingSystem.IsWindows() ? ['/', '\\'] : ['/']);

                        for (var i = parts.Length - 1; i >= 0; i--) {
                            pending.Add(parts[i]);
                        }
                    }
                }
            }),

        ["program-path", """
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


            PROGRAM-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EMBED, PATH-JOIN, SLURP-FILE, GLOB, PACKAGE-PATH
            """,
            Lifetime.ShortLived()
        ] =
            Text((state, path) => path.Contains('\0')
                ? Errors.Argument("Requires a path without a null character.")
                : (state.Bundle?.Executable ?? Path.GetDirectoryName(state.Main)) is { } folder
                    ? PushText(state, Path.GetFullPath(path, folder))
                    : WorkingFolder.TryFull(path, out var full)
                        ? PushText(state, full)
                        : WorkingFolder.Gone()
            ),

        ["package-path", """
            ( addr1 u1 -- addr2 u2 )

            Turns a path relative to a package's folder into a full path that the file words read, so a package finds its own data files wherever the program that uses it is.

                S" motd.txt" ' PACKAGE-PATH CATCH NIP NIP .  \ -21

            It's for a package's own files, as PROGRAM-PATH is for a program's.
            A package with motd.txt in its folder reads it with S" motd.txt" PACKAGE-PATH SLURP-FILE, wherever the program that loads the package is.
            Used while REQUIRE loads a package, it leads to that package's folder.
            In a definition, it leads to the folder of the package that the definition is in, whenever the definition runs, so the program can call it later.

            In a program made by ians-forth --build, it leads inside the program, to the files that EMBED in the package's own project.fth put there, and the words that read files read them from there.
            A path that's already full, such as /etc/hosts, stays as it is.

            It throws exception -21 outside a package's files, as in the example, where PROGRAM-PATH is the one to use.

            PACKAGE-PATH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROGRAM-PATH, REQUIRE, EMBED, SLURP-FILE
            """,
            Lifetime.ShortLived()
        ] =
            Immediate(state => {
                if (state.Job.PackageFolder is not { } folder) {
                    return new Error(Errors.Unsupported, "Only valid in a package's files, while require loads them. A program finds its own files with program-path.");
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

        ["temp-file", """
            ( -- addr u )

            Makes a new empty file in the system's folder for temporary files, with a name that no other file has, and leaves its path.

                TEMP-FILE 2DUP FILE-EXISTS? .  \ -1
                DELETE-FILE THROW

            Use it for a file that a program only needs while it runs, such as one to hand to a command.
            Delete it when you've finished with it, because nothing else will, or let TEMP-FILE-EXECUTE or DELETE-LATER delete it for you.
            On Linux and macOS, only you can read it or write to it.
            Its name starts with ians-forth- and ends with .tmp, such as /tmp/ians-forth-k3x9a2.tmp on Linux, so a file left behind is easy to find.

            It throws exception -37 if it can't make the file.

            TEMP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-FILE-EXECUTE, TEMP-DIR, DELETE-FILE, DELETE-LATER
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                try {
                    return PushText(state, TemporaryFiles.MakeFile());
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    return new Error(Errors.FileError, $"Unable to make a temporary file: {exception.Message}");
                }
            }),
        ["temp-file-execute", """
            ( i*x xt -- j*x )

            Makes a new empty file for temporary files, as TEMP-FILE does, runs the word with the execution token xt with the file's path on top of the stack, and deletes the file when xt ends, whether it returns or throws.
            The word takes ( i*x addr u -- j*x ).

                : SORTED ( addr u -- )  S\" pear\napple\n" 2OVER SPIT-FILE  S" sort" 2SWAP 2 RUN  2DUP TYPE  DROP FREE THROW ;
                ' SORTED TEMP-FILE-EXECUTE  \ apple
                \ pear

            The path lasts until xt ends, as the file does.
            If xt has already deleted or renamed the file, there's nothing to delete, and if the file can't be deleted, it throws -64 as SCOPE-EXECUTE throws any release's error.
            A task stopped by KILL or TIMEOUT-EXECUTE deletes the file as it ends, but a program stopped by SIGKILL leaves it, since nothing runs then.
            It throws -37 if it can't make the file.

            TEMP-FILE-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-FILE, TEMP-DIR-EXECUTE, DELETE-LATER, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file", "deleted")
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (!state.TryGetWord(state.Stack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                string path;

                try {
                    path = TemporaryFiles.MakeFile();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    return new Error(Errors.FileError, $"Unable to make a temporary file: {exception.Message}");
                }

                return Lending(state, "temp-file-execute", path, word);
            }),

        ["temp-dir", """
            ( -- addr u )

            Makes a new empty folder in the system's folder for temporary files, with a name that nothing else there has, and leaves its path.

                TEMP-DIR 2DUP DIR-EXISTS? .  \ -1
                DELETE-TREE THROW

            Use it for files that a program only needs while it runs, and delete it and everything in it with DELETE-TREE when you've finished, or let TEMP-DIR-EXECUTE or DELETE-LATER delete it for you.
            On Linux and macOS, only you can see what's in it.
            Its name starts with ians-forth-, as TEMP-FILE's does.

            It throws exception -37 if it can't make the folder.

            TEMP-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-DIR-EXECUTE, TEMP-FILE, DELETE-TREE, PATH-JOIN
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                try {
                    return PushText(state, TemporaryFiles.MakeFolder());
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    return new Error(Errors.FileError, $"Unable to make a temporary folder: {exception.Message}");
                }
            }),
        ["temp-dir-execute", """
            ( i*x xt -- j*x )

            Makes a new empty folder for temporary files, as TEMP-DIR does, runs the word with the execution token xt with the folder's path on top of the stack, and deletes the folder and everything in it when xt ends, whether it returns or throws.
            The word takes ( i*x addr u -- j*x ).

                : BUILD-PAGE ( addr u -- )  2DUP S" page.html" PATH-JOIN  S" <p>Hi</p>" 2SWAP SPIT-FILE  S" page.html" PATH-JOIN SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
                ' BUILD-PAGE TEMP-DIR-EXECUTE  \ <p>Hi</p>

            It deletes the folder as DELETE-TREE does, so a link in it is deleted, but not what the link points to.
            The path lasts until xt ends, as the folder does.
            If xt has already deleted or renamed the folder, there's nothing to delete, and if something in it can't be deleted, it throws -284 as SCOPE-EXECUTE throws any release's error.
            A task stopped by KILL or TIMEOUT-EXECUTE deletes the folder as it ends, but a program stopped by SIGKILL leaves it, since nothing runs then.
            It throws -37 if it can't make the folder.

            TEMP-DIR-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMP-DIR, TEMP-FILE-EXECUTE, DELETE-LATER, DELETE-TREE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("folder", "deleted")
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (!state.TryGetWord(state.Stack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (state.Inspecting) {
                    return Errors.Inspecting();
                }

                string path;

                try {
                    path = TemporaryFiles.MakeFolder();
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    return new Error(Errors.FileError, $"Unable to make a temporary folder: {exception.Message}");
                }

                return Lending(state, "temp-dir-execute", path, word);
            }),

        ["home-dir", """
            ( -- addr u )

            Leaves the path of your home folder, such as /home/ada on Linux, /Users/ada on macOS or C:\Users\ada on Windows.

                HOME-DIR NIP 0> .  \ -1

            It comes from the environment variable HOME, or USERPROFILE on Windows.
            It throws exception -21 if that variable isn't set.

            HOME-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CONFIG-DIR, CACHE-DIR, PATH-JOIN, GETENV
            """,
            Lifetime.ShortLived()
        ] =
            new(state => UserFolder(state, "USERPROFILE")),

        ["config-dir", """
            ( -- addr u )

            Leaves the path of the folder where programs keep their settings for you, such as ~/.config on Linux, ~/Library/Application Support on macOS, or AppData\Roaming on Windows.

                : SETTINGS ( -- addr u )  CONFIG-DIR S" weather/settings.json" PATH-JOIN ;
                SETTINGS BASENAME TYPE  \ settings.json

            Keep a program's files in a folder of its own in there, named after the program, and make that folder with MAKE-DIR the first time.
            On Linux, the environment variable XDG_CONFIG_HOME can name another folder, as Go's os.UserConfigDir allows too.

            It throws exception -21 if the environment doesn't say where your home folder is.

            CONFIG-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CACHE-DIR, HOME-DIR, PATH-JOIN, MAKE-DIR
            """,
            Lifetime.ShortLived()
        ] =
            new(state => UserFolder(state, "APPDATA", "XDG_CONFIG_HOME", "Library/Application Support", ".config")),

        ["cache-dir", """
            ( -- addr u )

            Leaves the path of the folder where programs keep files they can make again, such as downloads, so they don't have to fetch them every time.
            It's ~/.cache on Linux, ~/Library/Caches on macOS, or AppData\Local on Windows.

                CACHE-DIR NIP 0> .  \ -1

            Keep a program's files in a folder of its own in there, as in CONFIG-DIR, and expect that someone might delete them to make room.
            On Linux, the environment variable XDG_CACHE_HOME can name another folder.

            It throws exception -21 if the environment doesn't say where your home folder is.

            CACHE-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CONFIG-DIR, HOME-DIR, PATH-JOIN
            """,
            Lifetime.ShortLived()
        ] =
            new(state => UserFolder(state, "LOCALAPPDATA", "XDG_CACHE_HOME", "Library/Caches", ".cache")),
    };

    private const long PathFile = 1;
    private const long PathDir = 2;
    private const long PathLink = 3;
    private const long SkipDir = 4;
    private const long SkipAll = 5;

    private static void MakeFolder(State state, string name) {
        try {
            state.FileSystem.MakeFolder(name);
        }
        catch (IOException exception) when (exception is not (FileNotFoundException or DirectoryNotFoundException or Interruption) && !Errors.Own(exception) && state.FileSystem.Kind(name) == PathKind.File) {
            throw new IOException($"Requires a folder, but {name} is a file.");
        }
    }

    private static void DeleteFolder(State state, string name) {
        try {
            state.FileSystem.DeleteFolder(name, recursive: false);
        }
        catch (IOException exception) when (exception is not (FileNotFoundException or DirectoryNotFoundException or Interruption) && !Errors.Own(exception) && Filled(state.FileSystem, name)) {
            throw new IOException($"Requires an empty folder, but {name} has files or folders in it.");
        }
    }

    private static bool Filled(FileSystem system, string name) {
        try {
            return system.List(name).Count > 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return false;
        }
    }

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
