using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet TextWords() => new("Text") {
        ["n>s", """
            ( n -- addr u )

            Leaves the number as a string, written in the current BASE.

                42 N>S TYPE  \ 42
                255 HEX N>S DECIMAL TYPE  \ FF

            It's the text that . prints, without the space after it.
            To keep it for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            N>S isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: S>N?, FORMAT, ., <#
            """,
            Lifetime.ShortLived()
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

        ["s>n?", """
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
            Gforth reads a number with S>NUMBER?, which leaves a double-cell number, and SwiftForth with NUMBER?, which leaves 0, n 1 or d 2, or NUMBER, which aborts if the string isn't a number.

            See also: N>S, >NUMBER, TRIM, BASE
            """
        ] =
            Text((state, text) => {
                var isCell = Number.TryParse(text, state.Radix, out var integer, out _) == NumberKind.Cell;

                state.Stack.Push(isCell ? (long)integer : 0, Flag(isCell));

                return Result.Ok;
            }),

        ["string-prefix?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves -1 if the first string starts with the second one, or 0 if it doesn't.

                S" hello.fth" S" hello" STRING-PREFIX? .  \ -1
                S" hello.fth" S" .fth" STRING-PREFIX? .  \ 0

            Capital letters are different from small ones.
            Every string starts with an empty string.

            STRING-PREFIX? is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STRING-SUFFIX?, SEARCH, COMPARE
            """
        ] =
            Regions((state, text, textLength, prefix, prefixLength) => {
                var memory = state.Memory;

                state.Stack.Push(Flag(memory.Span(text, textLength).StartsWith(memory.Span(prefix, prefixLength))));

                return Result.Ok;
            }),

        ["string-suffix?", """
            ( addr1 u1 addr2 u2 -- flag )

            Leaves -1 if the first string ends with the second one, or 0 if it doesn't.

                S" hello.fth" S" .fth" STRING-SUFFIX? .  \ -1
                S" hello.fth" S" hello" STRING-SUFFIX? .  \ 0

            Capital letters are different from small ones.
            Every string ends with an empty string.

            STRING-SUFFIX? is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: STRING-PREFIX?, SEARCH, COMPARE
            """
        ] =
            Regions((state, text, textLength, suffix, suffixLength) => {
                var memory = state.Memory;

                state.Stack.Push(Flag(memory.Span(text, textLength).EndsWith(memory.Span(suffix, suffixLength))));

                return Result.Ok;
            }),

        ["capscompare", """
            ( addr1 u1 addr2 u2 -- n )

            Compares two strings as COMPARE does, but without caring about capital and small letters.
            It leaves 0 if they're the same, -1 if the first one comes before the second, or 1 if it comes after.

                S" Apple" S" APPLE" CAPSCOMPARE .  \ 0
                S" apple" S" Banana" CAPSCOMPARE .  \ -1
                S" apple" S" Banana" COMPARE .  \ 1

            It compares the strings as CASEFOLD leaves them, so it ignores case in every language, by Unicode's rules.
            é matches É, and ß matches both SS and ẞ:

                S" straße" S" STRASSE" CAPSCOMPARE .  \ 0

            The letters from a to z sort as their capitals do, as they do in Gforth, so _ comes after them.

            CAPSCOMPARE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.
            Gforth's CAPSCOMPARE only ignores the case of the letters from A to Z.

            See also: COMPARE, CASEFOLD, UPPER, EDIT-DISTANCE
            """
        ] =
            Regions((state, first, firstLength, second, secondLength) => {
                var memory = state.Memory;
                var one = memory.Span(first, firstLength);
                var other = memory.Span(second, secondLength);
                Span<long> folded = stackalloc long[3];
                Span<long> otherFolded = stackalloc long[3];
                int i = 0, j = 0, at = 0, count = 0, otherAt = 0, otherCount = 0;

                while (true) {
                    long a, b;

                    if (at == count && otherAt == otherCount && i < one.Length && j < other.Length && (ulong)one[i] < 0x80 && (ulong)other[j] < 0x80) {
                        a = one[i++];
                        b = other[j++];
                    }
                    else {
                        if (at == count && i < one.Length) {
                            count = Casing.Fold(one[i++], folded);
                            at = 0;
                        }

                        if (otherAt == otherCount && j < other.Length) {
                            otherCount = Casing.Fold(other[j++], otherFolded);
                            otherAt = 0;
                        }

                        if (at == count || otherAt == otherCount) {
                            state.Stack.Push(at == count ? otherAt == otherCount ? 0 : -1 : 1);
                            return Result.Ok;
                        }

                        a = folded[at++];
                        b = otherFolded[otherAt++];
                    }

                    a = a is >= 'a' and <= 'z' ? a - 32 : a;
                    b = b is >= 'a' and <= 'z' ? b - 32 : b;

                    if (a != b) {
                        state.Stack.Push(a < b ? -1 : 1);
                        return Result.Ok;
                    }
                }
            }),

        ["edit-distance", """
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

        ["trim", """
            ( addr1 u1 -- addr2 u2 )

            Removes the spaces from both ends of a string.

                S"   hello  " TRIM TYPE ." !"  \ hello!

            It also removes tabs, line breaks and the other characters that only make space.

            TRIM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: -TRAILING, /STRING, SPLIT
            """,
            Lifetime.View()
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

        ["upper", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string with its small letters changed to capitals.

                S" Hello, World" UPPER TYPE  \ HELLO, WORLD

            It changes letters from every language, such as é to É, by Unicode's rules, so a few become more than one letter:

                S" Straße" UPPER TYPE  \ STRASSE

            It leaves everything else as it is.
            To compare two strings without caring about capitals, use CAPSCOMPARE instead.

            To keep it for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            UPPER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOWER, CASEFOLD, CAPSCOMPARE, COMPARE
            """,
            Lifetime.ShortLived()
        ] =
            Mapping(Casing.Upper),

        ["lower", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string with its capital letters changed to small ones.

                S" Hello, World" LOWER TYPE  \ hello, world

            It changes letters from every language, such as É to é, by Unicode's rules, and leaves everything else as it is.
            The Turkish capital İ becomes an i with a combining dot above it, $307, which is two characters, and Σ always becomes σ, even at the end of a word, where Greek writes ς.
            To compare two strings without caring about capitals, use CAPSCOMPARE or CASEFOLD instead.

            To keep it for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            LOWER isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UPPER, CASEFOLD, COMPARE
            """,
            Lifetime.ShortLived()
        ] =
            Mapping(Casing.Lower),

        ["casefold", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string with Unicode's case folding, so that two strings that differ only in their capitals become the same string.

                S" Straße" CASEFOLD TYPE  \ strasse
                S" STRASSE" CASEFOLD TYPE  \ strasse

            It's mostly LOWER, but it also makes the letters that have more than one small form the same, such as ς and σ, and ß and ss.
            Fold a key before you keep it in a table, and fold what you look up too, to find it whatever its capitals:

                TABLE VALUE COLORS
                1 S" Grün" CASEFOLD COLORS TABLE!
                S" GRÜN" CASEFOLD COLORS TABLE@ . .  \ -1 1
                COLORS FREE THROW

            CAPSCOMPARE compares two strings this way without copying them.
            Anything that isn't a letter, and a number that isn't a character, stays as it is.

            CASEFOLD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CAPSCOMPARE, LOWER, UPPER, >NFC
            """,
            Lifetime.ShortLived()
        ] =
            Mapping(Casing.Fold),

        [">nfc", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string in Unicode's Normalization Form C, where a letter and its accents are one character wherever Unicode has one for them.

                CREATE ACCENTED  'e' , $301 ,
                ACCENTED 2 >NFC NIP .  \ 1
                ACCENTED 2 >NFC DROP C@ .  \ 233

            The same text can be written in more than one way: é is the one character $E9, or an e followed by the combining accent $301.
            They look the same, but COMPARE finds them different, so put text from different places through >NFC before comparing it, copying the first with SAVE-MEM since it's short-lived:

                S" é" ACCENTED 2 STR= .  \ 0
                S" é" >NFC SAVE-MEM OVER FREE-LATER DROP  ACCENTED 2 >NFC STR= .  \ -1

            Most text is already in this form, so it usually leaves the same characters.
            It doesn't change characters that only look alike, such as ﬁ and fi.
            Anything that isn't a character stays as it is.

            >NFC isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >NFD, CASEFOLD, COMPARE
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => PushCodes(state, CollectionsMarshal.AsSpan(Normalization.Compose(state.Memory.Span(address, length))))),

        [">nfd", """
            ( addr1 u1 -- addr2 u2 )

            Leaves a copy of the string in Unicode's Normalization Form D, where each letter with an accent is the letter followed by its combining accents, in a fixed order.

                S" é" >NFD NIP .  \ 2
                S" é" >NFD DROP CHAR+ C@ HEX.  \ $301

            The accents that combine with the letter before them are from $300 to $36F, so this takes them off:

                : PLAIN ( addr u -- )  >NFD 0 ?DO  DUP I CHARS + C@  DUP $300 $370 WITHIN IF DROP ELSE EMIT THEN  LOOP DROP ;
                S" crème brûlée" PLAIN  \ creme brulee

            Korean syllables come apart into their letters too.
            It doesn't change characters that only look alike, such as ﬁ and fi.
            Anything that isn't a character stays as it is.

            >NFD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >NFC, XC-CATEGORY, CASEFOLD
            """,
            Lifetime.ShortLived()
        ] =
            Region((state, address, length) => PushCodes(state, CollectionsMarshal.AsSpan(Normalization.Decompose(state.Memory.Span(address, length))))),

        ["letter?", """
            ( xchar -- flag )

            Leaves true if the character is a letter, in any language, or false if it isn't.

                CHAR a LETTER? .  \ -1
                CHAR é LETTER? .  \ -1
                CHAR 7 LETTER? .  \ 0

            It goes by Unicode's categories, so letters without capitals, such as 字, are letters too.
            It leaves false for a number that isn't a character.

            LETTER? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UPPER?, LOWER?, SPACE?, DIGIT?, XC-CATEGORY
            """
        ] =
            Classifies(Rune.IsLetter),

        ["upper?", """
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

        ["lower?", """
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

        ["space?", """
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

        ["digit?", """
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

        ["xc-category", """
            ( xchar -- addr u )

            Leaves Unicode's general category for the character, as its two-letter name.

                CHAR é XC-CATEGORY TYPE  \ Ll
                CHAR 7 XC-CATEGORY TYPE  \ Nd
                CHAR ! XC-CATEGORY TYPE  \ Po
                CHAR 😀 XC-CATEGORY TYPE  \ So

            The first letter says what kind of character it is: L for a letter, M for a mark such as an accent, N for a number, P for punctuation, S for a symbol, Z for a separator such as a space, and C for the rest, such as control characters.
            The second says more, such as u for a capital letter, l for a small one, and d for a decimal digit, so this tells whether a character is punctuation:

                : PUNCTUATION? ( xchar -- flag )  XC-CATEGORY DROP C@ 'P' = ;
                CHAR , PUNCTUATION? .  \ -1

            A surrogate, from $D800 to $DFFF, is Cs, and a number that isn't a character, or that Unicode hasn't given a character to yet, is Cn.
            The categories are Unicode 16's.

            XC-CATEGORY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LETTER?, UPPER?, SPACE?, DIGIT?, >NFD
            """,
            Lifetime.ShortLived()
        ] =
            Take((state, code) => {
                const string names = "LuLlLtLmLoMnMcMeNdNlNoZsZlZpCcCfCsCoPcPdPsPePiPfPoSmScSkSoCn";

                var category = IsCharacter(code)
                    ? (int)Rune.GetUnicodeCategory(new Rune((int)code))
                    : code is >= 0xD800 and <= 0xDFFF ? (int)UnicodeCategory.Surrogate : (int)UnicodeCategory.OtherNotAssigned;

                return PushText(state, names.Substring(category * 2, 2));
            }),

        ["split", """
            ( addr u char xt -- )

            Splits a string into pieces wherever the character is, and runs the word with the execution token xt on each piece.
            The word gets each piece as a string, so it takes ( addr u -- ).

                : .PIECE ( addr u -- )  ." [" TYPE ." ] " ;
                S" red,green,,blue" ',' ' .PIECE SPLIT  \ [red] [green] [] [blue]

            The pieces don't include the character.
            Two of them in a row leave an empty piece in between, so there's always one more piece than there are characters that split them.

            The word can also use what's under the string on the stack, so this counts the words in a sentence:

                : COUNT-PIECE ( n1 addr u -- n2 )  2DROP 1+ ;
                0 S" the cat sat" BL ' COUNT-PIECE SPLIT .  \ 3

            SPLIT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SPLIT-MATCHES, TRIM, SEARCH, EACH-LINE
            """,
            Lifetime.View("Each piece", "the string it was given")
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

        ["scan", """
            ( addr1 u1 char -- addr2 u2 )

            Leaves the rest of the string from the first place that the character is, or an empty string at its end if the character isn't in it.

                S" key=value" '=' SCAN TYPE  \ =value
                S" no equals" '=' SCAN NIP .  \ 0

            The string it leaves is part of the same string, so 1 /STRING steps past the character:

                S" key=value" '=' SCAN 1 /STRING TYPE  \ value

            SCANNER makes a scanner that reads text with regular expressions instead.

            SCAN is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SKIP, SEARCH, SPLIT, SCANNER
            """,
            Lifetime.View()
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

        ["skip", """
            ( addr1 u1 char -- addr2 u2 )

            Leaves the rest of the string from the first character that isn't char, so it skips any of them at the start.

                S"    indented" BL SKIP TYPE  \ indented
                S" 007" '0' SKIP TYPE  \ 7

            It leaves an empty string at the end if every character in the string is char.
            The string it leaves is part of the same string.

            SKIP is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SCAN, TRIM, SPACE?
            """,
            Lifetime.View()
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

        ["format", """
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
            - %r for a number from the float stack, with as many digits as it takes to read back the same number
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
            %r ignores PRECISION and can't have a precision, and it writes very large and very small numbers in scientific notation, as Python's repr does:

                0.1E 0.2E F+ FDUP S" %g %r" FORMAT TYPE  \ 0.3 0.30000000000000004
                1E-5 1E20 S" %r %r" FORMAT TYPE  \ 1E-05 1E+20

            NaN and the infinities are NaN, Infinity and -Infinity with %r.
            It throws exception -24 if a % in the string isn't followed by one of those letters.

            To keep it for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            FORMAT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: N>S, TABULATE, TYPE, F., PRECISION
            """,
            Lifetime.ShortLived()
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

                    return index < format.Length && format[index] is 'd' or 'x' or 'X' or 'b' or 'o' or 'c' or 's' or 'q' or 'f' or 'e' or 'g' or '%' || index < format.Length && format[index] == 'r' && precision < 0;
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
                        return Errors.Argument("Requires d, x, X, b, o, c, s, q, f, e, g, r or % after each %, with any flags, width and precision between.");
                    }

                    switch (format[index]) {
                        case 's' or 'q':
                            cellCount += 2;
                            break;

                        case 'f' or 'e' or 'g' or 'r':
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

                        case 'f' or 'e' or 'g' or 'r':
                            var number = floats[real++];

                            if (verb == 'r') {
                                body = number.ToString(CultureInfo.InvariantCulture);
                                zero &= double.IsFinite(number);
                            }
                            else if (!double.IsFinite(number)) {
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

        ["tabulate", """
            ( addr1 u1 -- addr2 u2 )

            Lines up text in columns, and leaves the result.
            A tab separates each cell in a line from the next, and each column is as wide as its widest cell, with two spaces between columns.

                S\" Name\tBorn\nAda Lovelace\t1815\nAlan Turing\t1912" TABULATE TYPE
                \ Name          Born
                \ Ada Lovelace  1815
                \ Alan Turing   1912

            A column lines up on the right when every cell below its first line is a number, such as 42, -3.5 or 12%, so a heading sits over its numbers.
            Spaces at either end of a cell don't count, so cells can come from ., which prints a space after each number.
            With >STRING-EXECUTE, it lines up anything that a word prints:

                : PLANET ( addr u n -- )  >R TYPE 9 EMIT R> . CR ;
                : PLANETS ( -- )  ." Planet" 9 EMIT ." Moons" CR  S" Earth" 1 PLANET  S" Jupiter" 95 PLANET ;
                ' PLANETS >STRING-EXECUTE  2DUP TABULATE TYPE  DROP FREE THROW
                \ Planet   Moons
                \ Earth        1
                \ Jupiter     95

            A line without a tab stays as it is and ends the table, so the lines after it can be a table of their own, with its own widths.
            Widths count columns on the screen, as X-WIDTH does, so text with wide characters still lines up.
            It works like Go's text/tabwriter.


            TABULATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: >STRING-EXECUTE, FORMAT, X-WIDTH
            """,
            Lifetime.ShortLived()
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

                return PushText(state, string.Join('\n', lines));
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

            $! is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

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

            $@ is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $+!, $FREE
            """,
            Lifetime.Owner("The string", "the variable's", "the next $!, $+! or $FREE on the same variable")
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

                VARIABLE GUESTS
                S" one" GUESTS $!
                S" , two" GUESTS $+!
                GUESTS $@ TYPE  \ one, two

            If the variable holds 0, as a new VARIABLE does, it works like $!.
            It makes the memory bigger in large steps, so adding to a string many times is still quick.

            $+! is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: $!, $@, $FREE
            """
        ] =
            new(state => StoreString(state, append: true)),

        ["$free", """
            ( $addr -- )

            Gives back the memory of the string kept in the variable at $addr, and sets the variable to 0, which is an empty string.

                VARIABLE NAME
                S" Ada" NAME $!
                NAME $FREE
                NAME $@ NIP .  \ 0

            It does nothing if the variable already holds 0.

            $FREE is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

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

    private static Word Mapping(Func<long, Span<long>, int> map) => new(state => {
        if (state.Stack.Count < 2) {
            return Errors.Underflow(2);
        }

        if (!TryPopRegion(state, out var address, out var length)) {
            return Errors.Range();
        }

        var text = state.Memory.Span(address, length);
        var mapped = new long[length];
        var count = 0;
        Span<long> buffer = stackalloc long[3];

        foreach (var code in text) {
            var used = map(code, buffer);

            if (count + used > mapped.Length) {
                Array.Resize(ref mapped, Math.Max(mapped.Length * 2, count + used));
            }

            buffer[..used].CopyTo(mapped.AsSpan(count));
            count += used;
        }

        return PushCodes(state, mapped.AsSpan(0, count));
    });

    private static Result Reserve(State state, long variable, ref long buffer, long size, long needed) {
        var memory = state.Memory;

        if (needed > Memory.Limit) {
            return Errors.TooLong(Memory.Limit - 1);
        }

        if (buffer == 0) {
            if (!memory.TryAllocate(Math.Max(needed, 16), out buffer)) {
                return Errors.Unallocated(Math.Max(needed, 16));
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
