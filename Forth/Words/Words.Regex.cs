using System.Text.RegularExpressions;

namespace Forth;

internal static partial class Words {
    private static WordSet RegexWords() => new("Regular expressions") {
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
            It throws exception -268 if the pattern isn't valid, with a message that says what's wrong with it, and -292 if it takes longer to search than REGEX-TIMEOUT allows, 5 seconds at first.

            MATCH? isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: GROUP, EACH-MATCH, REPLACE-ALL, SPLIT-MATCHES, SEARCH, REGEX-TIMEOUT
            """
        ] =
            Regions((state, text, textLength, pattern, patternLength) => {
                var input = ReadText(state, text, textLength).ToString();

                if (FindMatch(state, input, ReadText(state, pattern, patternLength).ToString(), out var match) is Error error) {
                    return error;
                }

                var job = state.Job;
                var memory = state.Memory;
                var copy = job.MatchCopy ?? 0;

                if (match.Success) {
                    if (copy == 0 || !memory.TryGetSize(copy, out var size) || size < textLength) {
                        if (copy != 0) {
                            memory.TryFree(copy);
                        }

                        if (!memory.TryAllocate(Math.Max(textLength, 1), out copy)) {
                            job.MatchCopy = null;
                            return Errors.Thrown(-59);
                        }

                        job.MatchCopy = copy;
                    }

                    memory.Span(text, textLength).CopyTo(memory.Span(copy, textLength));
                }

                job.LastMatch = new Matched(match, copy, input, textLength);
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

            MATCH? keeps a copy of the string it searched, and the strings that GROUP leaves are part of that copy, so changing the string afterwards doesn't change them.
            They last until this task's next MATCH?, SCAN? or EACH-MATCH, so the word can use more than one at a time:

                S" 2026-12-25" S" (\d+)-(\d+)-(\d+)" MATCH? DROP
                3 GROUP 1 GROUP TYPE SPACE TYPE  \ 2026 25

            After SCAN?, they're part of the scanner's own copy of its text instead, so they also end when the scanner is given back.
            To keep one for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            GROUP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MATCH?, EACH-MATCH, SCAN?
            """,
            Lifetime.Owner("The string", "part of the text that the last match searched", "this task's next MATCH?, SCAN? or EACH-MATCH")
        ] =
            Take((state, number) => {
                if (number is >= 0 and <= int.MaxValue && state.Job.LastMatch is { } last && last.Match.Groups[(int)number] is { Success: true } group) {
                    var start = last.Cell(group.Index);

                    state.Stack.Push(last.Address + start, last.Cell(group.Index + group.Length) - start);

                    return Result.Ok;
                }

                if (state.Transient("", out var address, out var length) is Error error) {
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

                var job = state.Job;
                var memory = state.Memory;
                var previous = job.LastMatch;
                var outer = job.MatchCopy;

                if (!memory.TryAllocate(Math.Max(textLength, 1), out var copy)) {
                    return Errors.Thrown(-59);
                }

                memory.Span(text, textLength).CopyTo(memory.Span(copy, textLength));
                job.MatchCopy = null;

                try {
                    for (; match.Success; match = match.NextMatch()) {
                        job.LastMatch = new Matched(match, copy, input, textLength);

                        if (visit.Call(state) is not Ok and var result) {
                            return result;
                        }
                    }
                }
                catch (RegexMatchTimeoutException exception) {
                    return TimedOut(state, exception);
                }
                finally {
                    if (job.MatchCopy is { } inner) {
                        memory.TryFree(inner);
                    }

                    memory.TryFree(copy);
                    job.MatchCopy = outer;
                    job.LastMatch = previous;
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
                catch (RegexMatchTimeoutException exception) {
                    return TimedOut(state, exception);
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

            To keep it for longer, copy it with SAVE-MEM, or keep it in a variable with $!.

            REPLACE-ALL isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MATCH?, GROUP, SUBSTITUTE
            """,
            Lifetime.ShortLived()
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
                catch (RegexMatchTimeoutException exception) {
                    return TimedOut(state, exception);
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

        ["REGEX-TIMEOUT", """
            ( -- n )

            Leaves how many milliseconds a regular expression can spend looking for a match before it throws exception -292.
            It's 5,000 at first, which is 5 seconds, and it's a VALUE, so TO changes it.
            When it's 0, a search can take as long as it needs.

                10 TO REGEX-TIMEOUT
                S" aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa!" S" (a+)+$" ' MATCH? CATCH .  2DROP 2DROP  \ -292
                5000 TO REGEX-TIMEOUT

            Some patterns, such as (a+)+$, try twice as many ways to match for each character of text that almost matches, and text from outside the program can be made to do that.
            The limit makes such a search stop with an error rather than leave the program stuck.
            The time counts for each search: once for MATCH?, SCAN? and the whole of REPLACE-ALL, and once for each match that EACH-MATCH and SPLIT-MATCHES find.
            Inside TIMEOUT-EXECUTE, whichever limit ends sooner stops the search.
            Ctrl+C doesn't stop a search partway, so the limit is also what keeps Ctrl+C from waiting for one for ever.

            REGEX-TIMEOUT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MATCH?, TIMEOUT-EXECUTE, HTTP-TIMEOUT, CATCH
            """
        ] =
            new Value(State.RegexTimeout),
    };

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
        var limit = state.Memory[State.RegexTimeout];
        var left = state.Scheduler.TimeLeft();

        pattern.Limit = limit > 0 && (left is null || limit < left.Value.TotalMilliseconds)
            ? TimeSpan.FromMilliseconds(Math.Min(limit, int.MaxValue - 1))
            : left ?? Regex.InfiniteMatchTimeout;

        return pattern;
    }

    private static Error TimedOut(State state, RegexMatchTimeoutException exception) =>
        Scheduler.Expired(state.Job) || state.Job.Deadline != long.MaxValue && exception.MatchTimeout != TimeSpan.FromMilliseconds(Math.Min(state.Memory[State.RegexTimeout], int.MaxValue - 1))
            ? state.Scheduler.TimeLimit()
            : new Error(Errors.TimeLimit, $"Timed out after {exception.MatchTimeout.TotalMilliseconds} ms of matching, which REGEX-TIMEOUT sets.");

    private static Result FindMatch(State state, string input, string pattern, out Match match) {
        match = Match.Empty;

        try {
            match = Compile(state, pattern).Match(input);
            return Result.Ok;
        }
        catch (RegexMatchTimeoutException exception) {
            return TimedOut(state, exception);
        }
        catch (ArgumentException exception) {
            return new Error(Errors.InvalidPattern, exception.Message);
        }
    }
}
