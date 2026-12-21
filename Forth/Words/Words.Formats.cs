using System.Buffers.Text;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Forth;

public static partial class Words {
    private static WordSet FormatWords() => new("Data formats") {
        ["CSV-SEPARATOR", """
            ( -- char )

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
            ( -- char )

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

                if (!state.TryGetFile(id, out var file)) {
                    return new Error(Errors.FileError, "Invalid file.");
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
            The string only lasts until the word finishes, so copy it with MOVE or $! if you need it for longer.
            It throws exception -38 if there's no file with that name, or -37 if it can't read it.

            Under FILE-SYSTEM-EXECUTE, it reads the file from that file system instead of the disk.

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
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -12 if a character of the first string is above 255, since it isn't a byte, so use >UTF8 first for text.
            It throws exception -24 if the label has anything but printable ASCII characters, or a space or hyphen at either end or next to another.

            >PEM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PEM>, >BASE64, SPIT-FILE
            """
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

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            It throws exception -273 if the text has no -----BEGIN line, or if the first block's -----END line is missing or names another label, or the base64 between them is damaged, rather than skip to a later block.

            PEM> isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >PEM, BASE64>, SLURP-FILE
            """
        ] =
            Region((state, address, length) => {
                var text = ReadText(state, address, length);
                var start = text.IndexOf("-----BEGIN ", StringComparison.Ordinal);

                if (start < 0 || !PemEncoding.TryFind(text[start..], out var fields) || fields.Location.Start.Value != 0) {
                    return new Error(Errors.InvalidEncoding, "Requires PEM, with base64 between a -----BEGIN line and an -----END line that name the same label.");
                }

                var bytes = new byte[fields.DecodedDataLength];
                Convert.TryFromBase64Chars(text[start..][fields.Base64Data], bytes, out _);

                return PushBytes(state, bytes);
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

    private static Result EachRow(State state, Fid file, Func<long, List<long>, long, Result> visit) {
        var memory = state.Memory;
        var separator = memory[State.CsvSeparator];
        var quote = memory[State.CsvQuote];
        var capacity = 256L;
        var ends = new List<long>();

        memory.TryAllocate(capacity, out var buffer);

        try {
            var code = file.Read();

            if (code == 0xFEFF) {
                code = file.Read();
            }

            for (var row = 1L; code >= 0; row++) {
                var length = 0L;
                ends.Clear();

                while (true) {
                    var quoted = code == quote;

                    if (quoted) {
                        code = file.Read();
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

                        if (length == capacity && (capacity == Memory.Limit || !memory.TryResize(buffer, capacity = Math.Min(capacity * 2, Memory.Limit)))) {
                            return Errors.Thrown(-59);
                        }

                        memory[buffer + length++] = code;
                        code = file.Read();
                    }

                    ends.Add(length);

                    if (code != separator) {
                        break;
                    }

                    code = file.Read();
                }

                if (code == '\r' && file.Peek() == '\n') {
                    file.Read();
                }

                if (visit(buffer, ends, row) is not Ok and var result) {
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
            memory.TryFree(buffer);
        }
    }

    private static byte[] ToUtf8(ReadOnlySpan<long> text) {
        var stream = new MemoryStream();
        new StreamFid(stream, binary: false).Write(text);

        return stream.ToArray();
    }

    private static List<long> FromUtf8(byte[] bytes) {
        var file = new StreamFid(new MemoryStream(bytes), binary: false);
        var codes = new List<long>(bytes.Length);

        for (var code = file.Read(); code >= 0; code = file.Read()) {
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
