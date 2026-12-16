using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Forth;

public static partial class Words {
    private static WordSet TextWords() => new("Text") {
        ["N>S", """
            ( n -- addr u )

            Leaves the number as a string, written in the current BASE.

                42 N>S TYPE  \ 42
                255 HEX N>S DECIMAL TYPE  \ FF

            It's the text that . prints, without the space after it.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            N>S isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>N?, FORMAT, ., <#
            """
        ] =
            Take((state, value) => {
                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                if (state.Transient(Number.Format(value, radix), out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["S>N?", """
            ( addr u -- n flag )

            Reads a number from the string, written in the current BASE.
            It leaves the number and -1 if the whole string is a number, or 0 and 0 if it isn't.

                S" 42" S>N? . .  \ -1 42
                S" 4x2" S>N? . .  \ 0 0

            It reads numbers the way the interpreter does.
            A - in front makes the number negative, and #, $ or % in front means that it's in decimal, hexadecimal or binary, whatever BASE is.
            A character between two ' marks gives the character's code.

                S" $FF" S>N? DROP .  \ 255
                S" 'A'" S>N? DROP .  \ 65

            Spaces before or after the number make it fail, so use TRIM first if there might be some.
            A number with a . in it, such as 1.5, isn't a single-cell number, so it fails too.

            S>N? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: N>S, >NUMBER, TRIM, BASE
            """
        ] =
            Text((state, text) => {
                var isCell = Number.TryParse(text, state.Radix, out var integer, out _) == NumberKind.Cell;

                state.Stack.Push(isCell ? (long)integer : 0, Flag(isCell));

                return Result.Ok;
            }),

        ["STRING-PREFIX?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves -1 if the first string starts with the second one, or 0 if it doesn't.

                S" hello.fth" S" hello" STRING-PREFIX? .  \ -1
                S" hello.fth" S" .fth" STRING-PREFIX? .  \ 0

            Capital letters are different from small ones.
            Every string starts with an empty string.

            STRING-PREFIX? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STRING-SUFFIX?, SEARCH, COMPARE
            """
        ] =
            Regions((state, text, textLength, prefix, prefixLength) => {
                var memory = state.Memory;

                state.Stack.Push(Flag(memory.Span(text, textLength).StartsWith(memory.Span(prefix, prefixLength))));

                return Result.Ok;
            }),

        ["STRING-SUFFIX?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves -1 if the first string ends with the second one, or 0 if it doesn't.

                S" hello.fth" S" .fth" STRING-SUFFIX? .  \ -1
                S" hello.fth" S" hello" STRING-SUFFIX? .  \ 0

            Capital letters are different from small ones.
            Every string ends with an empty string.

            STRING-SUFFIX? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STRING-PREFIX?, SEARCH, COMPARE
            """
        ] =
            Regions((state, text, textLength, suffix, suffixLength) => {
                var memory = state.Memory;

                state.Stack.Push(Flag(memory.Span(text, textLength).EndsWith(memory.Span(suffix, suffixLength))));

                return Result.Ok;
            }),

        ["CAPSCOMPARE", """
            ( addr1 u1 addr2 u2 -- n )

            Compares two strings as COMPARE does, but without caring about capital and small letters.
            It leaves 0 if they're the same, -1 if the first one comes before the second, or 1 if it comes after.

                S" Apple" S" APPLE" CAPSCOMPARE .  \ 0
                S" apple" S" Banana" CAPSCOMPARE .  \ -1
                S" apple" S" Banana" COMPARE .  \ 1

            It compares the capital of each letter, in every language, so é matches É.

            CAPSCOMPARE isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth has it too, but only ignores the case of the letters from A to Z.

            See also: COMPARE, UPPER, EDIT-DISTANCE
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                static long Capital(long code) =>
                    code < 0x80
                    ? code is >= 'a' and <= 'z' ? code - 32 : code
                    : IsCharacter(code) ? Rune.ToUpperInvariant(new Rune((int)code)).Value : code;

                var memory = state.Memory;
                var one = memory.Span(first, firstLength);
                var other = memory.Span(second, secondLength);
                var common = Math.Min(firstLength, secondLength);

                for (var i = 0; i < common; i++) {
                    var a = Capital(one[i]);
                    var b = Capital(other[i]);

                    if (a != b) {
                        state.Stack.Push(a < b ? -1 : 1);
                        return Result.Ok;
                    }
                }

                state.Stack.Push(firstLength.CompareTo(secondLength));

                return Result.Ok;
            }),

        ["EDIT-DISTANCE", """
            ( addr1 u1 addr2 u2 -- n )

            Leaves how many changes turn the first string into the second, where a change adds, removes or replaces a character, or swaps two that are next to each other.

                S" kitten" S" sitting" EDIT-DISTANCE .  \ 3
                S" teh" S" the" EDIT-DISTANCE .  \ 1
                S" same" S" same" EDIT-DISTANCE .  \ 0

            The prompt uses it to suggest the word you meant when you mistype one, and it suits a spell checker, or matching what someone typed to the nearest choice.
            It's the Levenshtein distance, except that a swap is one change rather than two, which is closer to how people mistype.
            Capital and small letters are different, so use LOWER on both strings first to ignore them.
            Its time grows with the product of the two lengths, so it's for words and lines rather than whole files.

            EDIT-DISTANCE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CAPSCOMPARE, COMPARE, LOWER
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                var memory = state.Memory;

                state.Stack.Push(EditDistance<long>(memory.Span(first, firstLength), memory.Span(second, secondLength)));

                return Result.Ok;
            }),

        ["TRIM", """
            ( addr1 u1 -- addr2 u2 )

            Removes the spaces from both ends of a string.

                S"   hello  " TRIM TYPE ." !"  \ hello!

            It also removes tabs, line breaks and the other characters that only make space.
            It leaves part of the same string rather than a copy, as -TRAILING does.

            TRIM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: -TRAILING, /STRING, SPLIT
            """
        ] =
            Region((state, address, length) => {
                static bool IsBlank(long code) =>
                    IsCharacter(code) && Rune.IsWhiteSpace(new Rune((int)code));

                var memory = state.Memory;
                var start = 0;

                while (start < length && IsBlank(memory[address + start])) {
                    start++;
                }

                while (length > start && IsBlank(memory[address + length - 1])) {
                    length--;
                }

                state.Stack.Push(address + start, length - start);

                return Result.Ok;
            }),

        ["UPPER", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string with its small letters changed to capitals.

                S" Hello, World" UPPER TYPE  \ HELLO, WORLD

            It changes letters from every language, such as é to É, and leaves everything else as it is.
            To compare two strings without caring about capitals, use CAPSCOMPARE instead.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            UPPER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOWER, CAPSCOMPARE, COMPARE
            """
        ] =
            Text((state, text) => {
                if (state.Transient(text.ToUpperInvariant(), out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["LOWER", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string with its capital letters changed to small ones.

                S" Hello, World" LOWER TYPE  \ hello, world

            It changes letters from every language, such as É to é, and leaves everything else as it is.
            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            LOWER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UPPER, COMPARE
            """
        ] =
            Text((state, text) => {
                if (state.Transient(text.ToLowerInvariant(), out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["LETTER?", """
            ( xchar -- flag )

            Leaves true if the character is a letter, in any language, or false if it isn't.

                CHAR a LETTER? .  \ -1
                CHAR é LETTER? .  \ -1
                CHAR 7 LETTER? .  \ 0

            It goes by Unicode's categories, so letters without capitals, such as 字, are letters too.
            It leaves false for a number that isn't a character.

            LETTER? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UPPER?, LOWER?, SPACE?, DIGIT?
            """
        ] =
            Classifies(Rune.IsLetter),

        ["UPPER?", """
            ( xchar -- flag )

            Leaves true if the character is a capital letter, in any language, or false if it isn't.

                CHAR A UPPER? .  \ -1
                CHAR É UPPER? .  \ -1
                CHAR a UPPER? .  \ 0

            Letters that have no capitals, such as 字, are neither UPPER? nor LOWER?, though they're LETTER?.
            It leaves false for a number that isn't a character.

            UPPER? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOWER?, LETTER?, UPPER
            """
        ] =
            Classifies(Rune.IsUpper),

        ["LOWER?", """
            ( xchar -- flag )

            Leaves true if the character is a small letter, in any language, or false if it isn't.

                CHAR a LOWER? .  \ -1
                CHAR ß LOWER? .  \ -1
                CHAR A LOWER? .  \ 0

            Letters that have no capitals, such as 字, are neither UPPER? nor LOWER?, though they're LETTER?.
            It leaves false for a number that isn't a character.

            LOWER? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UPPER?, LETTER?, LOWER
            """
        ] =
            Classifies(Rune.IsLower),

        ["SPACE?", """
            ( xchar -- flag )

            Leaves true if the character is white space, or false if it isn't.

                BL SPACE? .  \ -1
                10 SPACE? .  \ -1
                CHAR x SPACE? .  \ 0

            White space is a space, a tab, a line break, a carriage return, a vertical tab or a form feed, or one of Unicode's other spaces, such as the no-break space, $A0.
            It leaves false for a number that isn't a character.

            SPACE? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LETTER?, DIGIT?, TRIM, SKIP
            """
        ] =
            Classifies(Rune.IsWhiteSpace),

        ["DIGIT?", """
            ( char -- u true | false )

            Leaves the value of the character as a digit in the number base that BASE holds, and true, or only false if it isn't one.

                CHAR 7 DIGIT? . .  \ -1 7
                CHAR x DIGIT? .  \ 0
                HEX CHAR f DIGIT? DECIMAL . .  \ -1 15

            The letters stand for the digits from 10 on, as they do in numbers, so A is 10, and a small letter is worth the same as its capital.
            Digits from other scripts, such as ٣, aren't digits to it.
            It throws exception -24 if BASE holds a number below 2 or above 36.

            DIGIT? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >NUMBER, S>N?, BASE, LETTER?
            """
        ] =
            Take((state, character) => {
                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                if (Number.TryGetDigit(character, radix, out var digit)) {
                    state.Stack.Push(digit, -1);
                }
                else {
                    state.Stack.Push(0);
                }

                return Result.Ok;
            }),

        ["SPLIT", """
            ( addr u char xt -- )

            Splits a string into pieces wherever the character is, and runs the word with the execution token xt on each piece.
            The word gets each piece as a string, so it takes ( addr u -- ).

                : .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
                S" red,green,,blue" ',' ' .PIECE SPLIT  \ [red] [green] [] [blue]

            The pieces don't include the character.
            Two of them in a row leave an empty piece in between, so there's always one more piece than there are characters that split them.
            Each piece is part of the same string rather than a copy.

            The word can also use what's under the string on the stack, so this counts the words in a sentence:

                : COUNT-PIECE ( n1 addr u -- n2 )  2DROP 1+ ;
                0 S" the cat sat" BL ' COUNT-PIECE SPLIT .  \ 3

            SPLIT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SPLIT-MATCHES, TRIM, SEARCH, EACH-LINE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 4) {
                    return Errors.Underflow(4);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var separator = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var memory = state.Memory;
                var start = 0L;

                for (var index = 0L; index <= length; index++) {
                    if (index < length && memory[address + index] != separator) {
                        continue;
                    }

                    stateStack.Push(address + start, index - start);

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }

                    start = index + 1;
                }

                return Result.Ok;
            }),

        ["SCAN", """
            ( addr1 u1 char -- addr2 u2 )

            Leaves the rest of the string from the first place that the character is, or an empty string at its end if the character isn't in it.

                S" key=value" '=' SCAN TYPE  \ =value
                S" no equals" '=' SCAN NIP .  \ 0

            The string it leaves is part of the same string, so 1 /STRING steps past the character:

                S" key=value" '=' SCAN 1 /STRING TYPE  \ value

            SCAN isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's the same as Gforth's SCAN, and SCANNER makes a scanner that reads text with regular expressions instead.

            See also: SKIP, SEARCH, SPLIT, SCANNER
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var character = state.Stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var found = state.Memory.Span(address, length).IndexOf(character);
                var skipped = found < 0 ? length : found;

                state.Stack.Push(address + skipped, length - skipped);

                return Result.Ok;
            }),

        ["SKIP", """
            ( addr1 u1 char -- addr2 u2 )

            Leaves the rest of the string from the first character that isn't char, so it skips any of them at the start.

                S"    indented" BL SKIP TYPE  \ indented
                S" 007" '0' SKIP TYPE  \ 7

            It leaves an empty string at the end if every character in the string is char.
            The string it leaves is part of the same string.

            SKIP isn't part of the Forth 2012 standard, so other Forths may not have it.
            It's the same as Gforth's SKIP.

            See also: SCAN, TRIM, SPACE?
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var character = state.Stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var found = state.Memory.Span(address, length).IndexOfAnyExcept(character);
                var skipped = found < 0 ? length : found;

                state.Stack.Push(address + skipped, length - skipped);

                return Result.Ok;
            }),

        ["FORMAT", """
            ( i*x addr u -- addr2 u2 )

            Fills in the placeholders in a string with numbers and strings from the stack, and leaves the result.

                3 10 S" %d of %d done" FORMAT TYPE  \ 3 of 10 done

            The placeholders are:

            - %d for a number, in decimal
            - %x and %X for a number in hexadecimal, with small or capital letters
            - %b and %o for a number in binary or octal
            - %c for a character
            - %s for a string, as addr u
            - %q for a string in quotation marks, with its special characters written the way S\" reads them
            - %f for a number from the float stack, with 6 decimal places
            - %e for a number from the float stack, in scientific notation
            - %g for a number from the float stack, as F. prints it
            - %% for a percent sign

            The first placeholder takes the deepest value, so the values go on the stack in the same order as their placeholders in the string:

                S" Ada" 36 S" %s is %d" FORMAT TYPE  \ Ada is 36
                255 255 S" %d is $%X" FORMAT TYPE  \ 255 is $FF
                1.5E0 S" %g%%" FORMAT TYPE  \ 1.5%

            A number between the % and the letter is a width, the fewest columns that the value takes up, with spaces in front.
            A - before the width puts the spaces after the value instead, and a 0 before it fills a number with zeros.
            A width never cuts a value that's wider.

                42 42 42 S" [%5d] [%-5d] [%05d]" FORMAT TYPE  \ [   42] [42   ] [00042]

            A . and a number after the width is the precision.
            It's the number of decimal places for %f and %e, the number of significant digits for %g, the fewest digits for a whole number, and the most characters to keep from a string.

                3.14159E0 3.14159E0 S" %.2f|%10.3e|" FORMAT TYPE  \ 3.14| 3.142e+00|

            Widths count columns on the screen, as X-WIDTH does, so a Chinese character counts as two and tables still line up.
            The placeholders work as they do in C's printf and Go's fmt.Printf.
            %d, %x, %X, %b and %o ignore BASE.
            %x, %X, %b and %o treat the number as unsigned, so -1 is ffffffffffffffff.
            %g uses PRECISION unless it has a precision of its own.
            It throws exception -24 if a % in the string isn't followed by one of those letters.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            FORMAT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: N>S, TABULATE, TYPE, F., PRECISION
            """
        ] =
            new(state => {
                static bool Placeholder(string format, ref int index, out bool left, out bool zero, out int width, out int precision) {
                    static bool Read(string format, ref int index, out int value) {
                        value = 0;

                        for (; index < format.Length && char.IsAsciiDigit(format[index]); index++) {
                            value = value * 10 + format[index] - '0';

                            if (value > Memory.Limit) {
                                return false;
                            }
                        }

                        return true;
                    }

                    left = zero = false;
                    precision = -1;

                    for (; index < format.Length && format[index] is '-' or '0'; index++) {
                        left |= format[index] == '-';
                        zero |= format[index] == '0';
                    }

                    if (!Read(format, ref index, out width)) {
                        return false;
                    }

                    if (index < format.Length && format[index] == '.') {
                        index++;

                        if (!Read(format, ref index, out precision)) {
                            return false;
                        }
                    }

                    return index < format.Length && format[index] is 'd' or 'x' or 'X' or 'b' or 'o' or 'c' or 's' or 'q' or 'f' or 'e' or 'g' or '%';
                }

                static string Quoted(ReadOnlySpan<char> text) {
                    var quoted = new StringBuilder(text.Length + 2).Append('"');

                    foreach (var rune in text.EnumerateRunes()) {
                        var escape = rune.Value switch {
                            '"' => "\\\"",
                            '\\' => "\\\\",
                            '\n' => "\\n",
                            '\t' => "\\t",
                            '\r' => "\\r",
                            '\a' => "\\a",
                            '\b' => "\\b",
                            '\e' => "\\e",
                            '\f' => "\\f",
                            '\v' => "\\v",
                            0 => "\\z",
                            < 0x20 or >= 0x7F and < 0xA0 => $"\\x{rune.Value:x2}",
                            _ => null,
                        };

                        if (escape is null) {
                            quoted.Append(rune.ToString());
                        }
                        else {
                            quoted.Append(escape);
                        }
                    }

                    return quoted.Append('"').ToString();
                }

                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var format = ReadText(state, address, length).ToString();
                var cellCount = 0;
                var floatCount = 0;

                for (var index = 0; index < format.Length; index++) {
                    if (format[index] != '%') {
                        continue;
                    }

                    index++;

                    if (!Placeholder(format, ref index, out _, out _, out _, out _)) {
                        return Errors.Argument("Requires d, x, X, b, o, c, s, q, f, e, g or % after each %, with any flags, width and precision between.");
                    }

                    switch (format[index]) {
                        case 's' or 'q':
                            cellCount += 2;
                            break;

                        case 'f' or 'e' or 'g':
                            floatCount++;
                            break;

                        case not '%':
                            cellCount++;
                            break;
                    }
                }

                if (stateStack.Count < cellCount) {
                    return Errors.Underflow(cellCount + 2);
                }

                if (state.Floats.Count < floatCount) {
                    return Errors.FloatsUnderflow(floatCount);
                }

                var cells = new long[cellCount];
                for (var index = cellCount - 1; index >= 0; index--) {
                    cells[index] = stateStack.Pop();
                }

                var floats = new double[floatCount];
                for (var index = floatCount - 1; index >= 0; index--) {
                    floats[index] = state.Floats.Pop();
                }

                var text = new StringBuilder(format.Length);
                Span<char> digits = stackalloc char[Number.MaxLength];
                var cell = 0;
                var real = 0;

                for (var index = 0; index < format.Length; index++) {
                    if (format[index] != '%') {
                        text.Append(format[index]);
                        continue;
                    }

                    index++;
                    Placeholder(format, ref index, out var left, out var zero, out var width, out var precision);

                    var verb = format[index];
                    var sign = "";
                    string body;

                    switch (verb) {
                        case 'd' or 'x' or 'X' or 'b' or 'o':
                            var value = cells[cell++];

                            if (verb == 'd') {
                                sign = value < 0 ? "-" : "";
                                body = Number.Format(value, 10, digits)[sign.Length..].ToString();
                            }
                            else {
                                body = Number.Format((ulong)value, negative: false, verb is 'b' ? 2 : verb is 'o' ? 8 : 16, digits).ToString();
                            }

                            if (verb == 'x') {
                                body = body.ToLowerInvariant();
                            }

                            if (precision >= 0) {
                                body = body.PadLeft(precision, '0');
                                zero = false;
                            }

                            break;

                        case 'c':
                            var code = cells[cell++];
                            body = (IsCharacter(code) ? new Rune((int)code) : Rune.ReplacementChar).ToString();
                            zero = false;
                            break;

                        case 's' or 'q':
                            var start = cells[cell++];
                            var size = cells[cell++];

                            if (!state.Memory.Contains(start, size)) {
                                return Errors.Range();
                            }

                            var chars = ReadText(state, start, (int)size);

                            if (precision >= 0) {
                                var kept = 0;

                                for (var runes = 0; runes < precision && kept < chars.Length; runes++) {
                                    kept += char.IsSurrogatePair(chars[kept], kept + 1 < chars.Length ? chars[kept + 1] : '\0') ? 2 : 1;
                                }

                                chars = chars[..kept];
                            }

                            body = verb == 's' ? chars.ToString() : Quoted(chars);
                            zero = false;
                            break;

                        case 'f' or 'e' or 'g':
                            var number = floats[real++];

                            if (!double.IsFinite(number)) {
                                body = Number.FormatFixed(number, state.Precision);
                                zero = false;
                            }
                            else if (verb == 'f') {
                                body = number.ToString($"F{(precision < 0 ? 6 : precision)}", CultureInfo.InvariantCulture);
                            }
                            else if (verb == 'e') {
                                var scientific = number.ToString($"E{(precision < 0 ? 6 : precision)}", CultureInfo.InvariantCulture);
                                var at = scientific.IndexOf('E');
                                var exponent = int.Parse(scientific.AsSpan(at + 1), CultureInfo.InvariantCulture);

                                body = string.Create(CultureInfo.InvariantCulture, $"{scientific.AsSpan(0, at)}e{(exponent < 0 ? '-' : '+')}{Math.Abs(exponent):00}");
                            }
                            else {
                                body = Number.FormatFixed(number, precision < 0 ? state.Precision : Math.Max(precision, 1));
                            }

                            if (body.StartsWith('-')) {
                                sign = "-";
                                body = body[1..];
                            }

                            break;

                        default:
                            text.Append('%');
                            continue;
                    }

                    var room = width - Output.Columns(sign) - Output.Columns(body);

                    if (room <= 0) {
                        text.Append(sign).Append(body);
                    }
                    else if (left) {
                        text.Append(sign).Append(body).Append(' ', room);
                    }
                    else if (zero) {
                        text.Append(sign).Append('0', room).Append(body);
                    }
                    else {
                        text.Append(' ', room).Append(sign).Append(body);
                    }
                }

                if (state.Transient(text.ToString(), out var result, out var resultLength) is Error error) {
                    return error;
                }

                stateStack.Push(result, resultLength);

                return Result.Ok;
            }),

        ["TABULATE", """
            ( addr1 u1 -- addr2 u2 )

            Lines up text in columns, and leaves the result.
            A tab separates each cell in a line from the next, and each column is as wide as its widest cell, with two spaces between columns.

                S\" Name\tBorn\nAda Lovelace\t1815\nAlan Turing\t1912" TABULATE  2DUP TYPE  DROP FREE THROW
                \ Name          Born
                \ Ada Lovelace  1815
                \ Alan Turing   1912

            A column lines up on the right when every cell below its first line is a number, such as 42, -3.5 or 12%, so a heading sits over its numbers.
            Spaces at either end of a cell don't count, so cells can come from ., which prints a space after each number.
            With >STRING-EXECUTE, it lines up anything that a word prints:

                : PLANET ( addr u n -- )  >R TYPE 9 EMIT R> . CR ;
                : PLANETS ( -- )  ." Planet" 9 EMIT ." Moons" CR  S" Earth" 1 PLANET  S" Jupiter" 95 PLANET ;
                ' PLANETS >STRING-EXECUTE  2DUP TABULATE  2DUP TYPE  DROP FREE THROW  DROP FREE THROW
                \ Planet   Moons
                \ Earth        1
                \ Jupiter     95

            A line without a tab stays as it is and ends the table, so the lines after it can be a table of their own, with its own widths.
            Widths count columns on the screen, as X-WIDTH does, so text with wide characters still lines up.
            It works like Go's text/tabwriter.

            The string is in memory reserved by ALLOCATE, so give it back with FREE when you've finished with it.

            TABULATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >STRING-EXECUTE, FORMAT, X-WIDTH
            """
        ] =
            Text((state, text) => {
                static bool IsNumber(string cell) {
                    var index = 0;
                    var digits = 0;

                    if (index < cell.Length && cell[index] is '-' or '+') {
                        index++;
                    }

                    for (; index < cell.Length && char.IsAsciiDigit(cell[index]); index++) {
                        digits++;
                    }

                    if (index < cell.Length && cell[index] == '.') {
                        for (index++; index < cell.Length && char.IsAsciiDigit(cell[index]); index++) {
                            digits++;
                        }
                    }

                    if (digits == 0) {
                        return false;
                    }

                    if (index < cell.Length && cell[index] is 'e' or 'E') {
                        index++;

                        if (index < cell.Length && cell[index] is '-' or '+') {
                            index++;
                        }

                        var start = index;

                        while (index < cell.Length && char.IsAsciiDigit(cell[index])) {
                            index++;
                        }

                        if (index == start) {
                            return false;
                        }
                    }

                    if (index < cell.Length && cell[index] == '%') {
                        index++;
                    }

                    return index == cell.Length;
                }

                var lines = text.Split('\n');

                for (var first = 0; first < lines.Length;) {
                    if (!lines[first].Contains('\t')) {
                        first++;
                        continue;
                    }

                    var end = first;
                    while (end < lines.Length && lines[end].Contains('\t')) {
                        end++;
                    }

                    var rows = new string[end - first][];
                    var columns = 0;

                    for (var row = 0; row < rows.Length; row++) {
                        rows[row] = lines[first + row].Split('\t', StringSplitOptions.TrimEntries);
                        columns = Math.Max(columns, rows[row].Length);
                    }

                    var widths = new int[columns];
                    var numbers = new bool[columns];
                    var words = new bool[columns];

                    for (var row = 0; row < rows.Length; row++) {
                        for (var column = 0; column < rows[row].Length; column++) {
                            var cell = rows[row][column];

                            widths[column] = Math.Max(widths[column], Output.Columns(cell));

                            if (row > 0 && cell.Length > 0) {
                                if (IsNumber(cell)) {
                                    numbers[column] = true;
                                }
                                else {
                                    words[column] = true;
                                }
                            }
                        }
                    }

                    var line = new StringBuilder();

                    for (var row = 0; row < rows.Length; row++) {
                        line.Clear();

                        for (var column = 0; column < rows[row].Length; column++) {
                            var cell = rows[row][column];
                            var room = widths[column] - Output.Columns(cell);

                            if (column > 0) {
                                line.Append("  ");
                            }

                            if (numbers[column] && !words[column]) {
                                line.Append(' ', room).Append(cell);
                            }
                            else {
                                line.Append(cell).Append(' ', room);
                            }
                        }

                        lines[first + row] = line.ToString().TrimEnd(' ');
                    }

                    first = end;
                }

                return Allocated(state, string.Join('\n', lines));
            }),

        ["$!", """
            ( addr u $addr -- )

            Keeps a copy of the string in the variable at $addr, in place of what was there before.
            $@ gives it back.

                VARIABLE NAME
                S" Ada" NAME $!
                NAME $@ TYPE  \ Ada

            The copy is in memory reserved by ALLOCATE, so the string can be as long as you like, and the variable only holds its address.
            Give the memory back with $FREE when you've finished with the string.
            The variable has to hold 0, as a new VARIABLE does, or a string from $! or $+!.

            $! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $@, $+!, $FREE, VARIABLE
            """
        ] =
            new(state => StoreString(state, append: false)),

        ["$@", """
            ( $addr -- addr u )

            Leaves the string kept in the variable at $addr by $! or $+!.

                VARIABLE GREETING
                S" Hello" GREETING $!
                GREETING $@ TYPE  \ Hello

            It leaves an empty string if the variable holds 0, as a new VARIABLE does.
            The string stays where it is until the next $!, $+! or $FREE on the same variable.

            $@ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $+!, $FREE
            """
        ] =
            Address((state, variable) => {
                if (GetStringBuffer(state, variable, out var buffer, out _) is Error error) {
                    return error;
                }

                state.Stack.Push(buffer == 0 ? 0 : buffer + 1, buffer == 0 ? 0 : state.Memory[buffer]);

                return Result.Ok;
            }),

        ["$+!", """
            ( addr u $addr -- )

            Adds a copy of the string to the end of the one kept in the variable at $addr.

                VARIABLE LIST
                S" one" LIST $!
                S" , two" LIST $+!
                LIST $@ TYPE  \ one, two

            If the variable holds 0, as a new VARIABLE does, it works like $!.
            It makes the memory bigger in large steps, so adding to a string many times is still quick.

            $+! isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $@, $FREE
            """
        ] =
            new(state => StoreString(state, append: true)),

        ["$FREE", """
            ( $addr -- )

            Gives back the memory of the string kept in the variable at $addr, and sets the variable to 0, which is an empty string.

                VARIABLE NAME
                S" Ada" NAME $!
                NAME $FREE
                NAME $@ NIP .  \ 0

            It does nothing if the variable already holds 0.

            $FREE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $@, $+!, FREE
            """
        ] =
            Address((state, variable) => {
                if (GetStringBuffer(state, variable, out var buffer, out _) is Error error) {
                    return error;
                }

                if (buffer != 0) {
                    state.Memory.TryFree(buffer);
                    state.Memory[variable] = 0;
                }

                return Result.Ok;
            }),

        ["MATCH?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves -1 if the first string contains a match for the pattern in the second string, or 0 if it doesn't.

                S" order 66 shipped" S" \d+" MATCH? .  \ -1
                S" no numbers here" S" \d+" MATCH? .  \ 0

            It remembers the first match it finds, and GROUP gives its text and the text of its captures, the parts of the pattern in brackets:

                S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" MATCH? DROP
                1 GROUP TYPE SPACE 3 GROUP TYPE  \ 2026 25

            The pattern is a regular expression, written the way .NET writes them.
            The parts you'll use most are:

            - . for any character, \d for a digit, \w for a letter, digit or _, and \s for a space, tab or line break
            - [abc] for any one of a, b or c, [a-z] for any one from a to z, and [^abc] for anything but a, b or c
            - * after something for any number of it, + for one or more, and ? for none or one
            - ^ and $ for the start and end of the string
            - | between choices, and brackets around a part of the pattern to capture it
            - \ before any of .$^{[(|)*+?\ to match the character itself, as in \.

            Capitals are different from small letters, unless the pattern starts with (?i):

                S" Hello" S" (?i)^hello$" MATCH? .  \ -1

            A pattern sees most emoji, and the other characters above U+FFFF, as two characters each.
            So . on its own matches only half of one, but .+ or [^,]+ match whole ones.

            Write patterns with S" rather than S\", so their \ characters stay as they are.
            To match a " character, which can't go inside S", write \x22.
            It throws exception -268 if the pattern isn't valid, with a message that says what's wrong with it.

            MATCH? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GROUP, EACH-MATCH, REPLACE-ALL, SPLIT-MATCHES, SEARCH
            """
        ] =
            Regions((state, text, textLength, pattern, patternLength) => {
                var input = ReadText(state, text, textLength).ToString();

                if (FindMatch(state, input, ReadText(state, pattern, patternLength).ToString(), out var match) is Error error) {
                    return error;
                }

                state.LastMatch = match;
                state.Stack.Push(Flag(match.Success));

                return Result.Ok;
            }),

        ["GROUP", """
            ( n -- addr u )

            Leaves the text of capture n from the last match that MATCH? found, or the whole match for 0.

                S" width = 80" S" (\w+)\s*=\s*(\d+)" MATCH? DROP
                0 GROUP TYPE  \ width = 80
                2 GROUP TYPE  \ 80

            The captures are numbered in the order their opening brackets come in the pattern, starting from 1.
            It leaves an empty string if there's no capture n, if capture n took no part in the match, or if the last MATCH? didn't find one.
            In the word that EACH-MATCH runs, it gives the captures of the match that EACH-MATCH has reached.

            The text is copied when MATCH? runs, so changing the string afterwards doesn't change what GROUP gives.
            The string GROUP leaves is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            GROUP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MATCH?, EACH-MATCH
            """
        ] =
            Take((state, number) => {
                var text = number is >= 0 and <= int.MaxValue && state.LastMatch is { } match ? match.Groups[(int)number].Value : "";
                if (state.Transient(text, out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["EACH-MATCH", """
            ( addr1 u1 addr2 u2 xt -- )

            Runs the word with the execution token xt once for each match of the pattern in the second string, from the start of the first string to its end.
            The word takes ( -- ), and GROUP gives it the text of the match and of its captures.

                : .MATCH ( -- )  0 GROUP TYPE SPACE ;
                S" 3 cats, 12 dogs and 1 bird" S" \d+" ' .MATCH EACH-MATCH  \ 3 12 1

            Each match starts after the end of the one before, so they don't overlap.
            The word can also use what's under the strings on the stack, so this adds up the numbers in a string:

                : ADD-NUMBER ( n1 -- n2 )  0 GROUP S>N? DROP + ;
                0 S" 3 cats, 12 dogs and 1 bird" S" \d+" ' ADD-NUMBER EACH-MATCH .  \ 16

            When it's finished, GROUP gives the captures of the match it gave before EACH-MATCH started, so one EACH-MATCH can run inside another.
            It throws exception -268 if the pattern isn't valid, as MATCH? does.

            EACH-MATCH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MATCH?, GROUP, SPLIT-MATCHES
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 5) {
                    return Errors.Underflow(5);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var patternValid = TryPopRegion(state, out var pattern, out var patternLength);
                var textValid = TryPopRegion(state, out var text, out var textLength);

                if (!patternValid || !textValid) {
                    return Errors.Range();
                }

                var input = ReadText(state, text, textLength).ToString();

                if (FindMatch(state, input, ReadText(state, pattern, patternLength).ToString(), out var match) is Error error) {
                    return error;
                }

                var previous = state.LastMatch;

                try {
                    for (; match.Success; match = match.NextMatch()) {
                        state.LastMatch = match;

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }
                    }
                }
                catch (RegexMatchTimeoutException) {
                    return state.Scheduler.TimeLimit();
                }
                finally {
                    state.LastMatch = previous;
                }

                return Result.Ok;
            }),

        ["SPLIT-MATCHES", """
            ( addr1 u1 addr2 u2 xt -- )

            Splits the first string into pieces wherever the pattern in the second string matches, and runs the word with the execution token xt on each piece.
            The word gets each piece as a string, so it takes ( addr u -- ).

                : .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
                S" one  two   three" S" \s+" ' .PIECE SPLIT-MATCHES  \ [one] [two] [three]

            It works like SPLIT, but with a pattern in place of a character, so the pieces can be split by several characters, or by different ones:

                S" a, b ;c" S" \s*[,;]\s*" ' .PIECE SPLIT-MATCHES  \ [a] [b] [c]

            The pieces don't include the matches.
            There's always one more piece than there are matches, so a match at the start or end of the string leaves an empty piece there.
            To split a line into words, TRIM it first, so spaces at its ends don't leave empty pieces.
            Each piece is part of the same string rather than a copy.

            It throws exception -268 if the pattern isn't valid, as MATCH? does.

            SPLIT-MATCHES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SPLIT, EACH-MATCH, MATCH?, TRIM
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 5) {
                    return Errors.Underflow(5);
                }

                if (!state.TryGetWord(stateStack.Pop(), out var visit)) {
                    return Errors.Token();
                }

                var patternValid = TryPopRegion(state, out var pattern, out var patternLength);
                var textValid = TryPopRegion(state, out var text, out var textLength);

                if (!patternValid || !textValid) {
                    return Errors.Range();
                }

                var input = ReadText(state, text, textLength).ToString();

                if (FindMatch(state, input, ReadText(state, pattern, patternLength).ToString(), out var match) is Error error) {
                    return error;
                }

                var position = 0;
                var cell = 0L;
                var start = 0L;

                try {
                    for (; match.Success; match = match.NextMatch()) {
                        for (; position < match.Index; position++) {
                            cell += char.IsLowSurrogate(input[position]) ? 0 : 1;
                        }

                        stateStack.Push(text + start, cell - start);

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }

                        for (; position < match.Index + match.Length; position++) {
                            cell += char.IsLowSurrogate(input[position]) ? 0 : 1;
                        }

                        start = cell;
                    }
                }
                catch (RegexMatchTimeoutException) {
                    return state.Scheduler.TimeLimit();
                }

                stateStack.Push(text + start, textLength - start);

                return visit.Call(state);
            }),

        ["REPLACE-ALL", """
            ( addr1 u1 addr2 u2 addr3 u3 -- addr4 u4 )

            Leaves a copy of the first string with every match of the pattern in the second string replaced by the third string.

                S" one, two,three" S" ,\s*" S" ; " REPLACE-ALL TYPE  \ one; two; three

            In the third string, $1 stands for the text of capture 1, $2 for capture 2 and so on, and $0 for the whole match.
            Write $$ for a $ sign.

                S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" S" $3/$2/$1" REPLACE-ALL TYPE  \ 25/12/2026

            It leaves a copy of the first string as it is if the pattern doesn't match.
            It throws exception -268 if the pattern isn't valid, as MATCH? does.

            The string is temporary, like the ones S" makes outside of a definition: it's replaced once you've made eight more.
            To keep it for longer, copy it somewhere else with MOVE, or keep it in a variable with $!.

            REPLACE-ALL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MATCH?, GROUP, SUBSTITUTE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 6) {
                    return Errors.Underflow(6);
                }

                var replacementValid = TryPopRegion(state, out var replacement, out var replacementLength);
                var patternValid = TryPopRegion(state, out var pattern, out var patternLength);
                var textValid = TryPopRegion(state, out var text, out var textLength);

                if (!replacementValid || !patternValid || !textValid) {
                    return Errors.Range();
                }

                var input = ReadText(state, text, textLength).ToString();
                var expression = ReadText(state, pattern, patternLength).ToString();
                string replaced;

                var substitute = ReadText(state, replacement, replacementLength).ToString();

                try {
                    replaced = Compile(state, expression).Replace(input, substitute);
                }
                catch (RegexMatchTimeoutException) {
                    return state.Scheduler.TimeLimit();
                }
                catch (ArgumentException exception) {
                    return new Error(Errors.InvalidPattern, exception.Message);
                }

                if (state.Transient(replaced, out var address, out var length) is Error error) {
                    return error;
                }

                stateStack.Push(address, length);

                return Result.Ok;
            }),

        ["SCANNER", """
            ( addr u -- s )

            Copies the string into a scanner, and leaves its address.
            A scanner keeps a position in its text, which starts at 0, and SCAN? reads what a regular expression matches there and moves past it:

                S" width=80" SCANNER VALUE SC
                S" \w+" SC SCAN? . 0 GROUP TYPE  \ -1 width
                S" =" SC SCAN? .  \ -1
                SC SCAN-REST TYPE  \ 80

            So a parser can read its text one token at a time, in time that grows with the length of the text.
            MATCH? on the rest of the text would take time that grows with the square of its length, because it copies the rest every time.
            SCAN-POS and SCAN-SEEK read and set the position, so a parser can go back and try something else, and SCAN-LINE tells where the position is, for error messages.

            The address is a handle: it holds the scanner's own copy of the text, which SCAN-REST leaves part of, and only the words that work on scanners can use it.
            FREE gives back the scanner and its text.

            SCANNER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN?, SCAN-REST, SCAN-POS, SCAN-SEEK, SCAN-END?, SCAN-LINE, MATCH?, FREE
            """
        ] =
            Region((state, address, length) => {
                var text = ReadText(state, address, length).ToString();
                var memory = state.Memory;

                memory.TryAllocate(length, out var scanner);
                memory.Span(address, length).CopyTo(memory.Span(scanner, length));
                memory.Attach(scanner, new Scanner(text, length));
                state.Stack.Push(scanner);

                return Result.Ok;
            }),

        ["SCAN?", """
            ( addr u s -- flag )

            Leaves true if the pattern in the string matches the text of the scanner s at its position, and moves the position past the match.
            Otherwise it leaves false, and the position stays where it was.

                S" 12 + 345" SCANNER VALUE SC
                S" \d+" SC SCAN? . SC SCAN-POS .  \ -1 2
                S" \d+" SC SCAN? . SC SCAN-POS .  \ 0 2

            The match has to start right at the position, so it never skips ahead to a match further on.
            Like MATCH?, it remembers the match, and GROUP gives its text and the text of its captures:

                S" \s*([-+*/])\s*" SC SCAN? DROP 1 GROUP TYPE  \ +

            The pattern is a regular expression, written as MATCH? explains.
            A pattern that can match nothing, such as \s*, always leaves true, and doesn't move the position if there's nothing to match.
            A match that ends halfway through a character above U+FFFF, as . on its own can, moves past the whole character.
            ^ only matches at the start of the text, but lookbehinds and \b see the text before the position, so \b works on the first character there.

            It throws exception -268 if the pattern isn't valid, and -269 if s isn't a scanner.

            SCAN? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCANNER, GROUP, SCAN-REST, SCAN-SEEK, MATCH?
            """
        ] =
            Scanning(3, (state, scanner, _) => {
                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                Match match;

                try {
                    match = Compile(state, ReadText(state, address, length).ToString(), anchored: true).Match(scanner.Text, scanner.Index);
                }
                catch (RegexMatchTimeoutException) {
                    return state.Scheduler.TimeLimit();
                }
                catch (ArgumentException exception) {
                    return new Error(Errors.InvalidPattern, exception.Message);
                }

                if (match.Success) {
                    scanner.Advance(match.Length);
                }

                state.LastMatch = match;
                state.Stack.Push(Flag(match.Success));

                return Result.Ok;
            }),

        ["SCAN-REST", """
            ( s -- addr u )

            Leaves the text of the scanner s from its position to the end.

                S" key: value" SCANNER VALUE SC
                S" \w+:\s*" SC SCAN? DROP
                SC SCAN-REST TYPE  \ value

            The string is part of the scanner's own copy of the text, so it lasts until FREE gives back the scanner.
            It throws exception -269 if s isn't a scanner.

            SCAN-REST isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN?, SCAN-POS, SCANNER
            """
        ] =
            Scanning(1, (state, scanner, handle) => {
                state.Stack.Push(handle + scanner.Position, scanner.Length - scanner.Position);

                return Result.Ok;
            }),

        ["SCAN-POS", """
            ( s -- u )

            Leaves the position of the scanner s: how many characters of its text it has gone past.

                S" let x = 1" SCANNER VALUE SC
                S" let\s+" SC SCAN? DROP
                SC SCAN-POS .  \ 4

            A parser that tries one way of reading the text, and then another, keeps the position from before the first, and gives it to SCAN-SEEK to go back.
            It throws exception -269 if s isn't a scanner.

            SCAN-POS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-SEEK, SCAN-LINE, SCAN-REST
            """
        ] =
            Scanning(1, (state, scanner, _) => {
                state.Stack.Push(scanner.Position);

                return Result.Ok;
            }),

        ["SCAN-SEEK", """
            ( u s -- )

            Moves the position of the scanner s to u, counted in characters from the start of its text.

                S" 3.14" SCANNER VALUE SC
                SC SCAN-POS  S" \d+\." SC SCAN? .  \ -1
                SC SCAN-SEEK  SC SCAN-REST TYPE  \ 3.14

            0 is the start, and the length of the text is the end, where SCAN-END? leaves true.
            It throws exception -24 if u is past the end of the text, and -269 if s isn't a scanner.

            SCAN-SEEK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-POS, SCAN-END?, SCANNER
            """
        ] =
            Scanning(2, (state, scanner, _) => {
                var position = state.Stack.Pop();

                if ((ulong)position > (ulong)scanner.Length) {
                    return Errors.Argument($"Requires a position from 0 to {scanner.Length}.");
                }

                scanner.Seek(position);

                return Result.Ok;
            }),

        ["SCAN-END?", """
            ( s -- flag )

            Leaves true if the scanner s has reached the end of its text, or false if there's more.

                S" 42" SCANNER VALUE SC
                SC SCAN-END? .  \ 0
                S" \d+" SC SCAN? DROP
                SC SCAN-END? .  \ -1

            A parser checks it once it has finished, so that text it didn't understand at the end is an error rather than ignored.
            It throws exception -269 if s isn't a scanner.

            SCAN-END? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-REST, SCAN-POS, SCANNER
            """
        ] =
            Scanning(1, (state, scanner, _) => {
                state.Stack.Push(Flag(scanner.Position == scanner.Length));

                return Result.Ok;
            }),

        ["SCAN-LINE", """
            ( s -- line column )

            Leaves the line and the column of the position of the scanner s, both counting from 1, for messages that say where something in the text is wrong.

                S\" a = 1\nb = ?" SCANNER VALUE SC
                S" [^?]*" SC SCAN? DROP
                SC SCAN-LINE SWAP . .  \ 2 5

            A line ends at each line feed, so lines that end with a carriage return and a line feed, as on Windows, count the same.
            Each character counts as one column, a tab included.
            It counts on from where it counted the last time, so it's quick to use for every token, as long as the position only moves forward.
            It throws exception -269 if s isn't a scanner.

            SCAN-LINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN-POS, SCANNER
            """
        ] =
            Scanning(1, (state, scanner, _) => {
                var (line, column) = scanner.Locate();

                state.Stack.Push(line, column);

                return Result.Ok;
            }),

        ["TEMPLATE", """
            ( addr u -- xt )

            Turns the string into a word that prints it, and leaves the word's execution token.
            Forth code can go between {{ and }}, and it runs where it sits each time the word runs, so what it prints goes into the text there:

                S" 2 + 3 = {{ 2 3 + . }}" TEMPLATE  EXECUTE  \ 2 + 3 = 5

            The code in all the blocks goes into one definition, so a loop or an IF can start in one block and end in another, with text between them:

                S" {{ 4 1 DO }}<li>{{ I N>S TYPE }}</li>{{ LOOP }}" TEMPLATE  EXECUTE  \ <li>1</li><li>2</li><li>3</li>

            The code uses the stack and the program's words as any definition does, so the word can take what it prints from the stack:

                S" {{ TYPE }} is {{ . }}years old." TEMPLATE CONSTANT AGE
                42 S" Ada" AGE EXECUTE  \ Ada is 42 years old.

            The text outside the blocks prints as it is, except that a line with nothing on it but blocks and white space doesn't print its spaces or its line break.
            That way a block that only starts or ends a loop can have a line of its own without leaving a blank line, as TEMPLATE-FILE shows.
            A block ends at the first }} after its {{, so its code can't hold }}, and there's no way to escape {{ in the text, so print it from a block with S" {{" TYPE.

            EXECUTE runs the template, OUTFILE-EXECUTE writes what it prints to a file, and >STRING-EXECUTE makes a string of it.
            If HTML-ESCAPE is TRUE, the template escapes what its code prints, to suit a web page.

            It throws exception -22 if a {{ has no }}, if a control structure such as DO is unfinished at the end, or if a block ends the definition with ; or [.
            An error in the code says which line of the string the code is on.
            It can't be used while a definition is being written.

            TEMPLATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMPLATE-FILE, HTML-ESCAPE, RAW-TYPE, >STRING-EXECUTE, OUTFILE-EXECUTE, FORMAT
            """
        ] =
            Text((state, text) => Template(state, text, null)),

        ["TEMPLATE-FILE", """
            ( addr u -- xt )

            Reads the file with the name in the string and turns what's in it into a word that prints it, as TEMPLATE does, so that a web page, a report or a file of code can be written as it will look.

                S\" <ul>\n{{ 4 1 DO }}\n  <li>Item {{ I N>S TYPE }}</li>\n{{ LOOP }}\n</ul>\n" S" list.html" SPIT-FILE
                S" list.html" TEMPLATE-FILE  EXECUTE
                \ <ul>
                \   <li>Item 1</li>
                \   <li>Item 2</li>
                \   <li>Item 3</li>
                \ </ul>

            The lines with only {{ 4 1 DO }} and {{ LOOP }} on them don't print, since they hold nothing but blocks and white space.

            An error in the code says the file's name and the line, as it would for INCLUDE.
            It throws exception -38 if the file isn't there, -37 if it can't be read, and -22 for the same mistakes as TEMPLATE.

            TEMPLATE-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMPLATE, HTML-ESCAPE, SLURP-FILE
            """
        ] =
            Text((state, name) => {
                string text;

                try {
                    using var reader = new StreamReader(state.OpenRead(name));
                    text = reader.ReadToEnd();
                }
                catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException) {
                    return new Error(Errors.MissingFile, $"File not found: {name}");
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return new Error(Errors.FileError, $"Unable to read {name}: {exception.Message}");
                }

                return Template(state, text, name);
            }),

        ["HTML-ESCAPE", """
            ( -- flag )

            Leaves whether TEMPLATE and TEMPLATE-FILE make templates for web pages, which escape what their code prints.
            It's FALSE at first, and it's a VALUE, so TO changes it.
            A template keeps the setting that it was made with.

                : DISH ( -- addr u )  S" Fish & Chips" ;
                TRUE TO HTML-ESCAPE
                S" <p title='{{ DISH TYPE }}'>{{ DISH TYPE }}</p>" TEMPLATE  EXECUTE  \ <p title='Fish &amp; Chips'>Fish &amp; Chips</p>

            The template's own text prints as it is, while what its code prints is escaped to suit the part of the page that it lands in, as Go's html/template does.
            Text and attributes get &, <, >, " and ' written as >HTML writes them, and an attribute without quotes gets spaces, = and ` written as numbered entities as well, so that it can't end early.

            A URL, in an attribute such as href or src, keeps only links that start with http:, https: or mailto:, or with no scheme at all, and the rest become #ZgotmplZ, as in Go, so that javascript: can't get in:

                S" <a href='{{ TYPE }}'>Home</a>" TEMPLATE CONSTANT LINK
                S" https://example.com/" LINK EXECUTE  \ <a href='https://example.com/'>Home</a>
                S" javascript:alert(1)" LINK EXECUTE  \ <a href='#ZgotmplZ'>Home</a>

            Characters that don't belong in a URL are written with %, and after a ? or # so are &, = and the like, so that each block is one value in a query.

            In a script, or an attribute such as onclick, what the code prints goes in as a JavaScript value.
            Text that's already JSON, such as a number, true, or what the JSON words write, goes in as it is, and any other text as a quoted string:

                S" <script>let name = {{ TYPE }}, age = {{ . }};</script>" TEMPLATE CONSTANT PERSON
                42 S" Ada" PERSON EXECUTE  \ <script>let name = "Ada", age = 42;</script>

            Either way, <, > and & are written as \u escapes, so that the text can't end the script.
            Put the block between quotes in the template to always get a string, since in a string, a template literal or a regular expression, it's escaped to stay inside.
            In a style sheet or a style attribute, a value that could do more than set a property, such as one with a semicolon or brackets, becomes ZgotmplZ, and in a string there it's written with CSS escapes.
            Between the attributes in a tag, the code can print the names of attributes, but not ones such as onclick, style or href whose values need escaping of their own.
            In a comment, what the code prints is left out.

            Words that a template calls are escaped too, and so is a template made while HTML-ESCAPE was FALSE.
            A template that escapes, run by another one, prints its own text as it is, and carries on from where the other one is in the page.
            Use RAW-TYPE to print HTML that the program made, and that it trusts.
            OUTFILE-EXECUTE and >STRING-EXECUTE inside a template aren't escaped, since they don't print into the page.

            HTML-ESCAPE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMPLATE, RAW-TYPE, >HTML, >URL
            """
        ] =
            new Value(State.HtmlEscape),

        ["RAW-TYPE", """
            ( addr u -- )

            Prints the string as TYPE does, except that a template made while HTML-ESCAPE was TRUE doesn't escape it, so it can print HTML that the program made:

                : STRONG ( addr u -- )  S" <strong>" RAW-TYPE  TYPE  S" </strong>" RAW-TYPE ;
                : DISH ( -- addr u )  S" Fish & Chips" ;
                TRUE TO HTML-ESCAPE
                S" <p>{{ DISH STRONG }}</p>" TEMPLATE  EXECUTE  \ <p><strong>Fish &amp; Chips</strong></p>

            The template follows what RAW-TYPE prints, just as it follows its own text, so what comes after is escaped to suit where it lands.
            Only print text that the program trusts, since nothing stops it from putting a script in the page.
            Anywhere else, it's the same as TYPE.

            RAW-TYPE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HTML-ESCAPE, TEMPLATE, TYPE
            """
        ] =
            Text((state, text) => {
                RawType(state.Output, text);
                return Result.Ok;
            }),
    };

    [Inline]
    private static Word Classifies(Func<Rune, bool> test) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var code = state.Stack.Pop();

        state.Stack.Push(Flag(IsCharacter(code) && test(new Rune((int)code))));

        return Result.Ok;
    });

    [Inline]
    private static Word Scanning(int depth, Func<State, Scanner, long, Result> action) => new(state => {
        if (state.Stack.Count < depth) {
            return Errors.Underflow(depth);
        }

        var handle = state.Stack.Pop();

        return state.Memory.TryGetHandle<Scanner>(handle, out var scanner) ? action(state, scanner, handle) : new Error(Errors.InvalidHandle, "Requires a scanner from SCANNER.");
    });

    private static Result StoreString(State state, bool append) {
        var stateStack = state.Stack;
        if (stateStack.Count < 3) {
            return Errors.Underflow(3);
        }

        var variable = stateStack.Pop();
        var memory = state.Memory;

        if (!memory.Contains(variable)) {
            return Errors.Address();
        }

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        return StoreString(state, variable, memory.Span(address, length).ToArray(), append);
    }

    private static Result StoreString(State state, long variable, ReadOnlySpan<long> text, bool append) {
        var memory = state.Memory;

        if (GetStringBuffer(state, variable, out var buffer, out var size) is Error error) {
            return error;
        }

        var start = append && buffer != 0 ? memory[buffer] : 0;

        if (Reserve(state, variable, ref buffer, size, 1 + start + text.Length) is Error full) {
            return full;
        }

        if (!append) {
            memory.Detach(buffer);
        }

        memory[buffer] = start + text.Length;

        text.CopyTo(memory.Span(buffer + 1 + start, text.Length));

        return Result.Ok;
    }

    private static Result Reserve(State state, long variable, ref long buffer, long size, long needed) {
        var memory = state.Memory;

        if (buffer == 0) {
            if (!memory.TryAllocate(Math.Max(needed, 16), out buffer)) {
                return Errors.Thrown(-59);
            }

            memory[variable] = buffer;
        }
        else if (size < needed && !memory.TryResize(buffer, Math.Max(needed, Math.Min(needed * 2, Memory.Limit)))) {
            return Errors.Thrown(-61);
        }

        return Result.Ok;
    }

    private static Result GetStringBuffer(State state, long variable, out long buffer, out long size) {
        var memory = state.Memory;
        buffer = memory[variable];
        size = 0;

        if (buffer == 0 || memory.TryGetSize(buffer, out size) && size > 0 && (ulong)memory[buffer] < (ulong)size) {
            return Result.Ok;
        }

        return new Error(Errors.InvalidAddress, "Requires a variable that holds 0 or a string from $! or $+!.");
    }

    private static Regex Compile(State state, string source, bool anchored = false) {
        var patterns = anchored ? state.AnchoredPatterns : state.Patterns;

        if (!patterns.TryGetValue(source, out var found)) {
            if (anchored) {
                _ = new Regex(source);
            }

            if (patterns.Count >= 64) {
                patterns.Clear();
            }

            patterns[source] = found = new Pattern(anchored ? $@"\G(?:{source})" : source);
        }

        var pattern = (Pattern)found;
        pattern.Limit = state.Scheduler.TimeLeft() ?? Regex.InfiniteMatchTimeout;

        return pattern;
    }

    private static Result FindMatch(State state, string input, string pattern, out Match match) {
        match = Match.Empty;

        try {
            match = Compile(state, pattern).Match(input);
            return Result.Ok;
        }
        catch (RegexMatchTimeoutException) {
            return state.Scheduler.TimeLimit();
        }
        catch (ArgumentException exception) {
            return new Error(Errors.InvalidPattern, exception.Message);
        }
    }

    private static Result Template(State state, string text, string? path) {
        if (state.IsDefining) {
            return new Error(Errors.CompilerNesting, "Cannot be used inside a definition.");
        }

        var escaping = state.Memory[State.HtmlEscape] != 0;

        Begin(state, "");

        var word = state.Definition!.Word;
        var source = new TemplateSource();
        Result result;

        state.Push(source);

        try {
            result = Compose(state, word, source, text, escaping);
        }
        finally {
            state.Pop();
        }

        if (result is Error { Located: false } error && (source.Line > 0 || path is not null)) {
            result = source.Line == 0
                ? error with { Message = $"{path}: {error.Message}", Located = true }
                : path is null
                    ? error with { Message = $"Line {source.Line} of the template: {error.Message}" }
                    : error with { Message = $"{path}:{source.Line}: {error.Message}", Located = true };
        }

        if (result is Ok && Dictionary[";"].Action(state) is not Ok and var unclosed) {
            result = path is null || unclosed is not Error { Located: false } open ? unclosed : open with { Message = $"{path}: {open.Message}", Located = true };
        }

        if (result is not Ok) {
            state.Control.Clear();
            state.Definition = null;
            state.IsCompiling = false;

            return result;
        }

        word.Source = text;

        if (path is not null) {
            word.File = Path.GetFullPath(path);
            word.Line = 1;
        }

        if (escaping) {
            var run = word.Action;

            word.Action = state => {
                var output = state.Output;

                if (output.Escaper is not null) {
                    return run(state);
                }

                var escaper = new Escaper(output);

                output.Escaper = escaper;

                try {
                    return run(state);
                }
                finally {
                    output.Escaper = null;
                    escaper.Flush();
                }
            };
        }

        return Result.Ok;
    }

    private static Result Compose(State state, Word word, TemplateSource source, string text, bool escaping) {
        var blocks = new List<(int Open, int Close)>();

        for (var from = 0; text.IndexOf("{{", from, StringComparison.Ordinal) is >= 0 and var open;) {
            var close = text.IndexOf("}}", open + 2, StringComparison.Ordinal);

            if (close < 0) {
                return Errors.Mismatch($"Unclosed {{{{ on line {text.AsSpan(0, open).Count('\n') + 1}.");
            }

            blocks.Add((open, close));
            from = close + 2;
        }

        var printed = new bool[text.Length];

        for (int i = 0, block = 0; i < text.Length; i++) {
            while (block < blocks.Count && i >= blocks[block].Close + 2) {
                block++;
            }

            printed[i] = block == blocks.Count || i < blocks[block].Open;
        }

        for (var start = 0; start < text.Length;) {
            var end = text.IndexOf('\n', start) is >= 0 and var newline ? newline + 1 : text.Length;
            var code = false;
            var blank = true;

            for (var i = start; i < end; i++) {
                code |= !printed[i];
                blank &= !printed[i] || char.IsWhiteSpace(text[i]);
            }

            if (code && blank) {
                Array.Fill(printed, false, start, end - start);
            }

            start = end;
        }

        var line = 1;
        var at = 0;

        foreach (var (open, close) in blocks) {
            Print(state, text, printed, at, open, escaping);

            line += text.AsSpan(at, open - at).Count('\n');
            source.Serve(text[(open + 2)..close], line);
            state.Tokens.Reset(source);

            do {
                if (Interpreter.Interpret(state) is not Ok and var failed) {
                    return failed;
                }
            } while (state.Refill());

            if (!state.IsCompiling || !ReferenceEquals(state.Definition?.Owner, word)) {
                return Errors.Mismatch("A block can't end the template's definition.");
            }

            line += text.AsSpan(open, close - open).Count('\n');
            at = close + 2;
        }

        Print(state, text, printed, at, text.Length, escaping);

        return Result.Ok;
    }

    private static void Print(State state, string text, bool[] printed, int from, int to, bool escaping) {
        var kept = new StringBuilder(to - from);

        for (var i = from; i < to; i++) {
            if (printed[i]) {
                kept.Append(text[i]);
            }
        }

        if (kept.Length == 0) {
            return;
        }

        var piece = kept.ToString();

        state.Compile(
            escaping
                ? state => {
                    RawType(state.Output, piece);
                    return Result.Ok;
                }
                : state => {
                    state.Output.Write(piece);
                    return Result.Ok;
                },
            Effect.None
        );
    }

    private static void RawType(Output output, string text) {
        if (output.Escaper is { } escaper) {
            escaper.Raw(text);
        }
        else {
            output.Write(text);
        }
    }

    public static int EditDistance<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) where T : IEquatable<T> {
        var rows = new int[3, b.Length + 1];

        for (var j = 0; j <= b.Length; j++) {
            rows[0, j] = j;
        }

        for (var i = 1; i <= a.Length; i++) {
            var (current, previous, before) = (i % 3, (i - 1) % 3, (i + 1) % 3);
            rows[current, 0] = i;

            for (var j = 1; j <= b.Length; j++) {
                var cost = a[i - 1].Equals(b[j - 1]) ? 0 : 1;
                var best = Math.Min(Math.Min(rows[previous, j] + 1, rows[current, j - 1] + 1), rows[previous, j - 1] + cost);

                if (i > 1 && j > 1 && a[i - 1].Equals(b[j - 2]) && a[i - 2].Equals(b[j - 1])) {
                    best = Math.Min(best, rows[before, j - 2] + 1);
                }

                rows[current, j] = best;
            }
        }

        return rows[a.Length % 3, b.Length];
    }
}
