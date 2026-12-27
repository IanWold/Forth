using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet TemplateWords() => new("Templates") {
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

            The text outside the blocks prints as it is, except that a line with nothing on it but blocks, and white space before or after them, doesn't print that white space or its line break.
            That way a block that only starts or ends a loop can have a line of its own without leaving a blank line, as TEMPLATE-FILE shows.
            White space between two blocks is part of the text, so a line with a space or a tab between two of its blocks prints as it is, as a row of a table should:

                S\" {{ 4 1 DO }}\n{{ I N>S TYPE }} {{ I DUP * N>S TYPE }}\n{{ LOOP }}" TEMPLATE  EXECUTE
                \ 1 1
                \ 2 4
                \ 3 9

            A block ends at the first }} after its {{, so its code can't hold }}, and there's no way to escape {{ in the text, so print it from a block with S" {{" TYPE.

            EXECUTE runs the template, OUTFILE-EXECUTE writes what it prints to a file, and >STRING-EXECUTE makes a string of it.
            If HTML-ESCAPE is TRUE, the template escapes what its code prints, to suit a web page.

            A template is a program, since its blocks can run any word, so make one only from text you'd INCLUDE, never from what someone else sends, such as a form on a web page or a file from a download.
            To put text from outside into a page, give it to the template's word on the stack and TYPE it from a block, as AGE does above, with HTML-ESCAPE on for a web page.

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
            The file is a program, as TEMPLATE explains, so read only a template file you'd INCLUDE.

            An error in the code says the file's name and the line, as it would for INCLUDE.
            It throws exception -38 if the file isn't there, -37 if it can't be read, and -22 for the same mistakes as TEMPLATE.

            Under FILE-SYSTEM-EXECUTE, it reads the file from that file system instead of the disk.

            TEMPLATE-FILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: TEMPLATE, HTML-ESCAPE, SLURP-FILE
            """
        ] =
            Text((state, name) => {
                var text = new StringBuilder();

                var read = Reading(state, name, file => {
                    for (var code = file.Read(); code >= 0; code = file.Read()) {
                        if (code != 0xFEFF || text.Length > 0) {
                            text.Append(IsCharacter(code) ? new Rune((int)code) : Rune.ReplacementChar);
                        }
                    }

                    return Result.Ok;
                });

                return read is Ok ? Template(state, text.ToString(), name) : read;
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
                RawType(state, text);
                return Result.Ok;
            }),
    };

    private static Result Template(State state, string text, string? path) {
        if (state.Compiler.IsDefining) {
            return new Error(Errors.CompilerNesting, "Cannot be used inside a definition.");
        }

        var escaping = state.Memory[State.HtmlEscape] != 0;

        Begin(state, "");

        var word = state.Compiler.Definition!.Word;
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
            var line = error.Opened?.Line ?? source.Line;

            result = line == 0
                ? error.Flatten($"{path}: ") with { Located = true }
                : path is null
                    ? error.Flatten($"Line {line} of the template: ") with { Opened = null }
                    : error.At($"{Words.Shown(path)}:{line}", included: false);
        }

        if (result is Ok && Dictionary[";"].Action(state) is not Ok and var unclosed) {
            result = path is null || unclosed is not Error { Located: false } open ? unclosed : open.Flatten($"{path}: ") with { Located = true };
        }

        if (result is not Ok) {
            state.Compiler.Control.Clear();
            state.Compiler.Definition = null;
            state.IsCompiling = false;

            return result;
        }

        word.Source = text;

        if (path is not null) {
            word.File = WorkingFolder.Current is { } folder ? Path.GetFullPath(path, folder) : path;
            word.Line = 1;
        }

        if (escaping) {
            var run = word.Action;

            word.Action = state => {
                var job = state.Job;

                if (job.Escaper is not null) {
                    return run(state);
                }

                var escaper = new Escaper(state.Output);

                job.Escaper = escaper;

                try {
                    return run(state);
                }
                finally {
                    job.Escaper = null;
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
            var first = Array.IndexOf(printed, false, start, end - start);
            var last = Array.LastIndexOf(printed, false, end - 1, end - start);
            var blank = first >= 0 && Array.IndexOf(printed, true, first, last - first) < 0;

            for (var i = start; blank && i < end; i++) {
                blank = !printed[i] || char.IsWhiteSpace(text[i]);
            }

            if (blank) {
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

            if (!state.IsCompiling || !ReferenceEquals(state.Compiler.Definition?.Owner, word)) {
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
                    RawType(state, piece);
                    return Result.Ok;
                }
                : state => {
                    state.Output.Write(piece);
                    return Result.Ok;
                },
            Effect.None
        );
    }

    private static void RawType(State state, string text) {
        if (state.Job.Escaper is { } escaper) {
            escaper.Raw(text);
        }
        else {
            state.Output.Write(text);
        }
    }
}
