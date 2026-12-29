using System.Buffers;
using System.Buffers.Text;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet FormatWords() => new("Data formats", library: Libraries.Formats) {
        Lifetimes = {
            ["OPEN-BASE64"] = Lifetime.Caller("The new file id", "CLOSE-FILE"),
            ["OPEN-HEX"] = Lifetime.Caller("The new file id", "CLOSE-FILE"),
            ["OPEN-BASE64-EXECUTE"] = Lifetime.Lent("new file id", "closed"),
            ["OPEN-HEX-EXECUTE"] = Lifetime.Lent("new file id", "closed"),
        },
        ["CSV-SEPARATOR", """
            ( -- char )

            Leaves the character that separates the fields in a row of CSV, which EACH-ROW and READ-CSV read and WRITE-ROW writes.
            It's a comma at first, and it's a VALUE, so TO changes it.
            Files of tab-separated values need 9, the code of a tab:

                S\" name\tborn\nAda\t1815\n" S" people.tsv" SPIT-FILE
                : .ROW ( addr1 u1 addr2 u2 2 -- )  DROP 2SWAP TYPE ." : " TYPE CR ;
                9 TO CSV-SEPARATOR
                S" people.tsv" R/O OPEN-FILE THROW VALUE PEOPLE
                PEOPLE ' .ROW EACH-ROW
                \ name: born
                \ Ada: 1815
                PEOPLE CLOSE-FILE THROW
                ',' TO CSV-SEPARATOR

            .QUOTED-CSV doesn't use it, so EMIT it between the fields you print.

            CSV-SEPARATOR is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CSV-QUOTE, EACH-ROW, READ-CSV, WRITE-ROW, .QUOTED-CSV
            """
        ] =
            new Value(State.CsvSeparator),

        ["CSV-QUOTE", """
            ( -- char )

            Leaves the character that goes around a field of CSV that has the separator, a line break or the quote itself in it.
            It's a double quote at first, and it's a VALUE, so TO changes it, for EACH-ROW, READ-CSV, WRITE-ROW and .QUOTED-CSV.

                CSV-QUOTE EMIT  \ "
                ''' TO CSV-QUOTE
                S" Ada" .QUOTED-CSV  \ 'Ada'

            CSV-QUOTE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CSV-SEPARATOR, EACH-ROW, WRITE-ROW, .QUOTED-CSV
            """
        ] =
            new Value(State.CsvQuote),

        ["EACH-ROW", """
            ( fileid xt -- )

            Reads the rest of an open file as CSV, a row at a time, and runs the word with the execution token xt on each row.
            The file id fileid comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.
            The word gets each field of the row as a string, then the number of fields, so it takes ( addr1 u1 ... addrn un n -- ).

                S\" name,born\nAda,1815\nGrace,1906\n" S" people.csv" SPIT-FILE
                : .ROW ( addr1 u1 addr2 u2 2 -- )  DROP 2SWAP TYPE ." : " TYPE CR ;
                S" people.csv" R/O OPEN-FILE THROW VALUE PEOPLE
                PEOPLE ' .ROW EACH-ROW
                \ name: born
                \ Ada: 1815
                \ Grace: 1906
                PEOPLE CLOSE-FILE THROW

            A field in double quotes can hold commas and line breaks, and two double quotes in a row stand for one:

                S\" \"Hopper, Grace\",\"She said \"\"debug\"\"\"\n" S" quotes.csv" SPIT-FILE
                S" quotes.csv" R/O OPEN-FILE THROW VALUE QUOTES
                QUOTES ' .ROW EACH-ROW  \ Hopper, Grace: She said "debug"
                QUOTES CLOSE-FILE THROW

            A row ends at a line break that isn't in quotes, whether it's written \n, \r\n or \r.
            A blank line is a row with one empty field, and a byte order mark at the start of the file, which Excel writes, is skipped.
            Copy them with SAVE-MEM or $! if you need them for longer.
            CSV-SEPARATOR and CSV-QUOTE choose the characters it reads in place of the comma and the double quote.
            A row can have up to 65,536 fields, so a file made to cause trouble can't fill the stack.
            It throws exception -11 for a row with more fields than that, -39 if the file ends inside a field in quotes, and -59 if a row is longer than a string can hold, and the message gives the row.
            It throws exception -37 if it can't read the file.

            EACH-ROW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-CSV, WRITE-ROW, CSV-SEPARATOR, CSV-QUOTE, .QUOTED-CSV, EACH-LINE
            """,
            Lifetime.Owner("Each string", "EACH-ROW's", "the word finishes, since EACH-ROW uses the same memory for the next row")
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

                return EachRow(state, file, (buffer, ends, _) => {
                    var start = 0L;

                    foreach (var end in ends) {
                        stateStack.Push(buffer + start, end - start);
                        start = end;
                    }

                    stateStack.Push(ends.Count);

                    return visit.Call(state);
                });
            }),

        ["READ-CSV", """
            ( addr u xt -- )

            Reads the CSV file with the name in the string, and runs the word with the execution token xt on each field.
            The word takes ( addr2 u2 field line -- ): the field as a string, where it is in its row, counting from 0, and the number of the row, counting from 1.

                S\" name,born\nAda,1815\n" S" people.csv" SPIT-FILE
                : .FIELD ( addr u field line -- )  . . TYPE CR ;
                S" people.csv" ' .FIELD READ-CSV
                \ 1 0 name
                \ 1 1 born
                \ 2 0 Ada
                \ 2 1 1815

            It reads fields the way EACH-ROW does, so a row with a line break in quotes still counts as one row.
            EACH-ROW gives a whole row at once, and can read STDIN.
            Copy it with SAVE-MEM or $! if you need it for longer.
            It throws exception -11, -39 and -59 as EACH-ROW does, for a row of more than 65,536 fields, a file that ends inside quotes, or a row too long for a string.
            It throws exception -38 if there's no file with that name, or -37 if it can't read it.

            Under FILE-SYSTEM-EXECUTE, it reads the file from that file system instead of the disk.

            READ-CSV is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-ROW, CSV-SEPARATOR, CSV-QUOTE, .QUOTED-CSV
            """,
            Lifetime.Owner("The string", "READ-CSV's", "the word finishes")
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

                return Reading(state, name, file => EachRow(state, file, (buffer, ends, row) => {
                    var start = 0L;

                    for (var field = 0; field < ends.Count; field++) {
                        stateStack.Push(buffer + start, ends[field] - start, field, row);
                        start = ends[field];

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }
                    }

                    return Result.Ok;
                }));
            }),

        [".QUOTED-CSV", """"
            ( addr u -- )

            Prints the string as a field of CSV: in double quotes, with each double quote in it written twice.
            EACH-ROW and READ-CSV read it back as it was.

                S" Hopper, Grace" .QUOTED-CSV  CSV-SEPARATOR EMIT  S\" She said \"debug\"" .QUOTED-CSV CR
                \ "Hopper, Grace","She said ""debug"""

            It always writes the quotes, even when the field doesn't need them, and .CSV writes them only when it does.
            WRITE-ROW writes a whole row to a file, and puts quotes only around the fields that need them.
            It uses CSV-QUOTE in place of the double quote.

            .QUOTED-CSV is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: .CSV, EACH-ROW, READ-CSV, WRITE-ROW, CSV-SEPARATOR, CSV-QUOTE
            """"
        ] =
            Region(PrintQuoted),

        [".CSV", """
            ( addr u -- )

            Prints the string as a field of CSV, in double quotes only if it needs them, as WRITE-ROW writes its fields.

                S" ws-07" .CSV  CSV-SEPARATOR EMIT  215 0 .R  CSV-SEPARATOR EMIT  S" roof, north" .CSV CR
                \ ws-07,215,"roof, north"

            A field goes in quotes if it holds CSV-SEPARATOR, CSV-QUOTE, a carriage return or a line feed, with each quote in it written twice, so EACH-ROW and READ-CSV read it back as it was.
            So a row can be printed a field at a time, with each number printed as it comes, such as with 0 .R, rather than made into a string first for WRITE-ROW.
            Under OUTFILE-EXECUTE or >STRING-EXECUTE, the row goes to a file or a string instead.

            .CSV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: .QUOTED-CSV, WRITE-ROW, EACH-ROW, CSV-SEPARATOR, CSV-QUOTE, OUTFILE-EXECUTE
            """
        ] =
            Region((state, address, length) => {
                var memory = state.Memory;

                if (memory.Span(address, length).IndexOfAny([memory[State.CsvSeparator], memory[State.CsvQuote], '\n', '\r']) >= 0) {
                    PrintQuoted(state, address, length);
                    return;
                }

                state.Output.Write(ReadText(state, address, length).ToString());
            }),

        ["WRITE-ROW", """
            ( addr1 u1 ... addrn un n fileid -- ior )

            Writes the n strings to the open file fileid as one row of CSV, with CSV-SEPARATOR between them and a line feed at the end.
            A field that holds the separator, CSV-QUOTE, a carriage return or a line feed goes in quotes, with each quote in it written twice, so EACH-ROW and READ-CSV read the row back as it was:

                S" readings.csv" W/O CREATE-FILE THROW VALUE SHEET
                S" station" S" temp" S" note" 3 SHEET WRITE-ROW THROW
                S" ws-07" S" 21.5" S" roof, north" 3 SHEET WRITE-ROW THROW
                SHEET CLOSE-FILE THROW
                S" readings.csv" SLURP-FILE  2DUP TYPE  DROP FREE THROW
                \ station,temp,note
                \ ws-07,21.5,"roof, north"

            It writes the row with one WRITE-FILE, so a socket sends it whole, and the ior is that WRITE-FILE's, 0 if it worked or -75 if it didn't.
            An empty string is an empty field, so a row of one empty string is a blank line, which EACH-ROW reads back as one empty field.
            It throws exception -24 if n is less than 1, and -59 if the row is longer than a string can hold, since EACH-ROW couldn't read it back.

            WRITE-ROW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-ROW, READ-CSV, CSV-SEPARATOR, CSV-QUOTE, .QUOTED-CSV, WRITE-FILE
            """,
            Waiting.When("When fileid is a socket, a pipe or a serial port, it waits for the other end.")
        ] =
            new(state => {
                var stack = state.Stack;

                if (stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var id = stack.Pop();
                var count = stack.Pop();

                if (count < 1) {
                    return Errors.Argument($"Requires at least 1 field, not {count}.");
                }

                if (count > stack.Count / 2) {
                    return Errors.Underflow((int)Math.Min(count * 2 + 2, int.MaxValue));
                }

                var memory = state.Memory;
                var separator = memory[State.CsvSeparator];
                var quote = memory[State.CsvQuote];
                var fields = new (long Address, int Length, bool Quoted)[count];
                var size = 0L;

                for (var i = count - 1; i >= 0; i--) {
                    if (!TryPopRegion(state, out var address, out var length)) {
                        return Errors.Range();
                    }

                    var text = memory.Span(address, length);
                    var quoted = text.IndexOfAny([separator, quote, '\n', '\r']) >= 0;
                    fields[i] = (address, length, quoted);
                    size += length + 1 + (quoted ? 2 + text.Count(quote) : 0);
                }

                if (size - 1 > Memory.Limit) {
                    return Errors.TooLong();
                }

                var row = ArrayPool<long>.Shared.Rent((int)size);
                var ior = -75L;

                try {
                    var used = 0;

                    for (var i = 0; i < fields.Length; i++) {
                        var field = memory.Span(fields[i].Address, fields[i].Length);

                        if (i > 0) {
                            row[used++] = separator;
                        }

                        if (!fields[i].Quoted) {
                            field.CopyTo(row.AsSpan(used));
                            used += field.Length;
                            continue;
                        }

                        row[used++] = quote;

                        foreach (var code in field) {
                            row[used++] = code;

                            if (code == quote) {
                                row[used++] = quote;
                            }
                        }

                        row[used++] = quote;
                    }

                    row[used++] = '\n';

                    if (state.TryGetFile(id, out var file)) {
                        try {
                            file.Write(row.AsSpan(0, used));
                            ior = 0;
                        }
                        catch (Exception exception) when (exception is not Interruption && exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
                            ior = state.Ior(Transfer(-75, id, file, writes: true, exception));
                        }
                    }
                    else {
                        ior = state.Ior(state.Unopened(-75, id));
                    }
                }
                catch (Refusal refusal) {
                    ior = state.Ior(refusal.Error);
                }
                catch (Interruption interruption) {
                    return interruption.Error;
                }
                catch (Exception exception) when (exception is IOException or NotSupportedException or UnauthorizedAccessException or ObjectDisposedException) {
                    ior = state.Ior(Errors.Unable(-75, $"write to {Errors.Fid(id)}", exception));
                }
                finally {
                    ArrayPool<long>.Shared.Return(row);
                }

                stack.Push(ior);

                return Result.Ok;
            }),

        [">UTF8", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the string's text as UTF-8 bytes, one byte to a character, as they are in a file opened with BIN.

                S" café" >UTF8 >HEX TYPE  \ 636166c3a9

            The words that work on bytes, such as >BASE64 and SHA256, need it for text with characters above 127, such as é.
            Each character becomes 1 to 4 bytes, the ones WRITE-FILE writes for it to a file opened without BIN.
            It throws exception -12 for a cell that isn't a Unicode character, such as a negative number, a surrogate from $D800 to $DFFF, or a number above $10FFFF, and the message gives its index.

            >UTF8 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UTF8>, >UTF16, >BASE64, SHA256, BIN
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var bytes = new byte[length * 4];
                var count = 0;

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];

                    if (code is >= 0 and < 0x80) {
                        bytes[count++] = (byte)code;
                    }
                    else if (IsCharacter(code)) {
                        count += new Rune((int)code).EncodeToUtf8(bytes.AsSpan(count));
                    }
                    else {
                        return NotCharacter(code, i);
                    }
                }

                return PushBytes(state, bytes.AsSpan(0, count));
            }),

        ["UTF8>", """
            ( addr1 u1 -- addr2 u2 )

            Reads the bytes in the string as UTF-8, and leaves the text, the reverse of >UTF8.

                S" Y2Fmw6k=" BASE64> UTF8> TYPE  \ café

            It checks the bytes as it reads them.
            It throws exception -273 for bytes that aren't UTF-8, such as a byte that can't start a character, a character written in more bytes than it needs, or a surrogate, and -39 if the bytes end partway through a character, as they can when text arrives a piece at a time.
            Either way, the message gives the index of the byte where the bad character starts:

                S" 63c328" HEX> ' UTF8> CATCH . 2DROP  \ -273
                S" 63c3" HEX> ' UTF8> CATCH . 2DROP  \ -39

            It throws exception -12 if a character is above 255, since it isn't a byte.
            A file opened without BIN, or a UTF8 layer from OPEN-TEXT, reads UTF-8 without throwing, and puts the replacement character, $FFFD, in place of each bad character instead, while a UTF8 STRICT layer checks as UTF8> does.

            UTF8> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >UTF8, UTF16>, BASE64>, HEX>, BIN, OPEN-TEXT
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => {
                var codes = new long[bytes.Length];

                return FromUtf8(bytes, codes, out var count, out var index) switch {
                    OperationStatus.InvalidData => Malformed("UTF-8", index),
                    OperationStatus.NeedMoreData => new Error(Errors.EndOfFile, $"Requires the rest of the UTF-8 character that starts at index {index}, but the bytes end at index {bytes.Length}."),
                    _ => PushCodes(state, codes.AsSpan(0, count)),
                };
            }),

        [">UTF16", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the string's text as UTF-16 bytes, two to each unit with the lower byte first, which is how Windows keeps text.

                S" café" >UTF16 >HEX TYPE  \ 630061006600e900

            A character above $FFFF, such as 😀, takes two units, which are called a surrogate pair:

                S" 😀" >UTF16 >HEX TYPE  \ 3dd800de

            It doesn't write a byte order mark, so put the bytes $FF and $FE in front of it for a program that wants one.
            It throws exception -12 for a cell that isn't a Unicode character, such as a negative number, a surrogate from $D800 to $DFFF, or a number above $10FFFF, and the message gives its index.
            A C function on Windows takes UTF-16 through a ws argument, which converts the text itself, so >UTF16 is for files, protocols and native memory.

            >UTF16 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UTF16>, >UTF8, NATIVE>BYTES
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var bytes = new byte[length * 4];
                var count = 0;
                Span<char> units = stackalloc char[2];

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];

                    if (!IsCharacter(code)) {
                        return NotCharacter(code, i);
                    }

                    var used = new Rune((int)code).EncodeToUtf16(units);

                    for (var j = 0; j < used; j++) {
                        bytes[count++] = (byte)units[j];
                        bytes[count++] = (byte)(units[j] >> 8);
                    }
                }

                return PushBytes(state, bytes.AsSpan(0, count));
            }),

        ["UTF16>", """
            ( addr1 u1 -- addr2 u2 )

            Reads the bytes in the string as UTF-16, two to each unit with the lower byte first, and leaves the text, the reverse of >UTF16.

                S" 630061006600e900" HEX> UTF16> TYPE  \ café

            Windows writes text this way, as do C functions on Windows that fill a buffer of wide characters, so NATIVE>BYTES then UTF16> reads one.
            A byte order mark comes through as the character $FEFF, so remove it with 1 /STRING if a file starts with one:

                S" fffe48006900" HEX> UTF16> OVER C@ HEX.  1 /STRING TYPE  \ $FEFF Hi

            It throws exception -273 for half of a surrogate pair without the other half, and -39 if the bytes end partway through a unit or a pair, and the message gives the index where it starts.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            UTF16> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >UTF16, UTF8>, NATIVE>BYTES
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => {
                var codes = new long[bytes.Length / 2];
                var count = 0;

                for (var i = 0; i < bytes.Length; i += 2) {
                    if (i + 1 == bytes.Length) {
                        return new Error(Errors.EndOfFile, $"Requires bytes in pairs for UTF-16, but the bytes end at index {bytes.Length}, partway through the unit at index {i}.");
                    }

                    var unit = (char)(bytes[i] | bytes[i + 1] << 8);

                    if (char.IsHighSurrogate(unit)) {
                        if (i + 3 >= bytes.Length) {
                            return new Error(Errors.EndOfFile, $"Requires the rest of the surrogate pair that starts at index {i}, but the bytes end at index {bytes.Length}.");
                        }

                        var next = (char)(bytes[i + 2] | bytes[i + 3] << 8);

                        if (!char.IsLowSurrogate(next)) {
                            return Malformed("UTF-16", i);
                        }

                        codes[count++] = char.ConvertToUtf32(unit, next);
                        i += 2;
                    }
                    else if (char.IsLowSurrogate(unit)) {
                        return Malformed("UTF-16", i);
                    }
                    else {
                        codes[count++] = unit;
                    }
                }

                return PushCodes(state, codes.AsSpan(0, count));
            }),

        [">HEX", """
            ( addr1 u1 -- addr2 u2 )

            Leaves each byte of the string as two hexadecimal digits, in lowercase.

                S" Hi!" >HEX TYPE  \ 486921

            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text:

                S" café" >UTF8 >HEX TYPE  \ 636166c3a9

            OPEN-HEX writes bytes as hexadecimal as they're written, for more than fits in a string.

            >HEX isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HEX>, OPEN-HEX, >BASE64, >UTF8, HEX.
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushText(state, Convert.ToHexStringLower(bytes))),

        ["HEX>", """
            ( addr1 u1 -- addr2 u2 )

            Reads pairs of hexadecimal digits, and leaves the bytes they stand for, the reverse of >HEX.

                S" 486921" HEX> TYPE  \ Hi!

            The digits can be in either case, and it skips white space, such as spaces and line breaks.
            It throws exception -273 if there's anything else in the string, or an odd number of digits, and the message gives the index of the first character that's wrong.

            HEX> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >HEX, BASE64>, UTF8>
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var codes = new long[length / 2];
                var count = 0;
                var high = -1L;
                var unpaired = 0;

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];
                    var digit = HexDigit(code);

                    if (digit < 0 && code is not (' ' or '\t' or '\n' or '\r')) {
                        return new Error(Errors.InvalidEncoding, $"Requires hexadecimal digits, not {Character(code)} at index {i}.");
                    }

                    if (digit >= 0) {
                        if (high < 0) {
                            high = digit;
                            unpaired = i;
                        }
                        else {
                            codes[count++] = high * 16 + digit;
                            high = -1;
                        }
                    }
                }

                if (high >= 0) {
                    return new Error(Errors.InvalidEncoding, $"Requires hexadecimal digits in pairs, but the one at index {unpaired} has no partner.");
                }

                return PushCodes(state, codes.AsSpan(0, count));
            }),

        [">BASE64", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the bytes of the string in base64, which writes any bytes with letters, digits, + and /.
            It adds = to the end to make the length a multiple of 4.

                S" Hi!" >BASE64 TYPE  \ SGkh
                S" Hello" >BASE64 TYPE  \ SGVsbG8=

            Email attachments and HTTP's basic authentication use it:

                S" ada:secret" >BASE64 TYPE  \ YWRhOnNlY3JldA==

            OPEN-BASE64 writes bytes in base64 as they're written, for a file that's too big to hold in a string.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            >BASE64 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BASE64>, OPEN-BASE64, >BASE64URL, >HEX, >UTF8
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushText(state, Convert.ToBase64String(bytes))),

        [">BASE64URL", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the bytes of the string in base64, as >BASE64 does, but with - and _ in place of + and /, and without = at the end.
            The text can go in a URL or a file name, and JSON Web Tokens use it.

                S" fbff" HEX> >BASE64 TYPE  \ +/8=
                S" fbff" HEX> >BASE64URL TYPE  \ -_8

            BASE64> reads it back.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            >BASE64URL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BASE64, BASE64>, >UTF8
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => PushText(state, Base64Url.EncodeToString(bytes))),

        ["BASE64>", """
            ( addr1 u1 -- addr2 u2 )

            Reads base64, and leaves the bytes it stands for, the reverse of >BASE64 and >BASE64URL.

                S" SGVsbG8=" BASE64> TYPE  \ Hello
                S" eyJuYW1lIjoiQWRhIn0" BASE64> TYPE  \ {"name":"Ada"}

            It reads + and / or - and _, so it reads both, even mixed in one string, and the = at the end can be left out.
            It skips white space, such as the line breaks in an email.
            It's lenient, as most programs that read base64 are: it doesn't count the = at the end, and it ignores the bits left over after the last whole byte, even when they aren't 0.
            So base64 that's cut off reads as fewer bytes, rather than failing, unless it's cut off just after a character that doesn't make a whole byte, and a program that needs a set number of bytes, such as a key, checks how many it gets.
            It throws exception -273 if there's any other character in the string, an = before the end, or a last character that doesn't make a whole byte, and the message gives the index of the character that's wrong.

            BASE64> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BASE64, >BASE64URL, HEX>, UTF8>
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var codes = new long[length * 3 / 4 + 1];
                var count = 0;
                var digits = 0;
                var bits = 0;
                var buffer = 0;
                var end = -1;
                var last = 0;

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];
                    var value = code switch {
                        >= 'A' and <= 'Z' => (int)code - 'A',
                        >= 'a' and <= 'z' => (int)code - 'a' + 26,
                        >= '0' and <= '9' => (int)code - '0' + 52,
                        '+' or '-' => 62,
                        '/' or '_' => 63,
                        '=' => -1,
                        ' ' or '\t' or '\n' or '\r' => -2,
                        _ => -3,
                    };

                    if (value == -3) {
                        return new Error(Errors.InvalidEncoding, $"Requires base64, not {Character(code)} at index {i}.");
                    }

                    if (value == -1 && end < 0) {
                        end = i;
                    }

                    if (value < 0) {
                        continue;
                    }

                    if (end >= 0) {
                        return new Error(Errors.InvalidEncoding, $"Requires = only at the end of base64, not at index {end}.");
                    }

                    buffer = (buffer << 6) | value;
                    bits += 6;
                    digits++;
                    last = i;

                    if (bits >= 8) {
                        bits -= 8;
                        codes[count++] = (buffer >> bits) & 0xFF;
                    }
                }

                if (digits % 4 == 1) {
                    return new Error(Errors.InvalidEncoding, $"Requires base64 whose last character makes a whole byte, not the one at index {last}.");
                }

                return PushCodes(state, codes.AsSpan(0, count));
            }),

        [">PEM", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the bytes of the first string in PEM, the text form of keys and certificates, with the second string as its label.

                S" Hi!" S" MESSAGE" >PEM TYPE
                \ -----BEGIN MESSAGE-----
                \ SGkh
                \ -----END MESSAGE-----

            PEM is base64 in lines of 64 characters, between a -----BEGIN line and an -----END line that both name the label.
            Files ending in .pem hold it, and the label says what the bytes are, such as PRIVATE KEY or CERTIFICATE.
            The text ends with a line break, as OpenSSL writes it, so it can go in a file as it is.
            It throws exception -12 if a character of the first string is above 255, since it isn't a byte, so use >UTF8 first for text.
            It throws exception -24 if the label has anything but printable ASCII characters, or a space or hyphen at either end or next to another.

            >PEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PEM>, >BASE64, SPIT-FILE
            """,
            Lifetime.ShortLived()
        ] =
            Regions((state, data, dataLength, label, labelLength) => {
                if (ReadBytes(state, data, dataLength, out var bytes) is Error error) {
                    return error;
                }

                var name = ReadText(state, label, labelLength).ToString();

                try {
                    return PushText(state, $"{PemEncoding.WriteString(name, bytes)}\n");
                }
                catch (ArgumentException) {
                    return Errors.Argument("Requires a label of printable ASCII characters, such as PRIVATE KEY, without a space or hyphen at either end or next to another.");
                }
            }),

        ["PEM>", """
            ( addr1 u1 -- addr2 u2 )

            Reads the first block of PEM in the text, and leaves the bytes it holds, the reverse of >PEM.

                S" Hi!" S" MESSAGE" >PEM PEM> TYPE  \ Hi!

            It ignores the label, and any text before the -----BEGIN line or after the -----END line, such as the notes some tools write above a certificate:

                S\" Made by the weather station\n-----BEGIN DATA-----\nSGkh\n-----END DATA-----\n" PEM> TYPE  \ Hi!

            A file with several blocks, such as a chain of certificates, gives the first, and its line breaks can be either kind.
            A key kept in a file comes back as it went in:

                32 RANDOM-BYTES S" SECRET KEY" >PEM S" station.pem" SPIT-FILE
                S" station.pem" SLURP-FILE  2DUP PEM> NIP .  DROP FREE THROW  \ 32

            It throws exception -39 if the text ends before the first block's -----END line, as when it's still arriving or has no -----BEGIN line at all, rather than skip to a later block.
            It throws -273 if the -----BEGIN line's label isn't printable ASCII, if the -----END line names another label, or if the base64 between them is damaged, and the message gives the index where the trouble starts.

            PEM> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >PEM, BASE64>, SLURP-FILE
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var start = -1;

                for (var i = 0; i + 11 <= text.Length; i++) {
                    if (Spells(text, i, "-----BEGIN ")) {
                        start = i;
                        break;
                    }
                }

                if (start < 0) {
                    return new Error(Errors.EndOfFile, "Requires PEM, but the text ends before a -----BEGIN line.");
                }

                var labelStart = start + 11;
                var labelEnd = labelStart;

                while (labelEnd < text.Length && !Spells(text, labelEnd, "-----")) {
                    if (text[labelEnd] is < ' ' or > '~') {
                        return new Error(Errors.InvalidEncoding, $"Requires a -----BEGIN line with a label of printable ASCII characters, but the one at index {start} has {Character(text[labelEnd])} at index {labelEnd}.");
                    }

                    labelEnd++;
                }

                if (labelEnd == text.Length) {
                    return new Error(Errors.EndOfFile, $"Requires the rest of the -----BEGIN line at index {start}, but the text ends at index {length}.");
                }

                var label = new StringBuilder(labelEnd - labelStart);

                foreach (var code in text[labelStart..labelEnd]) {
                    label.Append((char)code);
                }

                var name = label.ToString();

                if (name.StartsWith(' ') || name.StartsWith('-') || name.EndsWith(' ') || name.EndsWith('-') || name.Contains("  ") || name.Contains("--") || name.Contains(" -") || name.Contains("- ")) {
                    return new Error(Errors.InvalidEncoding, $"Requires a -----BEGIN line whose label has a single space or hyphen only between other characters, not the one at index {start}.");
                }

                var base64 = new char[labelEnd + 5 < text.Length ? text.Length - labelEnd - 5 : 0];
                var count = 0;
                var padding = -1;
                var end = -1;

                for (var i = labelEnd + 5; i < text.Length; i++) {
                    var code = text[i];

                    if (code is ' ' or '\t' or '\n' or '\r') {
                        continue;
                    }

                    if (code == '-') {
                        if (Spells(text, i, "-----END ")) {
                            end = i;
                            break;
                        }

                        if (Begins(text, i, "-----END ")) {
                            break;
                        }

                        return new Error(Errors.InvalidEncoding, $"Requires base64 in PEM, not - at index {i}.");
                    }

                    if (code == '=') {
                        padding = padding < 0 ? i : padding;
                    }
                    else if (code is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '+' or '/') {
                        if (padding >= 0) {
                            return new Error(Errors.InvalidEncoding, $"Requires = only at the end of PEM's base64, not at index {padding}.");
                        }
                    }
                    else {
                        return new Error(Errors.InvalidEncoding, $"Requires base64 in PEM, not {Character(code)} at index {i}.");
                    }

                    base64[count++] = (char)code;
                }

                if (end < 0) {
                    return new Error(Errors.EndOfFile, $"Requires an -----END line for the -----BEGIN line at index {start}, but the text ends at index {length}.");
                }

                var closing = $"{name}-----";
                var after = end + 9;

                for (var i = 0; i < closing.Length; i++) {
                    if (after + i == text.Length) {
                        return new Error(Errors.EndOfFile, $"Requires the rest of the -----END line at index {end}, but the text ends at index {length}.");
                    }

                    if (text[after + i] != closing[i]) {
                        return new Error(Errors.InvalidEncoding, $"Requires the -----END line at index {end} to name {name}, as the -----BEGIN line does.");
                    }
                }

                var bytes = new byte[count / 4 * 3];

                if (count % 4 != 0 || !Convert.TryFromBase64Chars(base64.AsSpan(0, count), bytes, out var written)) {
                    return new Error(Errors.InvalidEncoding, $"Requires base64 in PEM that makes whole bytes, with = to fill its last 4 characters, but it ends at index {end}.");
                }

                return PushBytes(state, bytes.AsSpan(0, written));
            }),

        [">BASE32", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the bytes of the string in base32, which writes any bytes with the letters A to Z and the digits 2 to 7.
            It adds = to the end to make the length a multiple of 8.

                S" Hi!" >BASE32 TYPE  \ JBUSC===

            It takes more characters than base64, but has no symbols and only one case, so people can read it out and type it in.
            The secret keys for two-factor sign-in codes are written in it.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            >BASE32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BASE32>, >BASE64, >HEX, >UTF8
            """,
            Lifetime.ShortLived()
        ] =
            Bytes((state, bytes) => {
                const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
                var text = new StringBuilder((bytes.Length + 4) / 5 * 8);
                var buffer = 0;
                var bits = 0;

                foreach (var value in bytes) {
                    buffer = (buffer << 8) | value;
                    bits += 8;

                    while (bits >= 5) {
                        bits -= 5;
                        text.Append(alphabet[(buffer >> bits) & 31]);
                    }
                }

                if (bits > 0) {
                    text.Append(alphabet[(buffer << (5 - bits)) & 31]);
                }

                while (text.Length % 8 != 0) {
                    text.Append('=');
                }

                return PushText(state, text.ToString());
            }),

        ["BASE32>", """
            ( addr1 u1 -- addr2 u2 )

            Reads base32, and leaves the bytes it stands for, the reverse of >BASE32.

                S" JBUSC===" BASE32> TYPE  \ Hi!

            It reads the letters in either case, and the = at the end can be left out.
            It's lenient, as BASE64> is: it doesn't count the = at the end, and it ignores the bits left over after the last whole byte, even when they aren't 0, so base32 that's cut off reads as fewer bytes, and a program that needs a set number of bytes checks how many it gets.
            It skips white space, such as the spaces that some apps put between groups of letters in a secret key:

                S" jbsw y3dp" BASE32> TYPE  \ Hello

            It throws exception -273 if there's any other character in the string, an = before the end, or a last character that doesn't make a whole byte, and the message gives the index of the character that's wrong.

            BASE32> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BASE32, BASE64>, HEX>, HMAC-SHA1
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var codes = new long[length * 5 / 8 + 1];
                var count = 0;
                var digits = 0;
                var bits = 0;
                var buffer = 0;
                var end = -1;
                var last = 0;

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];
                    var value = code switch {
                        >= 'A' and <= 'Z' => (int)code - 'A',
                        >= 'a' and <= 'z' => (int)code - 'a',
                        >= '2' and <= '7' => (int)code - '2' + 26,
                        '=' => -1,
                        ' ' or '\t' or '\n' or '\r' => -2,
                        _ => -3,
                    };

                    if (value == -3) {
                        return new Error(Errors.InvalidEncoding, $"Requires base32, not {Character(code)} at index {i}.");
                    }

                    if (value == -1 && end < 0) {
                        end = i;
                    }

                    if (value < 0) {
                        continue;
                    }

                    if (end >= 0) {
                        return new Error(Errors.InvalidEncoding, $"Requires = only at the end of base32, not at index {end}.");
                    }

                    buffer = (buffer << 5) | value;
                    bits += 5;
                    digits++;
                    last = i;

                    if (bits >= 8) {
                        bits -= 8;
                        codes[count++] = (buffer >> bits) & 0xFF;
                    }
                }

                if (digits % 8 is 1 or 3 or 6) {
                    return new Error(Errors.InvalidEncoding, $"Requires base32 whose last character makes a whole byte, not the one at index {last}.");
                }

                return PushCodes(state, codes.AsSpan(0, count));
            }),

        [">URL", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the text with each character other than a letter, a digit, -, ., _ or ~ written as a % and two hexadecimal digits for each of its bytes in UTF-8, so it can go in a URL.

                S" café & co" >URL TYPE  \ caf%C3%A9%20%26%20co

            Use it on a value that goes in the query of a URL, after the ?, where FORMAT can put it:

                S" café & co" >URL S" http://localhost:8765/search?q=%s" FORMAT TYPE  \ http://localhost:8765/search?q=caf%C3%A9%20%26%20co

            It works on text, so unlike >BASE64 it doesn't need >UTF8 first.
            A space becomes %20, not the + that HTML forms send.
            It throws exception -12 for a cell that isn't a Unicode character, such as a negative number, a surrogate from $D800 to $DFFF, or a number above $10FFFF, and the message gives its index.

            >URL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: URL>, FORMAT, HTTP-GET, >BASE64
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var codes = state.Memory.Span(address, length);
                var text = new StringBuilder();
                Span<byte> bytes = stackalloc byte[4];

                for (var i = 0; i < codes.Length; i++) {
                    if (!IsCharacter(codes[i])) {
                        return NotCharacter(codes[i], i);
                    }

                    foreach (var value in bytes[..new Rune((int)codes[i]).EncodeToUtf8(bytes)]) {
                        if (char.IsAsciiLetterOrDigit((char)value) || value is (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~') {
                            text.Append((char)value);
                        }
                        else {
                            text.Append('%').Append(value.ToString("X2"));
                        }
                    }
                }

                return PushText(state, text.ToString());
            }),

        ["URL>", """
            ( addr1 u1 -- addr2 u2 )

            Reads text written as >URL writes it, and leaves the text, with each % and two hexadecimal digits put back as the byte they stand for, read as UTF-8.

                S" caf%C3%A9%20%26%20co" URL> TYPE  \ café & co

            A + stays as it is, so for the text an HTML form sends, which has a + for each space, change them to spaces first:

                S" caf%C3%A9+%26+co" S" \+" S"  " REPLACE-ALL URL> TYPE  \ café & co

            It throws exception -273 if a % isn't followed by two hexadecimal digits, or the bytes they stand for aren't UTF-8, and -39 if the text ends partway through a % and its digits or partway through a character, and the message gives the index of the % where the trouble starts.

            URL> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >URL, UTF8>, REPLACE-ALL
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var bytes = new List<byte>(length);
                var places = new List<int>(length);

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];

                    if (code != '%') {
                        foreach (var value in code is >= 0 and < 0x80 ? [(byte)code] : ToUtf8([code])) {
                            bytes.Add(value);
                            places.Add(i);
                        }

                        continue;
                    }

                    var high = i + 1 < text.Length ? HexDigit(text[i + 1]) : -1;
                    var low = i + 2 < text.Length ? HexDigit(text[i + 2]) : -1;

                    if (i + 2 >= text.Length && (i + 1 == text.Length || high >= 0)) {
                        return new Error(Errors.EndOfFile, $"Requires two hexadecimal digits after the % at index {i}, but the text ends at index {length}.");
                    }

                    if (high < 0 || low < 0) {
                        return new Error(Errors.InvalidEncoding, $"Requires two hexadecimal digits after the % at index {i}.");
                    }

                    bytes.Add((byte)(high * 16 + low));
                    places.Add(i);
                    i += 2;
                }

                var codes = new long[bytes.Count];

                return FromUtf8(CollectionsMarshal.AsSpan(bytes), codes, out var count, out var index) switch {
                    OperationStatus.InvalidData => Malformed("UTF-8", places[index]),
                    OperationStatus.NeedMoreData => new Error(Errors.EndOfFile, $"Requires the rest of the UTF-8 character that starts at index {places[index]}, but the text ends at index {length}."),
                    _ => PushCodes(state, codes.AsSpan(0, count)),
                };
            }),

        [">HTML", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string that's safe to put in a web page, with &, <, >, " and ' written as &amp;, &lt;, &gt;, &quot; and &#39;.

                S" Fish & <Chips>" >HTML TYPE  \ Fish &amp; &lt;Chips&gt;

            Text that comes from someone else, such as a name typed into a form, can't then add its own tags or scripts to the page.
            It works for XML too, and between quotation marks in an attribute.
            Every other character stays as it is.


            >HTML isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >URL, FORMAT
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => {
                var escaped = new List<long>(length);

                foreach (var code in state.Memory.Span(address, length)) {
                    var entity = code switch {
                        '&' => "&amp;",
                        '<' => "&lt;",
                        '>' => "&gt;",
                        '"' => "&quot;",
                        '\'' => "&#39;",
                        _ => null,
                    };

                    if (entity is null) {
                        escaped.Add(code);
                        continue;
                    }

                    foreach (var character in entity) {
                        escaped.Add(character);
                    }
                }

                return PushCodes(state, CollectionsMarshal.AsSpan(escaped));
            }),

        ["BE@", """
            ( addr u -- x )

            Reads a number from the u bytes at addr, most significant byte first, which is called big-endian.
            Network protocols and most file formats write numbers this way:

                S" 012c" HEX> BE@ .  \ 300

            The bytes are one to a character, as they are in a file opened with BIN, and u is 1 to 8.
            The number is unsigned, so use SIGN-EXTEND for one that can be negative.
            It reads u bytes whatever comes after them, so take them with SLICE, which throws exception -39 rather than read past the end of the bytes you have:

                S" 0000012c" HEX> 2 2 SLICE BE@ .  \ 300

            It throws exception -24 if u isn't from 1 to 8, and -12 if a character is above 255, since it isn't a byte.

            BE@ isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, reads these numbers with W@, L@ and X@, then WBE, LBE and XBE.

            See also: LE@, BE!, SLICE, SIGN-EXTEND, FBE@, VARINT@, HEX>
            """
        ] =
            ReadingBytes(bigEndian: true),

        ["LE@", """
            ( addr u -- x )

            Reads a number from the u bytes at addr, least significant byte first, which is called little-endian.
            Zip files, WAV sounds and BMP pictures write numbers this way:

                S" 2c01" HEX> LE@ .  \ 300

            The bytes are one to a character, as they are in a file opened with BIN, and u is 1 to 8.
            The number is unsigned, so use SIGN-EXTEND for one that can be negative.
            Take the bytes with SLICE, which throws exception -39 rather than read past the end of the bytes you have.
            It throws exception -24 if u isn't from 1 to 8, and -12 if a character is above 255, since it isn't a byte.

            LE@ isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, reads these numbers with W@, L@ and X@, then WLE, LLE and XLE.

            See also: BE@, LE!, SLICE, SIGN-EXTEND, FLE@, HEX>
            """
        ] =
            ReadingBytes(bigEndian: false),

        ["BE!", """
            ( x addr u -- )

            Writes the lowest u bytes of x to addr, most significant byte first, as BE@ reads them.

                CREATE HEADER 4 CHARS ALLOT
                300 HEADER 4 BE!
                HEADER 4 >HEX TYPE  \ 0000012c

            Each byte goes in a character of its own, as WRITE-FILE writes them to a file opened with BIN.
            u is 1 to 8, and the bytes of x above those are left out, so -2 in 2 bytes is fffe.
            Use SLICE to say where in a buffer they go, and it throws exception -39 if they'd go past its end.
            It throws exception -24 if u isn't from 1 to 8.

            BE! isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, writes these numbers with WBE, LBE and XBE, then W!, L! and X!.

            See also: LE!, BE@, SLICE, FBE!, >VARINT
            """
        ] =
            WritingBytes(bigEndian: true),

        ["LE!", """
            ( x addr u -- )

            Writes the lowest u bytes of x to addr, least significant byte first, as LE@ reads them.

                CREATE HEADER 4 CHARS ALLOT
                300 HEADER 4 LE!
                HEADER 4 >HEX TYPE  \ 2c010000

            Each byte goes in a character of its own, as WRITE-FILE writes them to a file opened with BIN.
            u is 1 to 8, and the bytes of x above those are left out.
            Use SLICE to say where in a buffer they go, and it throws exception -39 if they'd go past its end.
            It throws exception -24 if u isn't from 1 to 8.

            LE! isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, writes these numbers with WLE, LLE and XLE, then W!, L! and X!.

            See also: BE!, LE@, SLICE, FLE!, CRC16-MODBUS
            """
        ] =
            WritingBytes(bigEndian: false),

        ["SIGN-EXTEND", """
            ( x u -- n )

            Leaves the number in the lowest u bytes of x as a signed number, which is negative when the highest of their bits is set.
            BE@ and LE@ read numbers as unsigned, so it's for the ones that can be negative:

                S" ff38" HEX> BE@ .  \ 65336
                S" ff38" HEX> BE@ 2 SIGN-EXTEND .  \ -200

            The bits of x above the lowest u bytes don't matter.
            It throws exception -24 if u isn't from 1 to 8.

            SIGN-EXTEND isn't part of the Forth 2012 standard, and Gforth has C>S, W>S and L>S for 1, 2 and 4 bytes.

            See also: BE@, LE@
            """
        ] =
            Require((stack, count, value) => {
                if (count is < 1 or > 8) {
                    return Errors.Argument($"Requires 1 to 8 bytes, not {count}.");
                }

                var unused = 64 - 8 * (int)count;
                stack.Push(value << unused >> unused);

                return Result.Ok;
            }),

        ["FBE@", """
            ( addr u -- ) ( F: -- r )

            Reads a floating-point number from the u bytes at addr, most significant byte first, and puts it on the floating-point stack.
            u is 4 for a 32-bit float, C's float, 8 for a 64-bit one, C's double, or 2 for a 16-bit one, which CBOR and some sensors use:

                S" 40490fdb" HEX> FBE@ F.  \ 3.14159274101257
                S" 3e00" HEX> FBE@ F.  \ 1.5

            The bytes are IEEE 754's, one to a character, as they are in a file opened with BIN.
            Take them with SLICE, which throws exception -39 rather than read past the end of the bytes you have.
            It throws exception -24 if u isn't 2, 4 or 8, and -12 if a character is above 255, since it isn't a byte.

            FBE@ isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth, which has a byte at each address, reads these numbers with SF@ and DF@ in the machine's own order.

            See also: FLE@, FBE!, BE@, SLICE
            """
        ] =
            ReadingFloat(bigEndian: true),

        ["FLE@", """
            ( addr u -- ) ( F: -- r )

            Reads a floating-point number from the u bytes at addr, least significant byte first, and puts it on the floating-point stack.
            u is 4 for a 32-bit float, C's float, 8 for a 64-bit one, C's double, or 2 for a 16-bit one.
            WAV sounds with float samples and most binary formats from PCs write them this way:

                S" 0000c03f" HEX> FLE@ F.  \ 1.5

            The bytes are IEEE 754's, one to a character, as they are in a file opened with BIN.
            Take them with SLICE, which throws exception -39 rather than read past the end of the bytes you have.
            It throws exception -24 if u isn't 2, 4 or 8, and -12 if a character is above 255, since it isn't a byte.

            FLE@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FBE@, FLE!, LE@, SLICE
            """
        ] =
            ReadingFloat(bigEndian: false),

        ["FBE!", """
            ( addr u -- ) ( F: r -- )

            Writes the floating-point number on top of the floating-point stack to the u bytes at addr, most significant byte first, as FBE@ reads it.

                CREATE READING 4 CHARS ALLOT
                1.5E0 READING 4 FBE!
                READING 4 >HEX TYPE  \ 3fc00000

            u is 4 for a 32-bit float, 8 for a 64-bit one, or 2 for a 16-bit one, and a number that a smaller float can't hold exactly is rounded to the nearest one it can.
            Each byte goes in a character of its own, as WRITE-FILE writes them to a file opened with BIN.
            Use SLICE to say where in a buffer they go, and it throws exception -39 if they'd go past its end.
            It throws exception -24 if u isn't 2, 4 or 8.

            FBE! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FLE!, FBE@, BE!, SLICE
            """
        ] =
            WritingFloat(bigEndian: true),

        ["FLE!", """
            ( addr u -- ) ( F: r -- )

            Writes the floating-point number on top of the floating-point stack to the u bytes at addr, least significant byte first, as FLE@ reads it.

                CREATE READING 8 CHARS ALLOT
                0.1E0 READING 8 FLE!
                READING 8 >HEX TYPE  \ 9a9999999999b93f

            u is 4 for a 32-bit float, 8 for a 64-bit one, or 2 for a 16-bit one, and a number that a smaller float can't hold exactly is rounded to the nearest one it can.
            Each byte goes in a character of its own, as WRITE-FILE writes them to a file opened with BIN.
            Use SLICE to say where in a buffer they go, and it throws exception -39 if they'd go past its end.
            It throws exception -24 if u isn't 2, 4 or 8.

            FLE! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FBE!, FLE@, LE!, SLICE
            """
        ] =
            WritingFloat(bigEndian: false),

        ["VARINT@", """
            ( addr u1 -- x u2 )

            Reads a varint from the u1 bytes at addr, and leaves the number and how many bytes it took.
            A varint has 7 bits of the number in each byte, lowest first, with the top bit set in every byte but the last, so small numbers take fewer bytes.
            Protocol Buffers, WebAssembly and Go write numbers this way:

                S" ac02" HEX> VARINT@ . .  \ 2 300

            The varint can have other bytes after it, and u2 says where they start.
            The number is unsigned, and takes up to 10 bytes.
            It throws exception -39 if the bytes end before the varint does, as they can when the bytes arrive a few at a time, -273 if its number doesn't fit in a cell, and -12 if a character is above 255, since it isn't a byte.
            The message gives the index of the byte where it went wrong.

            VARINT@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >VARINT, BE@, LE@
            """
        ] =
            Region((state, address, length) => {
                var bytes = state.Memory.Span(address, length);
                var value = 0UL;

                for (var i = 0; i < bytes.Length; i++) {
                    var code = bytes[i];

                    if (code is < 0 or > 255) {
                        return new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {code} at index {i}.");
                    }

                    if (i == 9 && code > 1) {
                        return new Error(Errors.InvalidEncoding, $"Requires a varint whose number fits in a cell, not one that carries on at index {i}.");
                    }

                    value |= (ulong)(code & 0x7F) << (7 * i);

                    if (code < 0x80) {
                        state.Stack.Push((long)value, i + 1);
                        return Result.Ok;
                    }
                }

                return new Error(Errors.EndOfFile, $"Requires a varint that ends before the bytes do, but they end at index {length}.");
            }),

        [">VARINT", """
            ( x -- addr u )

            Leaves x as a varint, the bytes that VARINT@ reads, taking x as unsigned.

                300 >VARINT >HEX TYPE  \ ac02
                5 >VARINT >HEX TYPE  \ 05

            Numbers below 128 take 1 byte, and the biggest take 10.

            >VARINT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: VARINT@, BE!, >HEX
            """,
            Lifetime.ShortLived()
        ] =
            Take((state, value) => {
                Span<long> codes = stackalloc long[10];
                var rest = (ulong)value;
                var count = 0;

                do {
                    codes[count] = (long)(rest & 0x7F);
                    rest >>= 7;

                    if (rest != 0) {
                        codes[count] |= 0x80;
                    }

                    count++;
                } while (rest != 0);

                return PushCodes(state, codes[..count]);
            }),

        ["IP?", """
            ( addr u -- flag )

            Leaves true if the string is an IPv4 address, such as 192.168.1.20, or an IPv6 address, such as 2001:db8::1, and false if it isn't.

                S" 192.168.1.20" IP? .  \ -1
                S" 2001:db8::1" IP? .  \ -1
                S" 192.168.1.256" IP? .  \ 0
                S" weather.example" IP? .  \ 0

            It reads addresses as Go's net/netip does.
            An IPv4 address is four numbers from 0 to 255 with dots between them, and none of them can start with 0 unless it is 0, since some programs read 010 as octal and others as decimal.
            An IPv6 address can use :: for a run of zeros, can end with an IPv4 address, as in ::ffff:192.168.1.20, and can have a zone after %, as in fe80::1%eth0.
            It takes the address alone, without a port, brackets or spaces around it.

            IP? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: IP-IN?, LOOKUP-HOST, SOCKET-PEER
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                Span<byte> bytes = stackalloc byte[16];

                state.Stack.Push(Flag(IpText.TryParse(state.Memory.Span(address, length), bytes, out _, out _)));

                return Result.Ok;
            }),

        ["IP-IN?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves true if the address in the first string is in the range of addresses that the second string gives in CIDR form, and false if it isn't.
            A range in CIDR form is an address, a slash, and how many of the address's leading bits every address in the range shares, such as 10.0.0.0/8 for every address that starts with 10:

                S" 10.1.2.3" S" 10.0.0.0/8" IP-IN? .  \ -1
                S" 192.168.1.20" S" 10.0.0.0/8" IP-IN? .  \ 0
                S" 2001:db8::1" S" 2001:db8::/32" IP-IN? .  \ -1

            It works as Go's net/netip does, so an IPv4 address is never in an IPv6 range, or the other way around, even when it's written as an IPv6 address such as ::ffff:10.1.2.3, and an address with a zone, such as fe80::1%eth0, isn't in any range.
            The range's address can have bits set after the ones that count, as in 10.1.2.3/8, and they're ignored.
            It leaves false when the first string isn't an address that IP? accepts, so it can check text read from a log without IP? first.
            It throws exception -24 if the second string isn't a range, such as an address without the slash and the number of bits.

            IP-IN? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: IP?, SOCKET-PEER, LOOKUP-HOST
            """
        ] =
            new(state => {
                if (state.Stack.Count < 4) {
                    return Errors.Underflow(4);
                }

                if (!TryPopRegion(state, out var rangeAddress, out var rangeLength) || !TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                Span<byte> range = stackalloc byte[16];
                Span<byte> member = stackalloc byte[16];

                if (!IpText.TryParseRange(state.Memory.Span(rangeAddress, rangeLength), range, out var rangeSix, out var bits)) {
                    return Errors.Argument($"Requires a range such as 10.0.0.0/8, not {ReadText(state, rangeAddress, rangeLength)}.");
                }

                var inside = IpText.TryParse(state.Memory.Span(address, length), member, out var six, out var zoned)
                    && !zoned
                    && six == rangeSix
                    && IpText.Contains(range, bits, member);

                state.Stack.Push(Flag(inside));

                return Result.Ok;
            }),
    };

    private static Word ReadingBytes(bool bigEndian) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        var count = state.Stack.Pop();
        var address = state.Stack.Pop();

        if (count is < 1 or > 8) {
            return Errors.Argument($"Requires 1 to 8 bytes, not {count}.");
        }

        if (ReadNumber(state, address, (int)count, bigEndian, out var value) is Error error) {
            return error;
        }

        state.Stack.Push((long)value);

        return Result.Ok;
    });

    private static Word WritingBytes(bool bigEndian) => new(state => {
        if (state.Stack.Count < 3) {
            return Errors.Underflow(3);
        }

        var count = state.Stack.Pop();
        var address = state.Stack.Pop();
        var value = (ulong)state.Stack.Pop();

        if (count is < 1 or > 8) {
            return Errors.Argument($"Requires 1 to 8 bytes, not {count}.");
        }

        return WriteNumber(state, address, (int)count, bigEndian, value);
    });

    private static Word ReadingFloat(bool bigEndian) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        var count = state.Stack.Pop();
        var address = state.Stack.Pop();

        if (count is not (2 or 4 or 8)) {
            return Errors.Argument($"Requires 2, 4 or 8 bytes, not {count}.");
        }

        if (ReadNumber(state, address, (int)count, bigEndian, out var bits) is Error error) {
            return error;
        }

        state.Floats.Push(count switch {
            2 => (double)BitConverter.Int16BitsToHalf((short)bits),
            4 => BitConverter.Int32BitsToSingle((int)bits),
            _ => BitConverter.Int64BitsToDouble((long)bits),
        });

        return Result.Ok;
    });

    private static Word WritingFloat(bool bigEndian) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        if (state.Floats.Count < 1) {
            return Errors.FloatsUnderflow(1);
        }

        var count = state.Stack.Pop();
        var address = state.Stack.Pop();
        var value = state.Floats.Pop();

        if (count is not (2 or 4 or 8)) {
            return Errors.Argument($"Requires 2, 4 or 8 bytes, not {count}.");
        }

        return WriteNumber(state, address, (int)count, bigEndian, count switch {
            2 => (ushort)BitConverter.HalfToInt16Bits((Half)value),
            4 => (uint)BitConverter.SingleToInt32Bits((float)value),
            _ => (ulong)BitConverter.DoubleToInt64Bits(value),
        });
    });

    private static Result ReadNumber(State state, long address, int count, bool bigEndian, out ulong value) {
        value = 0;

        if (!state.Memory.Contains(address, count)) {
            return Errors.Range();
        }

        var bytes = state.Memory.Span(address, count);

        for (var i = 0; i < bytes.Length; i++) {
            var index = bigEndian ? i : bytes.Length - 1 - i;

            if (bytes[index] is < 0 or > 255) {
                return new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {bytes[index]} at index {index}.");
            }

            value = value << 8 | (ulong)bytes[index];
        }

        return Result.Ok;
    }

    private static Result WriteNumber(State state, long address, int count, bool bigEndian, ulong value) {
        if (!state.Memory.Contains(address, count)) {
            return Errors.Range();
        }

        var bytes = state.Memory.Span(address, count);

        for (var i = 0; i < bytes.Length; i++) {
            bytes[bigEndian ? bytes.Length - 1 - i : i] = (long)(value & 0xFF);
            value >>= 8;
        }

        return Result.Ok;
    }

    private const int MaxFields = 65536;

    private static bool Spells(ReadOnlySpan<long> text, int index, string word) {
        if (index + word.Length > text.Length) {
            return false;
        }

        for (var i = 0; i < word.Length; i++) {
            if (text[index + i] != word[i]) {
                return false;
            }
        }

        return true;
    }

    private static bool Begins(ReadOnlySpan<long> text, int index, string word) {
        if (text.Length - index >= word.Length) {
            return false;
        }

        for (var i = index; i < text.Length; i++) {
            if (text[i] != word[i - index]) {
                return false;
            }
        }

        return true;
    }

    private static void PrintQuoted(State state, long address, int length) {
        var quote = state.Memory[State.CsvQuote];
        var mark = (IsCharacter(quote) ? new Rune((int)quote) : Rune.ReplacementChar).ToString();
        var builder = new StringBuilder(mark);

        foreach (var rune in ReadText(state, address, length).EnumerateRunes()) {
            var text = rune.ToString();
            builder.Append(text == mark ? mark + mark : text);
        }

        state.Output.Write(builder.Append(mark).ToString());
    }

    private static Result EachRow(State state, Fid file, Func<long, List<long>, long, Result> visit) {
        static Error Numbered(Error error, long row) =>
            error with { Text = $"Unable to read row {row}: {error.Text}" };

        var memory = state.Memory;
        var separator = memory[State.CsvSeparator];
        var quote = memory[State.CsvQuote];
        var capacity = 256L;
        var ends = new List<long>();

        var row = 1L;

        var buffer = memory.Allocate(capacity);

        try {
            var code = file.Read();

            if (code == 0xFEFF) {
                code = file.Read();
            }

            while (code >= 0) {
                var length = 0L;
                ends.Clear();

                while (true) {
                    var quoted = code == quote;

                    if (quoted) {
                        code = file.Read();
                    }

                    if (ends.Count == MaxFields) {
                        return new Error(Errors.OutOfRange, $"Requires rows of at most {MaxFields} fields, but row {row} has more.");
                    }

                    while (code >= 0) {
                        if (quoted && code == quote) {
                            code = file.Read();

                            if (code != quote) {
                                quoted = false;
                                continue;
                            }
                        }
                        else if (!quoted && (code == separator || code is '\n' or '\r')) {
                            break;
                        }

                        if (length == capacity) {
                            if (capacity == Memory.Limit) {
                                return Numbered(Errors.TooLong(), row);
                            }

                            if (!memory.TryResize(buffer, capacity = Math.Min(capacity * 2, Memory.Limit))) {
                                return Numbered(Errors.NoBlocks(), row);
                            }
                        }

                        memory[buffer + length++] = code;
                        code = file.Read();
                    }

                    if (quoted && code < 0) {
                        return new Error(Errors.EndOfFile, $"Requires a {Character(quote)} to close the field that starts with one, field {ends.Count + 1} of row {row}, but the file ends first.");
                    }

                    ends.Add(length);

                    if (code != separator) {
                        break;
                    }

                    code = file.Read();
                }

                if (code == '\r') {
                    AfterReturn(file);
                }

                if (visit(buffer, ends, row) is not Ok and var result) {
                    return result;
                }

                if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                    return interrupted;
                }

                row++;

                if (code >= 0) {
                    code = file.Read();
                }
            }

            return Result.Ok;
        }
        catch (Refusal refusal) {
            return Numbered(refusal.Error, row);
        }
        catch (Interruption interruption) {
            return interruption.Error;
        }
        catch (IOException exception) {
            return Numbered(new Error(Errors.FileError, exception.Message), row);
        }
        catch (NotSupportedException) {
            return Numbered(new Error(Errors.FileError, "Requires a file that can be read."), row);
        }
        finally {
            memory.TryFree(buffer);
        }
    }

    private static byte[] ToUtf8(ReadOnlySpan<long> text) {
        var stream = new MemoryStream();
        Fid.Of(stream, binary: false).Write(text);

        return stream.ToArray();
    }

    private static OperationStatus FromUtf8(ReadOnlySpan<byte> bytes, Span<long> codes, out int count, out int index) {
        count = 0;

        for (index = 0; index < bytes.Length;) {
            if (bytes[index] < 0x80) {
                codes[count++] = bytes[index++];
                continue;
            }

            var status = Rune.DecodeFromUtf8(bytes[index..], out var rune, out var used);

            if (status != OperationStatus.Done) {
                return status;
            }

            codes[count++] = rune.Value;
            index += used;
        }

        return OperationStatus.Done;
    }

    private static Error Malformed(string encoding, int index) =>
        new(Errors.InvalidEncoding, $"Requires {encoding}, not the malformed character at index {index}.");

    private static Error NotCharacter(long code, int index) =>
        new(Errors.TypeMismatch, $"Requires Unicode characters, not {code} at index {index}.");

    [Inline]
    private static Word Bytes(Func<State, byte[], Result> action) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        return ReadBytes(state, address, length, out var bytes) is Error error ? error : action(state, bytes);
    });

    private static Result ReadBytes(State state, long address, int length, out byte[] bytes) {
        var codes = state.Memory.Span(address, length);
        bytes = new byte[length];

        for (var i = 0; i < codes.Length; i++) {
            if (codes[i] is < 0 or > 255) {
                return new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {codes[i]} at index {i}, so use >UTF8 first for text.");
            }

            bytes[i] = (byte)codes[i];
        }

        return Result.Ok;
    }

    private static Result PushText(State state, string text) {
        if (state.Transient(text, out var address, out var length) is Error error) {
            return error;
        }

        state.Stack.Push(address, length);

        return Result.Ok;
    }

    private static Result EachText(State state, IEnumerable<string> texts, Word visit) {
        var memory = state.Memory;
        var buffer = memory.Allocate(Job.TransientSize);

        try {
            foreach (var text in texts) {
                state.Stack.Push(buffer, memory.Store(buffer, text));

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
    }

    private static Result PushCodes(State state, ReadOnlySpan<long> codes) {
        if (state.Transient(codes, out var address) is Error error) {
            return error;
        }

        state.Stack.Push(address, codes.Length);

        return Result.Ok;
    }

    private static Result PushBytes(State state, ReadOnlySpan<byte> bytes) {
        if (state.Transient(bytes, out var address) is Error error) {
            return error;
        }

        state.Stack.Push(address, bytes.Length);

        return Result.Ok;
    }

    private static long HexDigit(long code) =>
        code switch {
            >= '0' and <= '9' => code - '0',
            >= 'a' and <= 'f' => code - 'a' + 10,
            >= 'A' and <= 'F' => code - 'A' + 10,
            _ => -1,
        };

    private static string Character(long code) =>
        code is > ' ' and < 127
        ? $"{(char)code}"
        : $"character {code}";
}
