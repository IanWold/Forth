using System.Buffers.Text;
using System.Runtime.InteropServices;
using System.Text;

namespace Forth;

public static partial class Words {
    private static WordSet FormatWords() => new("Data formats") {
        ["CSV-SEPARATOR", """
            ( -- c )

            Leaves the character that separates the fields in a row of CSV, which EACH-ROW and READ-CSV read.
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

            .QUOTED-CSV doesn't use it, so EMIT it between the fields you write.

            CSV-SEPARATOR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CSV-QUOTE, EACH-ROW, READ-CSV, .QUOTED-CSV
            """
        ] =
            new Value(State.CsvSeparator),

        ["CSV-QUOTE", """
            ( -- c )

            Leaves the character that goes around a field of CSV that has the separator, a line break or the quote itself in it.
            It's a double quote at first, and it's a VALUE, so TO changes it, for EACH-ROW, READ-CSV and .QUOTED-CSV.

                CSV-QUOTE EMIT  \ "
                ''' TO CSV-QUOTE
                S" Ada" .QUOTED-CSV  \ 'Ada'

            CSV-QUOTE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CSV-SEPARATOR, EACH-ROW, .QUOTED-CSV
            """
        ] =
            new Value(State.CsvQuote),

        ["EACH-ROW", """
            ( n xt -- )

            Reads the rest of an open file as CSV, a row at a time, and runs the word with the execution token xt on each row.
            The number n stands for the file, and comes from OPEN-FILE or OPEN-PIPE, or is STDIN.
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
            The strings only last until the word finishes, because EACH-ROW uses the same memory for the next row.
            Copy them with MOVE or $! if you need them for longer.
            CSV-SEPARATOR and CSV-QUOTE choose the characters it reads in place of the comma and the double quote.
            It throws exception -37 if it can't read the file.

            EACH-ROW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: READ-CSV, CSV-SEPARATOR, CSV-QUOTE, .QUOTED-CSV, EACH-LINE
            """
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

                if (!state.TryGetFile(id, out var channel)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                return EachRow(state, channel, (buffer, ends, _) => {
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
            The string only lasts until the word finishes, so copy it with MOVE or $! if you need it for longer.
            It throws exception -38 if there's no file with that name, or -37 if it can't read it.

            READ-CSV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-ROW, CSV-SEPARATOR, CSV-QUOTE, .QUOTED-CSV
            """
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
                    using var stream = new FileStream(name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

                    return EachRow(state, new StreamChannel(stream, binary: false), (buffer, ends, row) => {
                        var start = 0L;

                        for (var field = 0; field < ends.Count; field++) {
                            stateStack.Push(buffer + start, ends[field] - start, field, row);
                            start = ends[field];

                            if (visit.Call(state) is not Ok and var result) {
                                return result;
                            }
                        }

                        return Result.Ok;
                    });
                }
                catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
                    return new Error(Errors.MissingFile, $"File not found: {name}");
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return new Error(Errors.FileError, $"Unable to read {name}: {exception.Message}");
                }
            }),

        [".QUOTED-CSV", """"
            ( addr u -- )

            Prints the string as a field of CSV: in double quotes, with each double quote in it written twice.
            EACH-ROW and READ-CSV read it back as it was.

                S" Hopper, Grace" .QUOTED-CSV  CSV-SEPARATOR EMIT  S\" She said \"debug\"" .QUOTED-CSV CR
                \ "Hopper, Grace","She said ""debug"""

            It always writes the quotes, even when the field doesn't need them.
            It uses CSV-QUOTE in place of the double quote.

            .QUOTED-CSV isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EACH-ROW, READ-CSV, CSV-SEPARATOR, CSV-QUOTE
            """"
        ] =
            Region((state, address, length) => {
                var quote = state.Memory[State.CsvQuote];
                var mark = (IsCharacter(quote) ? new Rune((int)quote) : Rune.ReplacementChar).ToString();
                var builder = new StringBuilder(mark);

                foreach (var rune in ReadText(state, address, length).EnumerateRunes()) {
                    var text = rune.ToString();
                    builder.Append(text == mark ? mark + mark : text);
                }

                state.Output.Write(builder.Append(mark).ToString());
            }),

        [">UTF8", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the string's text as UTF-8 bytes, one byte to a character, as they are in a file opened with BIN.

                S" café" >UTF8 >HEX TYPE  \ 636166c3a9

            The words that work on bytes, such as >BASE64 and SHA256, need it for text with characters above 127, such as é.
            Each character becomes 1 to 4 bytes, the ones WRITE-FILE writes for it to a file opened without BIN.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            >UTF8 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UTF8>, >BASE64, SHA256, BIN
            """
        ] =
            Region((state, address, length) => {
                var bytes = ToUtf8(state.Memory.Span(address, length));
                var codes = new long[bytes.Length];

                for (var i = 0; i < codes.Length; i++) {
                    codes[i] = bytes[i];
                }

                return PushCodes(state, codes);
            }),

        ["UTF8>", """
            ( addr1 u1 -- addr2 u2 )

            Reads the bytes in the string as UTF-8, and leaves the text, the reverse of >UTF8.

                S" Y2Fmw6k=" BASE64> UTF8> TYPE  \ café

            It reads them as READ-FILE does from a file opened without BIN, so a byte that isn't part of valid UTF-8 comes through as it is.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            UTF8> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >UTF8, BASE64>, HEX>, BIN
            """
        ] =
            Bytes((state, bytes) => PushCodes(state, CollectionsMarshal.AsSpan(FromUtf8(bytes)))),

        [">HEX", """
            ( addr1 u1 -- addr2 u2 )

            Leaves each byte of the string as two hexadecimal digits, in lowercase.

                S" Hi!" >HEX TYPE  \ 486921

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text:

                S" café" >UTF8 >HEX TYPE  \ 636166c3a9

            >HEX isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HEX>, >BASE64, >UTF8, HEX.
            """
        ] =
            Bytes((state, bytes) => PushText(state, Convert.ToHexStringLower(bytes))),

        ["HEX>", """
            ( addr1 u1 -- addr2 u2 )

            Reads pairs of hexadecimal digits, and leaves the bytes they stand for, the reverse of >HEX.

                S" 486921" HEX> TYPE  \ Hi!

            The digits can be in either case, and it skips white space, such as spaces and line breaks.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -273 if there's anything else in the string, or an odd number of digits.

            HEX> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >HEX, BASE64>, UTF8>
            """
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var codes = new long[length / 2];
                var count = 0;
                var high = -1L;

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];
                    var digit = HexDigit(code);

                    if (digit < 0 && code is not (' ' or '\t' or '\n' or '\r')) {
                        return new Error(Errors.InvalidEncoding, $"Requires hexadecimal digits, not {Character(code)} at index {i}.");
                    }

                    if (digit >= 0) {
                        if (high < 0) {
                            high = digit;
                        }
                        else {
                            codes[count++] = high * 16 + digit;
                            high = -1;
                        }
                    }
                }

                if (high >= 0) {
                    return new Error(Errors.InvalidEncoding, $"Requires hexadecimal digits in pairs, not {count * 2 + 1} of them.");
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

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            >BASE64 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BASE64>, >BASE64URL, >HEX, >UTF8
            """
        ] =
            Bytes((state, bytes) => PushText(state, Convert.ToBase64String(bytes))),

        [">BASE64URL", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the bytes of the string in base64, as >BASE64 does, but with - and _ in place of + and /, and without = at the end.
            The text can go in a URL or a file name, and JSON Web Tokens use it.

                S" fbff" HEX> >BASE64 TYPE  \ +/8=
                S" fbff" HEX> >BASE64URL TYPE  \ -_8

            BASE64> reads it back.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            >BASE64URL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BASE64, BASE64>, >UTF8
            """
        ] =
            Bytes((state, bytes) => PushText(state, Base64Url.EncodeToString(bytes))),

        ["BASE64>", """
            ( addr1 u1 -- addr2 u2 )

            Reads base64, and leaves the bytes it stands for, the reverse of >BASE64 and >BASE64URL.

                S" SGVsbG8=" BASE64> TYPE  \ Hello
                S" eyJuYW1lIjoiQWRhIn0" BASE64> TYPE  \ {"name":"Ada"}

            It reads + and / or - and _, so it reads both, and the = at the end can be left out.
            It skips white space, such as the line breaks in an email.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -273 if there's any other character in the string, or the last character doesn't make a whole byte.

            BASE64> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BASE64, >BASE64URL, HEX>, UTF8>
            """
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var codes = new long[length * 3 / 4 + 1];
                var count = 0;
                var digits = 0;
                var bits = 0;
                var buffer = 0;
                var end = -1;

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

                    if (bits >= 8) {
                        bits -= 8;
                        codes[count++] = (buffer >> bits) & 0xFF;
                    }
                }

                if (digits % 4 == 1) {
                    return new Error(Errors.InvalidEncoding, "Requires base64 whose last character makes a whole byte.");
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
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            >URL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: URL>, FORMAT, HTTP-GET, >BASE64
            """
        ] =
            Region((state, address, length) => {
                var text = new StringBuilder();

                foreach (var value in ToUtf8(state.Memory.Span(address, length))) {
                    if (char.IsAsciiLetterOrDigit((char)value) || value is (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~') {
                        text.Append((char)value);
                    }
                    else {
                        text.Append('%').Append(value.ToString("X2"));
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

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -273 if a % isn't followed by two hexadecimal digits.

            URL> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >URL, UTF8>, REPLACE-ALL
            """
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var bytes = new List<byte>(length);

                for (var i = 0; i < text.Length; i++) {
                    var code = text[i];

                    if (code != '%') {
                        bytes.AddRange(code is >= 0 and < 0x80 ? [(byte)code] : ToUtf8([code]));
                        continue;
                    }

                    var high = i + 2 < text.Length ? HexDigit(text[i + 1]) : -1;
                    var low = i + 2 < text.Length ? HexDigit(text[i + 2]) : -1;

                    if (high < 0 || low < 0) {
                        return new Error(Errors.InvalidEncoding, $"Requires two hexadecimal digits after the % at index {i}.");
                    }

                    bytes.Add((byte)(high * 16 + low));
                    i += 2;
                }

                return PushCodes(state, CollectionsMarshal.AsSpan(FromUtf8([.. bytes])));
            }),

        [">HTML", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string that's safe to put in a web page, with &, <, >, " and ' written as &amp;, &lt;, &gt;, &quot; and &#39;.

                S" Fish & <Chips>" >HTML TYPE  \ Fish &amp; &lt;Chips&gt;

            Text that comes from someone else, such as a name typed into a form, can't then add its own tags or scripts to the page.
            It works for XML too, and between quotation marks in an attribute.
            Every other character stays as it is.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            >HTML isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >URL, FORMAT
            """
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

        ["SHA256", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-256 hash of the bytes in the string, as a string of 32 bytes.
            >HEX shows it as the 64 hexadecimal digits that sha256sum prints:

                S" abc" SHA256 >HEX TYPE  \ ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad

            The hash of a file is the one that sha256sum prints for it, when the file is opened with BIN:

                S" abc" S" abc.txt" SPIT-FILE
                S" abc.txt" R/O BIN OPEN-FILE THROW  DUP SLURP-FID  2DUP SHA256 >HEX TYPE  DROP FREE THROW  CLOSE-FILE THROW
                \ ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad

            >BASE64 shows it the way web services often want it:

                S" abc" SHA256 >BASE64 TYPE  \ ungWv48Bz+pBQUDeXa4iI7ADYaOWF3qctBD/YfIAFa0=

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text:

                S" café" >UTF8 SHA256 >HEX TYPE  \ 850f7dc43910ff890f8879c0ed26fe697c93a067ad93a7d50f466a7028a9bf4e

            SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, >HEX, >BASE64, >UTF8, SLURP-FID
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, Sha256.Hash(bytes))),

        ["HMAC-SHA256", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA256 of the message addr1 u1 with the key addr2 u2, as a string of 32 bytes.
            Web services use it to sign requests with a secret key that both sides know.
            >HEX shows it as hexadecimal digits:

                S" GET /orders" S" secret" HMAC-SHA256 >HEX TYPE  \ 6437ed8bb9899709b3d01886ef60e4f7acbf8a8bf5817b12a3b1df41c737a890

            Some services want the signature in base64:

                S" GET /orders" S" secret" HMAC-SHA256 >BASE64 TYPE  \ ZDfti7mJlwmz0BiG72Dk96y/iov1gXsSo7HfQcc3qJA=

            Some sign in steps, with each signature as the key for the next, so the bytes can go straight back in as the key:

                S" 20261214" S" secret" HMAC-SHA256  S" us-east-1" 2SWAP HMAC-SHA256 >HEX TYPE
                \ 6bd0d883e5f6f8f3f42f0347104132fe08fffe164cca645694f3cbeccc19eca8

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            HMAC-SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, >HEX, >BASE64, >UTF8
            """
        ] =
            Regions((state, message, messageLength, key, keyLength) => {
                if (ReadBytes(state, key, keyLength, out var secret) is Error badKey) {
                    return badKey;
                }

                if (ReadBytes(state, message, messageLength, out var data) is Error badMessage) {
                    return badMessage;
                }

                var pad = new byte[Sha256.BlockSize];
                (secret.Length > pad.Length ? Sha256.Hash(secret) : secret).CopyTo(pad, 0);

                var inner = new Sha256();
                var outer = new Sha256();

                for (var i = 0; i < pad.Length; i++) {
                    pad[i] ^= 0x36;
                }

                inner.Append(pad);
                inner.Append(data);

                for (var i = 0; i < pad.Length; i++) {
                    pad[i] ^= 0x36 ^ 0x5C;
                }

                outer.Append(pad);
                outer.Append(inner.Finish());

                return PushBytes(state, outer.Finish());
            }),
    };

    private static Result EachRow(State state, Channel channel, Func<long, List<long>, long, Result> visit) {
        var memory = state.Memory;
        var separator = memory[State.CsvSeparator];
        var quote = memory[State.CsvQuote];
        var capacity = 256L;
        var ends = new List<long>();

        memory.TryAllocate(capacity, out var buffer);

        try {
            var code = channel.Read();

            if (code == 0xFEFF) {
                code = channel.Read();
            }

            for (var row = 1L; code >= 0; row++) {
                var length = 0L;
                ends.Clear();

                while (true) {
                    var quoted = code == quote;

                    if (quoted) {
                        code = channel.Read();
                    }

                    while (code >= 0) {
                        if (quoted && code == quote) {
                            code = channel.Read();

                            if (code != quote) {
                                quoted = false;
                                continue;
                            }
                        }
                        else if (!quoted && (code == separator || code is '\n' or '\r')) {
                            break;
                        }

                        if (length == capacity && (capacity == Memory.Limit || !memory.TryResize(buffer, capacity = Math.Min(capacity * 2, Memory.Limit)))) {
                            return Errors.Thrown(-59);
                        }

                        memory[buffer + length++] = code;
                        code = channel.Read();
                    }

                    ends.Add(length);

                    if (code != separator) {
                        break;
                    }

                    code = channel.Read();
                }

                if (code == '\r' && channel.Peek() == '\n') {
                    channel.Read();
                }

                if (visit(buffer, ends, row) is not Ok and var result) {
                    return result;
                }

                if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                    return interrupted;
                }

                if (code >= 0) {
                    code = channel.Read();
                }
            }

            return Result.Ok;
        }
        catch (Interruption) {
            return Errors.Thrown(Errors.UserInterrupt);
        }
        catch (IOException exception) {
            return new Error(Errors.FileError, $"Unable to read the file: {exception.Message}");
        }
        catch (NotSupportedException) {
            return new Error(Errors.FileError, "Unable to read the file.");
        }
        finally {
            memory.TryFree(buffer);
        }
    }

    private static byte[] ToUtf8(ReadOnlySpan<long> text) {
        var stream = new MemoryStream();
        new StreamChannel(stream, binary: false).Write(text);

        return stream.ToArray();
    }

    private static List<long> FromUtf8(byte[] bytes) {
        var channel = new StreamChannel(new MemoryStream(bytes), binary: false);
        var codes = new List<long>(bytes.Length);

        for (var code = channel.Read(); code >= 0; code = channel.Read()) {
            codes.Add(code);
        }

        return codes;
    }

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

    private static Result PushCodes(State state, ReadOnlySpan<long> codes) {
        if (state.Transient(codes, out var address) is Error error) {
            return error;
        }

        state.Stack.Push(address, codes.Length);

        return Result.Ok;
    }

    private static Result PushBytes(State state, ReadOnlySpan<byte> bytes) {
        var codes = new long[bytes.Length];

        for (var i = 0; i < bytes.Length; i++) {
            codes[i] = bytes[i];
        }

        return PushCodes(state, codes);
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
