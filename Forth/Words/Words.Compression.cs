namespace Forth;

internal static partial class Words {
    private static WordSet CompressionWords() => new("Compression and archives") {
        ["DEFLATE", """
            ( addr1 u1 -- addr2 u2 )

            Compresses the bytes in the string with deflate, the compression that zip files, gzip and PNG pictures use, and leaves the compressed bytes as a string.

                S" la la la la la la la la la la la la" DUP .  DEFLATE  DUP .  DROP  \ 35 6

            INFLATE unpacks them again:

                S" la la la la la la la la la la la la" DEFLATE INFLATE TYPE  \ la la la la la la la la la la la la

            The bytes are raw deflate data, without a header or a checksum, as zip files hold them.
            Use GZIP instead for a file that other programs unpack.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            DEFLATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: INFLATE, GZIP, >UTF8
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushBytes(state, Deflate.Compress(bytes))),

        ["INFLATE", """
            ( addr1 u1 -- addr2 u2 )

            Unpacks deflate data, and leaves the bytes it held as a string.
            It reads the raw data that DEFLATE makes, and data with zlib's header and checksum, which Python's zlib.compress makes:

                S" 789cf348cdc9c90700058c01f5" HEX> INFLATE TYPE  \ Hello

            It tells the two apart by zlib's header, and checks zlib's Adler-32 checksum.
            PNG pictures, and HTTP answers sent with Content-Encoding: deflate, have zlib's header.
            Use UTF8> on it if the bytes are text with letters outside ASCII.
            It throws exception -39 if the data ends before it should, as data still arriving can, -288 if it's damaged or the string goes on after the data ends, and -59 if it unpacks to more than a string can hold, so a small file that unpacks to something huge fails rather than filling memory.
            The message gives the byte where the data ends or goes wrong.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            INFLATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DEFLATE, GUNZIP, UNZIP-FILE, UTF8>
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => {
                try {
                    using var stream = new InflateStream(new MemoryStream(bytes), InflateStream.IsZlib(bytes));

                    return Unpack(state, stream);
                }
                catch (CutOff exception) {
                    return new Error(Errors.EndOfFile, exception.Message);
                }
                catch (Corrupt exception) {
                    return new Error(Errors.InvalidCompressed, exception.Message);
                }
                catch (NotSupportedException exception) {
                    return new Error(Errors.Unsupported, exception.Message);
                }
            }),

        ["GZIP", """
            ( addr1 u1 -- addr2 u2 )

            Compresses the bytes in the string, and leaves them in the gzip format as a string, ready to write to a .gz file that gzip and other programs can unpack.

                S" hello.txt.gz" W/O BIN CREATE-FILE THROW VALUE PACKED
                S" Hello, gzip" GZIP PACKED WRITE-FILE THROW
                PACKED CLOSE-FILE THROW
                S" gzip -dc hello.txt.gz" SYSTEM  \ Hello, gzip

            Open the file with BIN, as above, so that the bytes go into it as they are.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            GZIP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GUNZIP, DEFLATE, BIN, >UTF8
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushBytes(state, Deflate.Gzip(bytes))),

        ["GUNZIP", """
            ( addr1 u1 -- addr2 u2 )

            Unpacks gzip data, and leaves the bytes it held as a string.

                S" 1f8b08000000000002fff348cdc9c907008289d1f705000000" HEX> GUNZIP TYPE  \ Hello

            It checks the CRC32 and the length that gzip keeps at the end, and the header's own CRC16 when the header has one, and unpacks one gzip member after another if there are several.
            Use UTF8> on it if the bytes are text with letters outside ASCII, and OPEN-GUNZIP to read a big .gz file a line at a time instead.
            It throws exception -39 if the data ends before it should, even before the header, -288 if it isn't gzip or is damaged, and -59 if it unpacks to more than a string can hold.
            The message gives the byte where the data ends or goes wrong.
            A name or a comment in the gzip header can be at most 1 MiB, 1,048,576 bytes, so a header can't keep it reading for ever.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            GUNZIP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GZIP, OPEN-GUNZIP, INFLATE, UTF8>
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => {
                try {
                    using var stream = new GunzipStream(new MemoryStream(bytes));

                    return Unpack(state, stream);
                }
                catch (CutOff exception) {
                    return new Error(Errors.EndOfFile, exception.Message);
                }
                catch (Corrupt exception) {
                    return new Error(Errors.InvalidCompressed, exception.Message);
                }
            }),

        ["OPEN-GUNZIP", """
            ( fileid1 -- fileid2 ior )

            Leaves a file fileid2 that unpacks the gzip data in the open file fileid1 as it's read, so EACH-LINE and READ-LINE go through a .gz file without unpacking it all into memory first.

                S" seq 3 | gzip > numbers.gz" SYSTEM
                S" numbers.gz" R/O OPEN-FILE THROW VALUE PACKED
                PACKED OPEN-GUNZIP THROW VALUE NUMBERS
                : .LINE ( addr u -- )  TYPE SPACE ;
                NUMBERS ' .LINE EACH-LINE  \ 1 2 3
                NUMBERS CLOSE-FILE THROW  PACKED CLOSE-FILE THROW

            The file id fileid1 comes from OPEN-FILE, OPEN-PIPE, S>FILE or a socket, or is a file id made in Forth.
            It stays yours and stays open, as Go's gzip.NewReader leaves the file it reads, so close fileid2 first and then fileid1, and don't read fileid1 yourself in between.
            The ior is 0 if it worked, so you can use THROW after it.
            It's -21 for STDIN, STDOUT or STDERR, so use STDIN >BYTES for what's piped in, -37 if fileid1 isn't open, and -269 if fileid1 doesn't read, as a file opened with W/O doesn't.
            Then fileid2 is 0, and fileid1 stays open.
            It reads the bytes beneath any text in fileid1, as >BYTES leaves them, and the new file gives bytes, so put OPEN-TEXT over it to read UTF-8 text with characters beyond ASCII.
            If the data isn't gzip, or is damaged or cut off, reading the new file fails as reading a damaged file does: READ-FILE leaves the ior -70, READ-LINE leaves -71, and words that throw, such as EACH-LINE and SLURP-FID, throw -37 with a message that says what's wrong.
            It checks what GUNZIP checks, and a name or a comment in the gzip header can be at most 1 MiB, as GUNZIP explains.

            OPEN-GUNZIP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GUNZIP, EACH-LINE, READ-LINE, OPEN-FILE, CLOSE-FILE
            """,
            Lifetime.Caller("The new file id", "CLOSE-FILE")
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var file)) {
                    state.Stack.Push(0, Errors.FileError);
                    return Result.Ok;
                }

                if (id is >= State.StandardInput and <= State.StandardError) {
                    state.Stack.Push(0, Errors.Unsupported);
                    return Result.Ok;
                }

                if (!file.CanRead) {
                    state.Stack.Push(0, Errors.InvalidHandle);
                    return Result.Ok;
                }

                state.Stack.Push(state.OpenFile(new StreamFid(new GunzipStream(new FidStream(file.Beneath, () => { })))), 0);

                return Result.Ok;
            }),
        ["OPEN-GUNZIP-EXECUTE", """
            ( i*x fileid1 xt -- j*x )

            Makes a file that unpacks the gzip data in fileid1 as it's read, as OPEN-GUNZIP does, runs the word with the execution token xt with the new file id on top of the stack, and closes it when xt ends, whether it returns or throws.
            The word takes ( i*x fileid2 -- j*x ).

                S" seq 3 | gzip > counted.gz" SYSTEM
                : .LINES ( fileid -- )  [: TYPE SPACE ;] EACH-LINE ;
                : UNPACKED ( fileid -- )  ['] .LINES OPEN-GUNZIP-EXECUTE ;
                S" counted.gz" R/O ' UNPACKED OPEN-FILE-EXECUTE  \ 1 2 3

            fileid1 stays open, as it does for OPEN-GUNZIP, so close it afterwards, as OPEN-FILE-EXECUTE does here.
            It throws OPEN-GUNZIP's ior if it can't read fileid1.

            OPEN-GUNZIP-EXECUTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: OPEN-GUNZIP, OPEN-FILE-EXECUTE, EACH-LINE, SCOPE-EXECUTE
            """,
            Lifetime.Lent("new file id", "closed")
        ] =
            Scoped("OPEN-GUNZIP", Releasing("OPEN-GUNZIP-EXECUTE", "CLOSE-FILE")),

        ["EACH-ZIP-FILE", """
            ( addr u xt -- )

            Runs the word with the execution token xt on the name of each file in the zip file named by the string.
            The word takes ( addr2 u2 -- ).
            If site.zip holds a web page and its style sheet:

                : .NAME ( addr u -- )  TYPE CR ;
                S" site.zip" ' .NAME EACH-ZIP-FILE
                \ index.html
                \ css/style.css

            Names of files in folders have / between the parts, as zip files keep them, and folders aren't listed on their own.
            Each name is as the zip file writes it, so one from a zip file made to cause trouble can start with /, or hold .. or a \, as in ../../notes.txt.
            Nothing here writes to the disk by those names, so check a name before using it as a path there.
            Copy it with SAVE-MEM or $! if you need it for longer.
            It reads zip files of up to 1,000,000 files, listed in at most 64 MiB.
            It throws exception -38 if there's no zip file with that name, -289 if it isn't a zip file, is damaged or goes past those limits, or -37 if it can't read it.

            Under FILE-SYSTEM-EXECUTE, it reads the zip file from that file system instead of the disk, and ZIP-SYSTEM makes a zip file a file system of its own.

            EACH-ZIP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UNZIP-FILE, EACH-TAR-FILE
            """,
            Lifetime.Owner("The name", "EACH-ZIP-FILE's", "the word finishes, since EACH-ZIP-FILE uses the same memory for the next name")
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

                var name = ReadText(state, address, length).ToString();
                List<ZipEntry> entries;

                try {
                    using var file = state.FileSystem.Read(name);
                    entries = Zip.Entries(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return ArchiveError(name, exception);
                }

                return EachText(state, entries.Where(entry => !entry.Name.EndsWith('/')).Select(entry => entry.Name), visit);
            }),

        ["UNZIP-FILE", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves what's in the file named by the first string, from the zip file named by the second.
            If site.zip holds a web page and its style sheet:

                S" index.html" S" site.zip" UNZIP-FILE  2DUP TYPE  DROP FREE THROW  \ <h1>Hello</h1>

            Name a file in a folder with / between the parts, as EACH-ZIP-FILE gives it, such as css/style.css.
            It leaves the bytes as they are, so use UTF8> on them if they're text with letters outside ASCII.
            A .xlsx spreadsheet or a .docx document is a zip file of XML, so UNZIP-FILE and the XML words read them.
            It reads files that are stored as they are or compressed with deflate, which is what zip programs make, and checks their CRC32.
            It throws exception -38 if there's no zip file or no file in it with that name, -289 if it isn't a zip file, is damaged or holds more than EACH-ZIP-FILE allows, -21 if the file is encrypted or compressed some other way, -59 if it's bigger than ALLOCATE can reserve, or -37 if it can't read it.
            The memory for the file grows as it unpacks, so a zip file that claims a bigger size than it holds fails without reserving that much.

            Under FILE-SYSTEM-EXECUTE, it reads the zip file from that file system instead of the disk, and ZIP-SYSTEM makes a zip file a file system of its own.

            UNZIP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-ZIP-FILE, UNTAR-FILE, INFLATE, UTF8>, FREE
            """,
            Lifetime.Caller("The string", "FREE")
        ] =
            Regions((state, address, length, zipAddress, zipLength) => {
                var member = ReadText(state, address, length).ToString();
                var name = ReadText(state, zipAddress, zipLength).ToString();
                byte[] data;

                try {
                    using var file = state.FileSystem.Read(name);
                    ZipEntry? found = null;

                    foreach (var entry in Zip.Entries(file)) {
                        if (entry.Name == member && !member.EndsWith('/')) {
                            found = entry;
                        }
                    }

                    if (found is null) {
                        return new Error(Errors.MissingFile, $"File not found: {member} in {name}");
                    }

                    data = Zip.Extract(file, found, Memory.Limit);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InsufficientMemoryException) {
                    return ArchiveError(name, exception);
                }

                return PushAllocated(state, data);
            }),

        ["EACH-TAR-FILE", """
            ( addr u xt -- )

            Runs the word with the execution token xt on the name of each file in the tar file named by the string.
            The word takes ( addr2 u2 -- ).
            If site.tar.gz holds a web page and its style sheet:

                : .NAME ( addr u -- )  TYPE CR ;
                S" site.tar.gz" ' .NAME EACH-TAR-FILE
                \ site/index.html
                \ site/css/style.css

            It reads a tar file compressed with gzip, such as a .tar.gz or .tgz file, as well as one that isn't.
            Names of files in folders have / between the parts, and folders and links aren't listed.
            Each name is as the tar file writes it, so one from a tar file made to cause trouble can start with /, or hold .. or a \, as in ../../notes.txt.
            Nothing here writes to the disk by those names, so check a name before using it as a path there.
            Copy it with SAVE-MEM or $! if you need it for longer.

            It reads the tar file as it goes, so it runs the word on each file before it reaches any damage further on, and then throws.
            A program that has to know the whole tar file is sound before it acts on any of it can run EACH-TAR-FILE once to check, and again to act.
            A long name or an extended header can be at most 1 MiB, and TIMEOUT-EXECUTE and Ctrl+C stop it partway through a big tar file.
            It throws exception -38 if there's no tar file with that name, -289 if it isn't a tar file or is damaged, with the byte where the damage starts, or -37 if it can't read it.

            Under FILE-SYSTEM-EXECUTE, it reads the tar file from that file system instead of the disk, and TAR-SYSTEM makes a tar file a file system of its own.

            EACH-TAR-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UNTAR-FILE, EACH-ZIP-FILE
            """,
            Lifetime.Owner("The name", "EACH-TAR-FILE's", "the word finishes, since EACH-TAR-FILE uses the same memory for the next name")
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

                var name = ReadText(state, address, length).ToString();

                try {
                    using var stream = TarReader.Open(state.FileSystem.Read(name));

                    return EachText(state, Files(new TarReader(stream, TarReader.Checking(state))), visit);

                    static IEnumerable<string> Files(TarReader reader) {
                        while (reader.Next()) {
                            if (reader.IsFile) {
                                yield return reader.Name;
                            }
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return ArchiveError(name, exception);
                }
            }),

        ["UNTAR-FILE", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves what's in the file named by the first string, from the tar file named by the second.
            If site.tar.gz holds a web page and its style sheet:

                S" site/index.html" S" site.tar.gz" UNTAR-FILE  2DUP TYPE  DROP FREE THROW  \ <h1>Hello</h1>

            It reads a tar file compressed with gzip, such as a .tar.gz or .tgz file, as well as one that isn't.
            Name a file in a folder with / between the parts, as EACH-TAR-FILE gives it.
            If the tar file holds more than one file with the name, it leaves the last, as tar does when it unpacks them all.
            It leaves the bytes as they are, so use UTF8> on them if they're text with letters outside ASCII.
            It throws exception -38 if there's no tar file or no file in it with that name, -289 if it isn't a tar file or is damaged, with the byte where the damage starts, -59 if the file is bigger than ALLOCATE can reserve, or -37 if it can't read it.
            It reads the whole tar file, so TIMEOUT-EXECUTE and Ctrl+C stop it partway through a big one.

            Under FILE-SYSTEM-EXECUTE, it reads the tar file from that file system instead of the disk, and TAR-SYSTEM makes a tar file a file system of its own.

            UNTAR-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-TAR-FILE, UNZIP-FILE, UTF8>, FREE
            """,
            Lifetime.Caller("The string", "FREE")
        ] =
            Regions((state, address, length, tarAddress, tarLength) => {
                var member = ReadText(state, address, length).ToString();
                var name = ReadText(state, tarAddress, tarLength).ToString();
                byte[]? data = null;

                while (member.StartsWith("./", StringComparison.Ordinal)) {
                    member = member[2..];
                }

                try {
                    using var stream = TarReader.Open(state.FileSystem.Read(name));
                    var reader = new TarReader(stream, TarReader.Checking(state));

                    while (reader.Next()) {
                        if (!reader.IsFile || reader.Name != member) {
                            continue;
                        }

                        if (reader.Size > Memory.Limit) {
                            return new Error(-59, $"Requires a file of at most {Memory.Limit} bytes, but {member} has {reader.Size}.");
                        }

                        data = reader.Data(reader.Size);
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return ArchiveError(name, exception);
                }

                return data is null ? new Error(Errors.MissingFile, $"File not found: {member} in {name}") : PushAllocated(state, data);
            }),
    };

    private static Result PushAllocated(State state, ReadOnlySpan<byte> bytes) {
        if (bytes.Length > Memory.Limit) {
            return Errors.TooLong();
        }

        if (!state.Memory.TryHand(bytes.Length, out var address)) {
            return Errors.Thrown(-59);
        }

        var cells = state.Memory.Span(address, bytes.Length);

        for (var i = 0; i < bytes.Length; i++) {
            cells[i] = bytes[i];
        }

        state.Stack.Push(address, bytes.Length);

        return Result.Ok;
    }

    private static Result Unpack(State state, Stream stream) {
        var bytes = new byte[1 << 16];
        var count = 0;

        while (true) {
            if (count == bytes.Length) {
                if (count == Memory.Limit) {
                    Span<byte> spare = stackalloc byte[1];

                    if (stream.Read(spare) == 0) {
                        break;
                    }

                    return new Error(-59, $"Requires data that unpacks to at most {Memory.Limit} bytes.");
                }

                Array.Resize(ref bytes, Math.Min(count * 2, Memory.Limit));
            }

            var read = stream.Read(bytes, count, bytes.Length - count);

            if (read == 0) {
                break;
            }

            count += read;
        }

        return PushBytes(state, bytes.AsSpan(0, count));
    }

    private static Error ArchiveError(string name, Exception exception) =>
        exception switch {
            Interruption interruption => interruption.Error,
            FileNotFoundException or DirectoryNotFoundException => new Error(Errors.MissingFile, $"File not found: {name}"),
            Corrupt or EndOfStreamException => new Error(Errors.InvalidArchive, exception.Message),
            NotSupportedException => new Error(Errors.Unsupported, exception.Message),
            InsufficientMemoryException => new Error(-59, exception.Message),
            _ => new Error(Errors.FileError, $"Unable to read {name}: {exception.Message}"),
        };
}
