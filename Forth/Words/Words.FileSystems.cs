namespace Forth;

internal static partial class Words {
    private static WordSet FileSystemWords() => new("File systems") {
        ["DISK", """
            ( -- fs )

            Leaves the disk as a file system, a value of FILE-SYSTEM, which is the one that the file words use unless FILE-SYSTEM-EXECUTE gives them another.

                S" Hello" S" hello.txt" SPIT-FILE
                S" hello.txt" DISK FS-STATUS . .  \ 0 0

            Its paths are the ones OPEN-FILE takes, so they can be relative to the current folder, full, or have .. in them, unlike the paths of other file systems.
            In a program made by ians-forth --build, it has the files inside the program as well, at the paths PROGRAM-PATH gives.
            FREE leaves it as it is, and gives the ior for memory that ALLOCATE didn't reserve.

            DISK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-SYSTEM-EXECUTE, MEMORY-SYSTEM, FILE-SYSTEM, PROGRAM-PATH
            """
        ] =
            Constant(DiskSystem.Address),

        ["FILE-SYSTEM-EXECUTE", """
            ( i*x fs xt -- j*x )

            Runs the word with the execution token xt with fs as the file system that the words that read files by name read from, so they read files in memory, in a zip or tar file, or in a file system made in Forth, in place of the disk.

                MEMORY-SYSTEM VALUE FAKE
                : SETUP ( -- )  S" 42" S" answer.txt" SPIT-FILE ;
                FAKE ' SETUP FILE-SYSTEM-EXECUTE
                : ANSWER ( -- )  S" answer.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
                FAKE ' ANSWER FILE-SYSTEM-EXECUTE  \ 42
                S" answer.txt" FILE-EXISTS? .  \ 0

            OPEN-FILE, SLURP-FILE, READ-CSV, TEMPLATE-FILE, INCLUDED, REQUIRE, GLOB, EACH-PATH, OPEN-DIR, FILE-STATUS, FILE-EXISTS?, DIR-EXISTS?, COPY-FILE and the archive words such as UNZIP-FILE all use it, so a word written for files on the disk works on any file system.
            The words that change files, such as CREATE-FILE, SPIT-FILE, DELETE-FILE and MAKE-DIR, give their ior or throw unless fs is DISK or a MEMORY-SYSTEM, since the others only read.
            FILE-MODIFIED, FILE-MODE and SET-FILE-MODE work only on DISK and a MEMORY-SYSTEM.
            Paths in other file systems start at the file system's top folder and have / between folders, and one that starts with / or has .. in it is refused, so a path can't lead out of the file system.
            Packages still come from the disk, and SET-DIR, PROGRAM-PATH, FULL-PATH, REAL-PATH, TEMP-FILE and the words that run commands still work on the disk.

            Afterwards, the words use the file system they used before, even if the word throws an exception.
            Only the task that runs it changes file systems, so other tasks keep theirs.
            While a method of a file system made in Forth runs, the words use the file system from before FILE-SYSTEM-EXECUTE, so a method can read the disk with OPEN-FILE.
            It throws exception -269 if fs isn't a value of FILE-SYSTEM.

            FILE-SYSTEM-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DISK, MEMORY-SYSTEM, ZIP-SYSTEM, TAR-SYSTEM, FILE-SYSTEM, OUTFILE-EXECUTE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var word)) {
                    return Errors.Token();
                }

                if (!state.TryGetSystem(stateStack.Pop(), out var system) || system is ForthSystem { Implemented: false }) {
                    return new Error(Errors.InvalidHandle, "Requires a value of FILE-SYSTEM.");
                }

                var job = state.Job;
                var mount = job.Mount;

                job.Mount = new Mount(system, mount);

                try {
                    return word.Call(state);
                }
                finally {
                    job.Mount = mount;
                }
            }),

        ["MEMORY-SYSTEM", """
            ( -- fs )

            Leaves a new file system that keeps its files in memory, and is empty until a word writes files to it under FILE-SYSTEM-EXECUTE.
            A test can give it to a word in place of the disk, with the files the word reads, and then look at what the word wrote, without touching the disk.

                MEMORY-SYSTEM VALUE NOTES
                : SETUP ( -- )  S" todo" MAKE-DIR THROW  S" Buy milk" S" todo/today.txt" SPIT-FILE ;
                NOTES ' SETUP FILE-SYSTEM-EXECUTE
                : .NAME ( addr u -- )  TYPE SPACE ;
                S" todo" NOTES ' .NAME FS-DIR THROW  \ today.txt

            CREATE-FILE, OPEN-FILE, SPIT-FILE, COPY-FILE, DELETE-FILE, RENAME-FILE, MAKE-DIR, DELETE-DIR, DELETE-TREE and HTTP-SAVE change its files as they change the disk's, so a file can't be made in a folder that isn't there yet.
            FILE-MODIFIED gives the time by the clock of the task that last changed the file or folder, so under FAKE-CLOCK-EXECUTE it's the fake time, which a test can check.
            FILE-MODE and SET-FILE-MODE keep the permissions of each file and folder, which start as 644 and 755 in octal, but nothing checks them, so a file that only its owner may read can still be read.
            Its files go when the file system does.

            MEMORY-SYSTEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-SYSTEM-EXECUTE, DISK, FILE-SYSTEM, FREE
            """,
            Lifetime.Caller("The file system", "FREE")
        ] =
            new(state => {
                state.Stack.Push(state.Memory.Hand(new MemorySystem(state)));
                return Result.Ok;
            }),
        ["MEMORY-SYSTEM-EXECUTE", """
            ( i*x xt -- j*x )

            Makes a new, empty file system in memory, as MEMORY-SYSTEM does, runs the word with the execution token xt with the file system on top of the stack, and gives it back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x fs -- j*x ).

                : SETUP ( -- )  S" 42" S" answer.txt" SPIT-FILE ;
                : .ANSWER ( -- )  S" answer.txt" SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
                : CHECK-ANSWER ( fs -- )  DUP ['] SETUP FILE-SYSTEM-EXECUTE  ['] .ANSWER FILE-SYSTEM-EXECUTE ;
                ' CHECK-ANSWER MEMORY-SYSTEM-EXECUTE  \ 42

            It doesn't make the file system the one that the file words use, so give it to FILE-SYSTEM-EXECUTE for that, as CHECK-ANSWER does.

            MEMORY-SYSTEM-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MEMORY-SYSTEM, FILE-SYSTEM-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file system", "freed")
        ] =
            Scoped("MEMORY-SYSTEM", Releasing("MEMORY-SYSTEM-EXECUTE", "FREE"), ior: false),

        ["ZIP-SYSTEM", """
            ( fileid -- fs )

            Reads the list of files in the zip file that fileid stands for, and leaves the zip file as a file system, a value of FILE-SYSTEM.
            If site.zip holds a web page and its style sheet:

                S" site.zip" R/O BIN OPEN-FILE THROW VALUE SITE-ZIP
                SITE-ZIP ZIP-SYSTEM VALUE SITE
                : .PAGE ( -- )  S" index.html" SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
                SITE ' .PAGE FILE-SYSTEM-EXECUTE  \ <h1>Hello</h1>
                SITE FREE THROW  SITE-ZIP CLOSE-FILE THROW

            A file opened in it unpacks as it's read, so it can be bigger than ALLOCATE can reserve, and more than one can be open at once.
            REPOSITION-FILE back unpacks the file again from its start, and forward unpacks what it skips, so a file is quickest read from start to end.
            The read that reaches the end of a file checks its CRC32, and if the file is damaged, READ-FILE leaves the ior -70, and SLURP-FILE and SLURP-FID throw -37, with a message that says what's wrong.
            The zip file stays yours, and has to stay open while the file system is used, so close it with CLOSE-FILE only after giving back the file system.
            Files whose names start with / or have .. in them aren't in the file system, so it can't lead outside itself.
            Only / separates folders, so a name with a \ in it, such as C:\notes.txt, is a file of that name at the top, as the zip file writes it.
            It reads zip files of up to 1,000,000 files, listed in at most 64 MiB.
            It throws exception -269 if fileid isn't a READER and a SEEKER, as a file from OPEN-FILE is, -289 if it isn't a zip file, is damaged or goes past those limits, or -37 if it can't read it.

            ZIP-SYSTEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TAR-SYSTEM, EACH-ZIP-FILE, UNZIP-FILE, FILE-SYSTEM-EXECUTE, FS-OPEN
            """,
            Lifetime.Caller("The file system", "FREE")
        ] =
            Take((state, id) => Archive(state, id, "zip file", file => new ZipSystem(state, id, file))),
        ["ZIP-SYSTEM-EXECUTE", """
            ( i*x fileid xt -- j*x )

            Reads the zip file that fileid stands for as a file system, as ZIP-SYSTEM does, runs the word with the execution token xt with the file system on top of the stack, and gives the file system back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x fs -- j*x ).
            If site.zip holds a web page:

                : .PAGE ( -- )  S" index.html" SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
                : SHOW ( fs -- )  ['] .PAGE FILE-SYSTEM-EXECUTE ;
                : SHOW-ZIP ( fileid -- )  ['] SHOW ZIP-SYSTEM-EXECUTE ;
                S" site.zip" R/O BIN ' SHOW-ZIP OPEN-FILE-EXECUTE  \ <h1>Hello</h1>

            The zip file stays open, so close it afterwards, as OPEN-FILE-EXECUTE does here.

            ZIP-SYSTEM-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ZIP-SYSTEM, TAR-SYSTEM-EXECUTE, FILE-SYSTEM-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file system", "freed")
        ] =
            Scoped("ZIP-SYSTEM", Releasing("ZIP-SYSTEM-EXECUTE", "FREE"), ior: false),

        ["TAR-SYSTEM", """
            ( fileid -- fs )

            Reads the names of the files in the tar file that fileid stands for, and leaves the tar file as a file system, a value of FILE-SYSTEM.
            If site.tar.gz holds a web page and its style sheet:

                S" site.tar.gz" R/O BIN OPEN-FILE THROW VALUE SITE-TAR
                SITE-TAR TAR-SYSTEM VALUE SITE
                : .NAME ( addr u -- )  TYPE SPACE ;
                S" site" SITE ' .NAME FS-DIR THROW  \ css index.html
                SITE FREE THROW  SITE-TAR CLOSE-FILE THROW

            It reads a tar file compressed with gzip, such as a .tar.gz or .tgz file, as well as one that isn't.
            It reads the whole tar file once, to find where each file in it starts, and if it holds more than one file with a name, the file system has the last, as tar does when it unpacks them all.
            A file opened in it is read from the tar file as it's read, so it can be bigger than ALLOCATE can reserve, and more than one can be open at once.
            In a tar file that isn't compressed, REPOSITION-FILE goes straight to any place in a file.
            In a compressed one, the first read of a file unpacks the tar file from its start up to the file, REPOSITION-FILE back unpacks it from the start again, and forward unpacks what it skips, so EACH-TAR-ENTRY is quicker for reading every file in turn.
            The tar file stays yours, and has to stay open while the file system is used, so close it with CLOSE-FILE only after giving back the file system.
            Links aren't in the file system, and neither are files whose names start with / or have .. in them, so it can't lead outside itself.
            Only / separates folders, so a name with a \ in it, such as C:\notes.txt, is a file of that name at the top, as the tar file writes it.
            A long name or an extended header can be at most 1 MiB, and TIMEOUT-EXECUTE and Ctrl+C stop it partway through a big tar file.
            It throws exception -269 if fileid isn't a READER and a SEEKER, as a file from OPEN-FILE is, -289 if it isn't a tar file or is damaged, with the byte where the damage starts, or -37 if it can't read it.

            TAR-SYSTEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ZIP-SYSTEM, EACH-TAR-ENTRY, EACH-TAR-FILE, UNTAR-FILE, FILE-SYSTEM-EXECUTE, FS-DIR
            """,
            Lifetime.Caller("The file system", "FREE")
        ] =
            Take((state, id) => Archive(state, id, "tar file", file => new TarSystem(state, id, file))),
        ["TAR-SYSTEM-EXECUTE", """
            ( i*x fileid xt -- j*x )

            Reads the tar file that fileid stands for as a file system, as TAR-SYSTEM does, runs the word with the execution token xt with the file system on top of the stack, and gives the file system back with FREE when xt ends, whether it returns or throws.
            The word takes ( i*x fs -- j*x ).
            If site.tar.gz holds a web page and its style sheet:

                : .NAME ( addr u -- )  TYPE SPACE ;
                : SITE-NAMES ( fs -- )  S" site" ROT ['] .NAME FS-DIR THROW ;
                : LIST-TAR ( fileid -- )  ['] SITE-NAMES TAR-SYSTEM-EXECUTE ;
                S" site.tar.gz" R/O BIN ' LIST-TAR OPEN-FILE-EXECUTE  \ css index.html

            The tar file stays open, so close it afterwards, as OPEN-FILE-EXECUTE does here.

            TAR-SYSTEM-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TAR-SYSTEM, ZIP-SYSTEM-EXECUTE, FILE-SYSTEM-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file system", "freed")
        ] =
            Scoped("TAR-SYSTEM", Releasing("TAR-SYSTEM-EXECUTE", "FREE"), ior: false),

        ["FS-OPEN", """
            ( addr u fam fs -- fileid ior )

            Opens the file with the name in the string in the file system fs, as OPEN-FILE opens one, and leaves a number fileid that stands for it.
            The number fam is R/O, or R/O BIN to read bytes, since a file system only reads.
            The ior is 0 if it worked or -69 if it didn't.

                S" site.zip" R/O BIN OPEN-FILE THROW VALUE SITE-ZIP
                SITE-ZIP ZIP-SYSTEM VALUE SITE
                S" css/style.css" R/O SITE FS-OPEN THROW VALUE STYLE
                STYLE SLURP-FID  2DUP TYPE  DROP FREE THROW  \ body {}
                STYLE CLOSE-FILE THROW  SITE FREE THROW  SITE-ZIP CLOSE-FILE THROW

            FILE-SYSTEM-EXECUTE makes OPEN-FILE and the other words use one file system, and FS-OPEN reads another at the same time, such as files in a zip file that a word compares with the disk.

            It's the selector of FILE-SYSTEM, so it also opens a file in a file system made in Forth.
            The method gets the path with / between folders and no .., and leaves any file id, such as one from OPEN-FILE or S>FILE, or a value of READER made in Forth.
            A nonzero ior from the method comes out of FS-OPEN and OPEN-FILE as their ior, and words without one, such as SLURP-FILE, throw it.

            FS-OPEN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-FILE, FS-DIR, FS-STATUS, FILE-SYSTEM, FILE-SYSTEM-EXECUTE
            """,
            Lifetime.Caller("The file id", "CLOSE-FILE")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                var value = stateStack.Pop();
                var method = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var name = ReadText(state, address, length).ToString();

                if (!state.TryGetSystem(value, out var system)) {
                    stateStack.Push(0, Errors.InvalidHandle);
                    return Result.Ok;
                }

                if ((method & ~Binary) != ReadOnly) {
                    stateStack.Push(0, -69);
                    return Result.Ok;
                }

                try {
                    stateStack.Push(system.Open(name, (method & Binary) != 0), 0);
                }
                catch (Refusal refusal) {
                    stateStack.Push(0, refusal.Error.Code);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InsufficientMemoryException) {
                    stateStack.Push(0, -69);
                }

                return Result.Ok;
            }),
        ["FS-OPEN-EXECUTE", """
            ( i*x addr u fam fs xt -- j*x )

            Opens the file with the name in the string in the file system fs, as FS-OPEN does, runs the word with the execution token xt with the file id on top of the stack, and closes the file when xt ends, whether it returns or throws.
            The word takes ( i*x fileid -- j*x ).
            If site.zip holds a style sheet:

                : .STYLE ( fileid -- )  SLURP-FID  2DUP TYPE  DROP FREE THROW ;
                : STYLE ( fs -- )  >R S" css/style.css" R/O R> ['] .STYLE FS-OPEN-EXECUTE ;
                : SHOW-STYLE ( fileid -- )  ['] STYLE ZIP-SYSTEM-EXECUTE ;
                S" site.zip" R/O BIN ' SHOW-STYLE OPEN-FILE-EXECUTE  \ body {}

            It throws FS-OPEN's ior if it can't open the file.

            FS-OPEN-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FS-OPEN, OPEN-FILE-EXECUTE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("file id", "closed")
        ] =
            Scoped("FS-OPEN", Releasing("FS-OPEN-EXECUTE", "CLOSE-FILE")),

        ["FS-DIR", """
            ( addr u fs xt -- ior )

            Runs the word with the execution token xt on the name of each file and folder in the folder named by the string in the file system fs.
            The word takes ( addr2 u2 -- ), and gets the names in sorted order, by the numbers of their characters.
            The ior is 0 if it worked, -263 if there's no folder with that name, or -306 if there is but it can't be read, as when only another user may read it.

                S" site.zip" R/O BIN OPEN-FILE THROW VALUE SITE-ZIP
                SITE-ZIP ZIP-SYSTEM VALUE SITE
                : .NAME ( addr u -- )  TYPE SPACE ;
                S" ." SITE ' .NAME FS-DIR THROW  \ css index.html
                SITE FREE THROW  SITE-ZIP CLOSE-FILE THROW

            Name the top folder with . or an empty string.
            The names are only the last part of each path, as READ-DIR gives them.

            It's the selector of FILE-SYSTEM, so it also lists a folder in a file system made in Forth.
            The method gets the path with . for the top folder, and runs the word on each name in any order, since FS-DIR sorts them.
            OPEN-DIR, READ-DIR, GLOB and EACH-PATH use it to read a file system's folders.

            FS-DIR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-DIR, GLOB, FS-OPEN, FS-STATUS, FILE-SYSTEM
            """,
            Lifetime.Owner("Each name", "FS-DIR's", "the word finishes, since FS-DIR uses the same memory for the next name")
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var value = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var name = ReadText(state, address, length).ToString();
                IReadOnlyList<string>? names;
                long ior;

                if (!state.TryGetSystem(value, out var system)) {
                    stateStack.Push(Errors.InvalidHandle);
                    return Result.Ok;
                }

                try {
                    ior = Listed(system, name, system.List, out names);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }

                if (names is null) {
                    stateStack.Push(ior);
                    return Result.Ok;
                }

                if (EachText(state, names, visit) is not Ok and var stopped) {
                    return stopped;
                }

                stateStack.Push(0);

                return Result.Ok;
            }),

        ["FS-STATUS", """
            ( addr u fs -- flag ior )

            Tests whether there's a file or folder with the name in the string in the file system fs, as FILE-STATUS does.
            The flag is true for a folder and false for a file, and the ior is 0 if there's either or -67 if there's neither.
            A link counts as what it leads to, so a link to nothing is neither.

                S" site.zip" R/O BIN OPEN-FILE THROW VALUE SITE-ZIP
                SITE-ZIP ZIP-SYSTEM VALUE SITE
                S" css" SITE FS-STATUS . .  \ 0 -1
                S" index.html" SITE FS-STATUS . .  \ 0 0
                S" missing.txt" SITE FS-STATUS . .  \ -67 0
                SITE FREE THROW  SITE-ZIP CLOSE-FILE THROW

            It's the selector of FILE-SYSTEM, so it also tests a path in a file system made in Forth.
            The method gets the path with . for the top folder, and leaves an ior for a path that isn't there.
            FILE-STATUS, FILE-EXISTS?, DIR-EXISTS?, GLOB and EACH-PATH use it.

            FS-STATUS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FILE-STATUS, FILE-EXISTS?, DIR-EXISTS?, FS-OPEN, FILE-SYSTEM
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var value = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var name = ReadText(state, address, length).ToString();

                if (!state.TryGetSystem(value, out var system)) {
                    stateStack.Push(0, Errors.InvalidHandle);
                    return Result.Ok;
                }

                try {
                    var kind = system.Status(name);
                    stateStack.Push(Flag(kind == PathKind.Folder), kind == PathKind.None ? -67 : 0);
                }
                catch (Refusal refusal) {
                    stateStack.Push(0, refusal.Error.Code);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
                    stateStack.Push(0, -67);
                }

                return Result.Ok;
            }),

        ["FILE-SYSTEM", """
            ( -- interface )

            An interface for a tree of files that the file words read, as Go's io/fs has, with FS-OPEN, FS-DIR and FS-STATUS as its selectors.
            DISK, MEMORY-SYSTEM, ZIP-SYSTEM and TAR-SYSTEM leave values of it, and so does an implementation of FILE-SYSTEM in Forth, which FILE-SYSTEM-EXECUTE then makes the file words read.

            This one has a hello.txt in every folder:

                BEGIN-IMPLEMENTATION HELLO-SYSTEM
                    FILE-SYSTEM IMPLEMENTATION
                    : FS-OPEN ( addr u fam fs -- fileid ior )  2DROP 2DROP  S" Hello!" S>FILE 0 ;
                    : FS-DIR ( addr u fs xt -- ior )  NIP NIP NIP  S" hello.txt" ROT EXECUTE  0 ;
                    : FS-STATUS ( addr u fs -- flag ior )  DROP  S" hello.txt" STRING-SUFFIX? 0= 0 ;
                END-IMPLEMENTATION
                : .FILE ( addr u -- )  2DUP TYPE ." : "  SLURP-FILE  2DUP TYPE  DROP FREE THROW ;
                : .TEXT-FILES ( -- )  S" *.txt" ['] .FILE GLOB ;
                0 HELLO-SYSTEM ' .TEXT-FILES FILE-SYSTEM-EXECUTE  \ hello.txt: Hello!

            Each method gets the path with / between folders and . for the top folder, and never one that starts with / or has .. in it.
            The methods leave an ior, and a nonzero one comes out of the selectors and the file words with an ior, and words without one, such as SLURP-FILE, throw it.
            A file system made in Forth only reads, so the words that change files give their ior or throw while FILE-SYSTEM-EXECUTE uses it.

            FILE-SYSTEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FS-OPEN, FS-DIR, FS-STATUS, FILE-SYSTEM-EXECUTE, IMPLEMENTATION
            """
        ] =
            Interface.FileSystem,
    };

    private static long Listed<T>(FileSystem system, string folder, Func<string, T> read, out T? listed) where T : class {
        listed = null;

        try {
            listed = read(folder);
            return 0;
        }
        catch (Refusal refusal) {
            return refusal.Error.Code;
        }
        catch (Exception exception) when (exception is (IOException and not Interruption) or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return system.Unlisted(folder);
        }
    }

    private static Result Archive(State state, long id, string kind, Func<Fid, FileSystem> read) {
        if (!state.TryGetFile(id, out var file)) {
            return new Error(Errors.FileError, "Invalid file.");
        }

        if (!file.CanRead || !file.CanSeek) {
            return new Error(Errors.InvalidHandle, "Requires a value of READER and SEEKER.");
        }

        try {
            state.Stack.Push(state.Memory.Hand(read(file)));
            return Result.Ok;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
            return ArchiveError($"the {kind}", exception);
        }
    }
}
