using System.Buffers.Text;
using System.Runtime.CompilerServices;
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
            The number n stands for the file, and comes from OPEN-FILE, OPEN-PIPE or S>FILE, or is STDIN.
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

        [">BASE32", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the bytes of the string in base32, which writes any bytes with the letters A to Z and the digits 2 to 7.
            It adds = to the end to make the length a multiple of 8.

                S" Hi!" >BASE32 TYPE  \ JBUSC===

            It takes more characters than base64, but has no symbols and only one case, so people can read it out and type it in.
            The secret keys for two-factor sign-in codes are written in it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            >BASE32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BASE32>, >BASE64, >HEX, >UTF8
            """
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
            It skips white space, such as the spaces that some apps put between groups of letters in a secret key:

                S" jbsw y3dp" BASE32> TYPE  \ Hello

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -273 if there's any other character in the string, or the last character doesn't make a whole byte.

            BASE32> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >BASE32, BASE64>, HEX>, HMAC-SHA1
            """
        ] =
            Region((state, address, length) => {
                var text = state.Memory.Span(address, length);
                var codes = new long[length * 5 / 8 + 1];
                var count = 0;
                var digits = 0;
                var bits = 0;
                var buffer = 0;
                var end = -1;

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

                    if (bits >= 8) {
                        bits -= 8;
                        codes[count++] = (buffer >> bits) & 0xFF;
                    }
                }

                if (digits % 8 is 1 or 3 or 6) {
                    return new Error(Errors.InvalidEncoding, "Requires base32 whose last character makes a whole byte.");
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

        ["BE@", """
            ( addr u -- x )

            Reads a number from the u bytes at addr, most significant byte first, which is called big-endian.
            Network protocols and most file formats write numbers this way:

                S" 012c" HEX> BE@ .  \ 300

            The bytes are one to a character, as they are in a file opened with BIN, and u is 1 to 8.
            The number is unsigned, so use SIGN-EXTEND for one that can be negative.
            It throws exception -24 if u isn't from 1 to 8, and -12 if a character is above 255, since it isn't a byte.

            BE@ isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, reads these numbers with W@, L@ and X@, then WBE, LBE and XBE.

            See also: LE@, BE!, SIGN-EXTEND, VARINT@, HEX>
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
            It throws exception -24 if u isn't from 1 to 8, and -12 if a character is above 255, since it isn't a byte.

            LE@ isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, reads these numbers with W@, L@ and X@, then WLE, LLE and XLE.

            See also: BE@, LE!, SIGN-EXTEND, HEX>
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
            It throws exception -24 if u isn't from 1 to 8.

            BE! isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, writes these numbers with WBE, LBE and XBE, then W!, L! and X!.

            See also: LE!, BE@, >VARINT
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
            It throws exception -24 if u isn't from 1 to 8.

            LE! isn't part of the Forth 2012 standard.
            Gforth, which has a byte at each address, writes these numbers with WLE, LLE and XLE, then W!, L! and X!.

            See also: BE!, LE@, CRC16-MODBUS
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

        ["VARINT@", """
            ( addr u1 -- x u2 )

            Reads a varint from the u1 bytes at addr, and leaves the number and how many bytes it took.
            A varint has 7 bits of the number in each byte, lowest first, with the top bit set in every byte but the last, so small numbers take fewer bytes.
            Protocol Buffers, WebAssembly and Go write numbers this way:

                S" ac02" HEX> VARINT@ . .  \ 2 300

            The varint can have other bytes after it, and u2 says where they start.
            The number is unsigned, and takes up to 10 bytes.
            It throws exception -273 if the bytes end before the varint does, or its number doesn't fit in a cell, and -12 if a character is above 255, since it isn't a byte.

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
                        return new Error(Errors.InvalidEncoding, "Requires a varint whose number fits in a cell.");
                    }

                    value |= (ulong)(code & 0x7F) << (7 * i);

                    if (code < 0x80) {
                        state.Stack.Push((long)value, i + 1);
                        return Result.Ok;
                    }
                }

                return new Error(Errors.InvalidEncoding, "Requires a varint that ends before the bytes do.");
            }),

        [">VARINT", """
            ( x -- addr u )

            Leaves x as a varint, the bytes that VARINT@ reads, taking x as unsigned.

                300 >VARINT >HEX TYPE  \ ac02
                5 >VARINT >HEX TYPE  \ 05

            Numbers below 128 take 1 byte, and the biggest take 10.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.

            >VARINT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: VARINT@, BE!, >HEX
            """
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

            See also: HMAC-SHA256, SHA1, SHA512, >HEX, >BASE64, SLURP-FID
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha256().Hash(bytes))),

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

            See also: SHA256, HMAC-SHA1, HMAC-SHA512, DIGEST=, >HEX, >BASE64
            """
        ] =
            Signing(() => new Sha256()),

        ["SHA1", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-1 hash of the bytes in the string, as a string of 20 bytes.
            >HEX shows it as the 40 hexadecimal digits that sha1sum prints:

                S" abc" SHA1 >HEX TYPE  \ a9993e364706816aba3e25717850c26c9cd0d89d

            SHA-1 is broken for security, because people can make two strings with the same hash, so use SHA256 for that.
            It's still fine for finding damaged data, and for the protocols that ask for it.
            Git names each file that it stores by the SHA-1 of the file after a short header:

                S\" blob 6\zhello\n" SHA1 >HEX TYPE  \ ce013625030ba8dba906f756967f9e9ca394464a

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            SHA1 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA1, MD5, >HEX
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha1().Hash(bytes))),

        ["HMAC-SHA1", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA1 of the message addr1 u1 with the key addr2 u2, as a string of 20 bytes.

                S" what do ya want for nothing?" S" Jefe" HMAC-SHA1 >HEX TYPE  \ effcdf6ae5eb2fa2d27416d5f184df9c259a7c79

            SHA-1's weakness doesn't make HMAC-SHA1 unsafe, and older web services still sign requests with it.
            The six-digit codes that authenticator apps show for two-factor sign-in come from it, with the time as the message and a secret key that BASE32> reads.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            HMAC-SHA1 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA1, BASE32>, BE!
            """
        ] =
            Signing(() => new Sha1()),

        ["SHA512", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the SHA-512 hash of the bytes in the string, as a string of 64 bytes.
            >HEX shows it as the 128 hexadecimal digits that sha512sum prints:

                S" abc" SHA512 >HEX TYPE  \ ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            SHA512 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, HMAC-SHA512, >HEX
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, new Sha512().Hash(bytes))),

        ["HMAC-SHA512", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves the HMAC-SHA512 of the message addr1 u1 with the key addr2 u2, as a string of 64 bytes.

                S" what do ya want for nothing?" S" Jefe" HMAC-SHA512 >HEX TYPE
                \ 164b7a7bfcf819e2e395fbe73b56e0a387bd64222e831fd610270cd7ea2505549758bf75c05a994a6d034f65f8f0e6fdcaeab1a34d4a6b4b636e070a38bce737

            Some web services, such as cryptocurrency exchanges, sign requests with it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            HMAC-SHA512 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, SHA512, DIGEST=
            """
        ] =
            Signing(() => new Sha512()),

        ["MD5", """
            ( addr1 u1 -- addr2 u2 )

            Leaves the MD5 hash of the bytes in the string, as a string of 16 bytes.
            >HEX shows it as the 32 hexadecimal digits that md5sum prints:

                S" abc" MD5 >HEX TYPE  \ 900150983cd24fb0d6963f7d28e17f72

            MD5 is broken for security, because people can make two strings with the same hash, so use SHA256 for that.
            It's still fine for finding damaged data, and for the older file formats and protocols that ask for it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            MD5 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, SHA1, CRC32, >HEX
            """
        ] =
            Bytes((state, bytes) => PushBytes(state, new Md5().Hash(bytes))),

        ["PBKDF2-SHA256", """
            ( addr1 u1 addr2 u2 u -- addr3 u3 )

            Leaves a key of 32 bytes made from the password addr1 u1 and the salt addr2 u2, with u rounds of HMAC-SHA256.

                S" correct horse" S" salt" 1000 PBKDF2-SHA256 >HEX TYPE  \ 6e8453a042a842bdb62de0d3c870ec1241e90ec0ce4f2589ab5e87927122c1e5

            The rounds make it slow on purpose, so that someone who gets the keys can't try many passwords to find one that makes them.
            Store the key rather than the password, and check a password by making its key again and comparing them with DIGEST=.
            Each password needs a salt of its own, such as 16 bytes from RANDOM-BYTES, kept with the key, so that two people with the same password don't get the same key.
            OWASP recommends 600000 rounds.
            The key is the same as the one Python's hashlib.pbkdf2_hmac makes with SHA-256.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -24 if u is less than 1, and -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            PBKDF2-SHA256 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, DIGEST=, RANDOM-BYTES
            """
        ] =
            new(state => {
                if (state.Stack.Count < 5) {
                    return Errors.Underflow(5);
                }

                var rounds = state.Stack.Pop();
                var saltValid = TryPopRegion(state, out var salt, out var saltLength);
                var passwordValid = TryPopRegion(state, out var password, out var passwordLength);

                if (!saltValid || !passwordValid) {
                    return Errors.Range();
                }

                if (rounds < 1) {
                    return Errors.Argument($"Requires at least 1 round, not {rounds}.");
                }

                if (ReadBytes(state, password, passwordLength, out var key) is Error badPassword) {
                    return badPassword;
                }

                if (ReadBytes(state, salt, saltLength, out var start) is Error badSalt) {
                    return badSalt;
                }

                var hmac = new Hmac(() => new Sha256(), key);
                var block = new byte[start.Length + 4];
                var link = new byte[hmac.Size];
                var result = new byte[hmac.Size];

                start.CopyTo(block, 0);

                block[^1] = 1;
                
                hmac.Sign(block, link);
                link.CopyTo(result, 0);

                for (var round = 1L; round < rounds; round++) {
                    hmac.Sign(link, link);

                    for (var i = 0; i < result.Length; i++) {
                        result[i] ^= link[i];
                    }

                    if ((round & 1023) == 0 && state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                        return interrupted;
                    }
                }

                return PushBytes(state, result);
            }),

        ["DIGEST=", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves true if the two strings are the same, and takes as long however much of them matches.

                S" GET /orders" S" secret" HMAC-SHA256  S" GET /orders" S" secret" HMAC-SHA256  DIGEST= .  \ -1

            Use it to check a signature, a key or a token that someone sent.
            COMPARE stops at the first difference, so the time it took would tell someone who's guessing how much of a guess was right.
            Strings of different lengths are different at once, since the length of a digest is no secret.

            DIGEST= isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HMAC-SHA256, PBKDF2-SHA256, COMPARE
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                state.Stack.Push(Flag(firstLength == secondLength && Same(state.Memory.Span(first, firstLength), state.Memory.Span(second, secondLength))));

                return Result.Ok;

                [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
                static bool Same(ReadOnlySpan<long> a, ReadOnlySpan<long> b) {
                    var difference = 0L;

                    for (var i = 0; i < a.Length; i++) {
                        difference |= a[i] ^ b[i];
                    }

                    return difference == 0;
                }
            }),

        ["CRC32", """
            ( addr u -- x )

            Leaves the CRC-32 of the bytes in the string, a checksum that finds damaged data.
            Zip, gzip and PNG files keep one for each part:

                S" 123456789" CRC32 HEX.  \ $CBF43926

            It's the same as Python's zlib.crc32.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            CRC32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ADLER32, CRC16-MODBUS, CRC16-XMODEM, SHA256
            """
        ] =
            Bytes((state, bytes) => {
                state.Stack.Push(Checksum.Crc32(bytes));

                return Result.Ok;
            }),

        ["CRC16-MODBUS", """
            ( addr u -- x )

            Leaves the CRC-16 that Modbus puts at the end of each message on a serial line, a checksum that finds damaged data.

                S" 123456789" CRC16-MODBUS HEX.  \ $4B37

            Modbus sends it low byte first, so LE! adds it to a message:

                CREATE REQUEST 8 CHARS ALLOT
                S" 010300000001" HEX> REQUEST SWAP MOVE
                REQUEST 6 CRC16-MODBUS  REQUEST 6 CHARS + 2 LE!
                REQUEST 8 >HEX TYPE  \ 010300000001840a

            There are many kinds of CRC-16, and CRC16-XMODEM is another.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            CRC16-MODBUS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CRC16-XMODEM, CRC32, LE!, OPEN-SERIAL
            """
        ] =
            Bytes((state, bytes) => {
                var crc = 0xFFFF;

                foreach (var value in bytes) {
                    crc ^= value;

                    for (var bit = 0; bit < 8; bit++) {
                        crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1;
                    }
                }

                state.Stack.Push(crc);

                return Result.Ok;
            }),

        ["CRC16-XMODEM", """
            ( addr u -- x )

            Leaves the CRC-16 that XMODEM, YMODEM and ZMODEM send after each block of a file, a checksum that finds damaged data.

                S" 123456789" CRC16-XMODEM HEX.  \ $31C3

            It's the CRC-16 with the CCITT polynomial that starts from 0, and those protocols send it high byte first, as BE! writes it.
            There are many kinds of CRC-16, and CRC16-MODBUS is another.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            CRC16-XMODEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CRC16-MODBUS, CRC32, BE!
            """
        ] =
            Bytes((state, bytes) => {
                var crc = 0;

                foreach (var value in bytes) {
                    crc ^= value << 8;

                    for (var bit = 0; bit < 8; bit++) {
                        crc = ((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1) & 0xFFFF;
                    }
                }

                state.Stack.Push(crc);

                return Result.Ok;
            }),

        ["ADLER32", """
            ( addr u -- x )

            Leaves the Adler-32 checksum of the bytes in the string, which zlib puts at the end of the data that it compresses.

                S" Wikipedia" ADLER32 HEX.  \ $11E60398

            It's quicker to work out than CRC32, but finds less damage in short strings.
            It's the same as Python's zlib.adler32.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            ADLER32 isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CRC32
            """
        ] =
            Bytes((state, bytes) => {
                state.Stack.Push(Checksum.Adler32(bytes));

                return Result.Ok;
            }),

        ["FNV1A", """
            ( addr u -- x )

            Leaves the 64-bit FNV-1a hash of the bytes in the string, a quick hash that spreads strings evenly over its values.

                S" hello" FNV1A HEX.  \ $A430D84680AABD0B

            That suits choosing where to keep something, such as which of 8 servers, or a slot in a cache or a Bloom filter:

                S" user-42" FNV1A 0 8 UM/MOD DROP .  \ 3

            People can easily make strings with the same hash, so it isn't for security.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            FNV1A isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SHA256, CRC32, UM/MOD
            """
        ] =
            Bytes((state, bytes) => {
                var hash = 0xcbf29ce484222325UL;

                foreach (var value in bytes) {
                    hash = (hash ^ value) * 0x100000001b3UL;
                }

                state.Stack.Push((long)hash);

                return Result.Ok;
            }),

        ["DEFLATE", """
            ( addr1 u1 -- addr2 u2 )

            Compresses the bytes in the string with deflate, the compression that zip files, gzip and PNG pictures use, and leaves the compressed bytes as a string.

                S" la la la la la la la la la la la la" DUP .  DEFLATE  DUP .  DROP FREE THROW  \ 35 6

            INFLATE unpacks them again:

                S" la la la la la la la la la la la la" DEFLATE  2DUP INFLATE  2DUP TYPE  DROP FREE THROW  DROP FREE THROW  \ la la la la la la la la la la la la

            The bytes are raw deflate data, without a header or a checksum, as zip files hold them.
            Use GZIP instead for a file that other programs unpack.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            DEFLATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: INFLATE, GZIP, >UTF8, FREE
            """
        ] =
            Bytes((state, bytes) => PushAllocated(state, Deflate.Compress(bytes))),

        ["INFLATE", """
            ( addr1 u1 -- addr2 u2 )

            Unpacks deflate data, and leaves the bytes it held as a string.
            It reads the raw data that DEFLATE makes, and data with zlib's header and checksum, which Python's zlib.compress makes:

                S" 789cf348cdc9c90700058c01f5" HEX> INFLATE  2DUP TYPE  DROP FREE THROW  \ Hello

            It tells the two apart by zlib's header, and checks zlib's Adler-32 checksum.
            PNG pictures, and HTTP answers sent with Content-Encoding: deflate, have zlib's header.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            Use UTF8> on it if the bytes are text with letters outside ASCII.
            It throws exception -288 if the data is damaged or cut off, or -59 if it unpacks to more than ALLOCATE can reserve, so a small file that unpacks to something huge fails rather than filling memory.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            INFLATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DEFLATE, GUNZIP, UNZIP-FILE, UTF8>, FREE
            """
        ] =
            Bytes((state, bytes) => {
                try {
                    using var stream = new InflateStream(new MemoryStream(bytes), InflateStream.IsZlib(bytes));

                    return Unpack(state, stream);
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
                S" Hello, gzip" GZIP  2DUP PACKED WRITE-FILE THROW  DROP FREE THROW
                PACKED CLOSE-FILE THROW
                S" gzip -dc hello.txt.gz" SYSTEM  \ Hello, gzip

            Open the file with BIN, as above, so that the bytes go into it as they are.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            It throws exception -12 if a character is above 255, since it isn't a byte, so use >UTF8 first for text.

            GZIP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GUNZIP, DEFLATE, BIN, >UTF8, FREE
            """
        ] =
            Bytes((state, bytes) => PushAllocated(state, Deflate.Gzip(bytes))),

        ["GUNZIP", """
            ( addr1 u1 -- addr2 u2 )

            Unpacks gzip data, and leaves the bytes it held as a string.

                S" 1f8b08000000000002fff348cdc9c907008289d1f705000000" HEX> GUNZIP  2DUP TYPE  DROP FREE THROW  \ Hello

            It checks the CRC32 and the length that gzip keeps at the end, and unpacks one gzip member after another if there are several.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            Use UTF8> on it if the bytes are text with letters outside ASCII, and OPEN-GUNZIP to read a big .gz file a line at a time instead.
            It throws exception -288 if the data isn't gzip, or is damaged or cut off, or -59 if it unpacks to more than ALLOCATE can reserve.
            It throws exception -12 if a character is above 255, since it isn't a byte.

            GUNZIP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GZIP, OPEN-GUNZIP, INFLATE, UTF8>, FREE
            """
        ] =
            Bytes((state, bytes) => {
                try {
                    using var stream = new GunzipStream(new MemoryStream(bytes));

                    return Unpack(state, stream);
                }
                catch (Corrupt exception) {
                    return new Error(Errors.InvalidCompressed, exception.Message);
                }
            }),

        ["OPEN-GUNZIP", """
            ( n1 -- n2 )

            Leaves a file that unpacks the gzip data in the open file n1 as it's read, so EACH-LINE and READ-LINE go through a .gz file without unpacking it all into memory first.

                S" seq 3 | gzip > numbers.gz" SYSTEM
                S" numbers.gz" R/O OPEN-FILE THROW OPEN-GUNZIP VALUE NUMBERS
                : .LINE ( addr u -- )  TYPE SPACE ;
                NUMBERS ' .LINE EACH-LINE  \ 1 2 3
                NUMBERS CLOSE-FILE THROW

            The number n1 comes from OPEN-FILE, OPEN-PIPE, S>FILE or a socket, and is part of n2 afterwards, so close only n2, which closes n1 as well.
            The new file reads text, or bytes if n1 was opened with BIN.
            Reading it fails with the usual ior, or exception -37, if the data isn't gzip or is damaged.
            It throws exception -21 for STDIN.

            OPEN-GUNZIP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GUNZIP, EACH-LINE, READ-LINE, OPEN-FILE, CLOSE-FILE
            """
        ] =
            Take((state, id) => {
                if (!state.TryGetFile(id, out var channel)) {
                    return new Error(Errors.FileError, "Invalid file.");
                }

                if (channel is not (StreamChannel or StringChannel)) {
                    return new Error(Errors.Unsupported, "Requires a file from OPEN-FILE, OPEN-PIPE, S>FILE or a socket.");
                }

                state.DetachFile(id);
                state.Stack.Push(state.OpenFile(new StreamChannel(new GunzipStream(new ChannelStream(channel)), channel is StreamChannel { Binary: true })));

                return Result.Ok;
            }),

        ["ZIP-FILES", """
            ( addr u xt -- )

            Runs the word with the execution token xt on the name of each file in the zip file named by the string.
            The word takes ( addr2 u2 -- ).
            If site.zip holds a web page and its style sheet:

                : .NAME ( addr u -- )  TYPE CR ;
                S" site.zip" ' .NAME ZIP-FILES
                \ index.html
                \ css/style.css

            Names of files in folders have / between the parts, as zip files keep them, and folders aren't listed on their own.
            The name only lasts a short while, so copy it with MOVE or $! if you need it for longer.
            It throws exception -38 if there's no zip file with that name, -289 if it isn't a zip file or is damaged, or -37 if it can't read it.

            ZIP-FILES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UNZIP-FILE, TAR-FILES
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
                List<ZipEntry> entries;

                try {
                    using var file = new FileStream(name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    entries = Zip.Entries(file);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return ArchiveError(name, exception);
                }

                foreach (var entry in entries) {
                    if (entry.Name.EndsWith('/')) {
                        continue;
                    }

                    if (PushText(state, entry.Name) is Error error) {
                        return error;
                    }

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }

                    if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                        return interrupted;
                    }
                }

                return Result.Ok;
            }),

        ["UNZIP-FILE", """
            ( addr1 u1 addr2 u2 -- addr3 u3 )

            Leaves what's in the file named by the first string, from the zip file named by the second.
            If site.zip holds a web page and its style sheet:

                S" index.html" S" site.zip" UNZIP-FILE  2DUP TYPE  DROP FREE THROW  \ <h1>Hello</h1>

            Name a file in a folder with / between the parts, as ZIP-FILES gives it, such as css/style.css.
            It leaves the bytes as they are, so use UTF8> on them if they're text with letters outside ASCII.
            A .xlsx spreadsheet or a .docx document is a zip file of XML, so UNZIP-FILE and the XML words read them.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            It reads files that are stored as they are or compressed with deflate, which is what zip programs make, and checks their CRC32.
            It throws exception -38 if there's no zip file or no file in it with that name, -289 if it isn't a zip file or is damaged, -21 if the file is encrypted or compressed some other way, -59 if it's bigger than ALLOCATE can reserve, or -37 if it can't read it.

            UNZIP-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ZIP-FILES, UNTAR-FILE, INFLATE, UTF8>, FREE
            """
        ] =
            Regions((state, address, length, zipAddress, zipLength) => {
                var member = ReadText(state, address, length).ToString();
                var name = ReadText(state, zipAddress, zipLength).ToString();
                byte[] data;

                try {
                    using var file = new FileStream(name, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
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

        ["TAR-FILES", """
            ( addr u xt -- )

            Runs the word with the execution token xt on the name of each file in the tar file named by the string.
            The word takes ( addr2 u2 -- ).
            If site.tar.gz holds a web page and its style sheet:

                : .NAME ( addr u -- )  TYPE CR ;
                S" site.tar.gz" ' .NAME TAR-FILES
                \ site/index.html
                \ site/css/style.css

            It reads a tar file compressed with gzip, such as a .tar.gz or .tgz file, as well as one that isn't.
            Names of files in folders have / between the parts, and folders and links aren't listed.
            The name only lasts a short while, so copy it with MOVE or $! if you need it for longer.
            It throws exception -38 if there's no tar file with that name, -289 if it isn't a tar file or is damaged, or -37 if it can't read it.

            TAR-FILES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UNTAR-FILE, ZIP-FILES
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
                    using var stream = TarReader.Open(name);
                    var reader = new TarReader(stream);

                    while (reader.Next()) {
                        if (!reader.IsFile) {
                            continue;
                        }

                        if (PushText(state, reader.Name) is Error error) {
                            return error;
                        }

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                            return interrupted;
                        }
                    }

                    return Result.Ok;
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
            Name a file in a folder with / between the parts, as TAR-FILES gives it.
            If the tar file holds more than one file with the name, it leaves the last, as tar does when it unpacks them all.
            It leaves the bytes as they are, so use UTF8> on them if they're text with letters outside ASCII.
            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.
            It throws exception -38 if there's no tar file or no file in it with that name, -289 if it isn't a tar file or is damaged, -59 if the file is bigger than ALLOCATE can reserve, or -37 if it can't read it.

            UNTAR-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TAR-FILES, UNZIP-FILE, UTF8>, FREE
            """
        ] =
            Regions((state, address, length, tarAddress, tarLength) => {
                var member = ReadText(state, address, length).ToString();
                var name = ReadText(state, tarAddress, tarLength).ToString();
                byte[]? data = null;

                while (member.StartsWith("./", StringComparison.Ordinal)) {
                    member = member[2..];
                }

                try {
                    using var stream = TarReader.Open(name);
                    var reader = new TarReader(stream);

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

    private static Word Signing(Func<Digest> make) => new(state => {
        if (state.Stack.Count < 4) {
            return Errors.Underflow(4);
        }

        var keyValid = TryPopRegion(state, out var key, out var keyLength);
        var messageValid = TryPopRegion(state, out var message, out var messageLength);

        if (!keyValid || !messageValid) {
            return Errors.Range();
        }

        if (ReadBytes(state, key, keyLength, out var secret) is Error badKey) {
            return badKey;
        }

        if (ReadBytes(state, message, messageLength, out var data) is Error badMessage) {
            return badMessage;
        }

        var hmac = new Hmac(make, secret);
        var mac = new byte[hmac.Size];

        hmac.Sign(data, mac);

        return PushBytes(state, mac);
    });

    private static Word ReadingBytes(bool bigEndian) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        var count = state.Stack.Pop();
        var address = state.Stack.Pop();

        if (count is < 1 or > 8) {
            return Errors.Argument($"Requires 1 to 8 bytes, not {count}.");
        }

        if (!state.Memory.Contains(address, count)) {
            return Errors.Range();
        }

        var bytes = state.Memory.Span(address, (int)count);
        var value = 0UL;

        for (var i = 0; i < bytes.Length; i++) {
            var index = bigEndian ? i : bytes.Length - 1 - i;

            if (bytes[index] is < 0 or > 255) {
                return new Error(Errors.TypeMismatch, $"Requires bytes from 0 to 255, not {bytes[index]} at index {index}.");
            }

            value = value << 8 | (ulong)bytes[index];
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

        if (!state.Memory.Contains(address, count)) {
            return Errors.Range();
        }

        var bytes = state.Memory.Span(address, (int)count);

        for (var i = 0; i < bytes.Length; i++) {
            bytes[bigEndian ? bytes.Length - 1 - i : i] = (long)(value & 0xFF);
            value >>= 8;
        }

        return Result.Ok;
    });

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

    private static Result PushAllocated(State state, ReadOnlySpan<byte> bytes) {
        if (bytes.Length > Memory.Limit) {
            return new Error(-59, $"Requires a result of at most {Memory.Limit} bytes.");
        }

        state.Memory.TryAllocate(bytes.Length, out var address);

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

        return PushAllocated(state, bytes.AsSpan(0, count));
    }

    private static Error ArchiveError(string name, Exception exception) =>
        exception switch {
            FileNotFoundException or DirectoryNotFoundException => new Error(Errors.MissingFile, $"File not found: {name}"),
            Corrupt or EndOfStreamException => new Error(Errors.InvalidArchive, exception.Message),
            NotSupportedException => new Error(Errors.Unsupported, exception.Message),
            InsufficientMemoryException => new Error(-59, exception.Message),
            _ => new Error(Errors.FileError, $"Unable to read {name}: {exception.Message}"),
        };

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
