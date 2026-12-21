using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Forth;

public static partial class Words {
    private static WordSet ToolWords() => new("Tools") {
        // Tools
        ["?", """
            ( addr -- )

            Prints the number that's stored in memory at addr, followed by a space.

                VARIABLE AGE
                30 AGE !
                AGE ?  \ 30

            It throws exception -9 if addr is outside your program's memory.

            See also: @, ., DUMP
            """
        ] =
            Address((state, address) => PrintNumber(state, state.Memory[address], unsigned: false)),

        ["DUMP", """
            ( addr u -- )

            Prints the u cells of memory that start at addr.
            Each line shows an address, and then up to four cells.

                S" Hello" PAD SWAP MOVE
                PAD 5 DUMP
                \ 0: 72 101 108 108
                \ 4: 111

            The numbers are in the current number base.
            It throws exception -9 if any of the cells are outside your program's memory.

            See also: ?, .S, TYPE
            """
        ] =
            Region((state, address, length) => {
                if (!TryGetRadix(state, out var radix)) {
                    return Errors.Radix();
                }

                state.Output.EndLine();

                for (var row = 0; row < length; row += 4) {
                    var line = new StringBuilder($"{Number.Format(address + row, radix)}:");
                    var count = Math.Min(4, length - row);

                    foreach (var value in state.Memory.Span(address + row, count)) {
                        line.Append(' ').Append(Number.Format(value, radix));
                    }

                    state.Output.WriteLine(line.ToString());
                }

                return Result.Ok;
            }),

        ["~~", """
            ( -- )

            Prints where it is in your program and everything on the stack, and then carries on as if it wasn't there.

                : SQUARE ( n -- n*n )  ~~ DUP * ;
                7 SQUARE .
                \ Line 1: <1> 7
                \ 49

            Put it in a definition, or between the lines of a file, to check what's on the stack when your program gets there.
            In a program that's run from a file, it shows the file and the line number, as in game.fth:12.
            Numbers on the floating-point stack come after F:.

            ~~ isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: .S, DBG
            """
        ] =
            Immediate(state => {
                var location = state.Sources.LastOrDefault(source => source is not StringSource) switch {
                    FileSource file => $"{file.Path}:{file.Line}",
                    BlockSource block => $"Block {block.Block}",
                    var source => $"Line {source?.Line}",
                };

                if (state.IsCompiling) {
                    state.Compile(
                        s => {
                            Show(s, location);
                            return Result.Ok;
                        },
                        Effect.None
                    );
                }
                else {
                    Show(state, location);
                }

                static void Show(State state, string location) {
                    state.Output.EndLine();
                    state.Output.WriteLine($"{location}: {Stacks(state)}");
                }
            }),

        ["DBG", """
            ( "name" -- )

            Runs a word one step at a time, so that you can see what each step does to the stack.
            Before each step, it shows what's on the stack and the code that's about to run.

                : SQUARE ( n -- n*n )  DUP * ;
                7 DBG SQUARE
                \ Enter: next, I: into, O: out, C: continue, Q: quit
                \ : SQUARE
                \ <1> 7 | DUP * ;
                \ <2> 7 7 | * ;
                \ <1> 49 | ;

            At each step, press one of these keys:

            - Enter or space runs the next step.
            - I goes into the next word, if it's one that you defined, and steps through that too.
            - O finishes the word that you're in, and stops again after it.
            - C finishes everything without stopping.
            - Q stops right away, and leaves the stack as it is.

            When there's nothing left to read, such as when the input comes from a file that has ended, it goes through every step without waiting.
            It throws exception -32 if the word wasn't defined with :, because then it doesn't have any steps.

            DBG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ~~, .S, SEE
            """
        ] =
            new(state => Find(state, word => {
                if (word.Body is null) {
                    return new Error(Errors.InvalidName, "Requires a word defined with :.");
                }

                var pause = 0;

                Show("Enter: next, I: into, O: out, C: continue, Q: quit");

                var result = Step(word, 0);
                return result is Error error ? error.Within(word) : result;

                Result Step(Word word, int level) {
                    var body = word.Body!;
                    var code = body.Code;
                    var indent = new string(' ', level * 2);
                    var loops = state.Loops.Count;
                    var frame = state.LocalBase;
                    var top = state.LocalTop;

                    if (level <= pause && word.Name.Length > 0) {
                        Show($"{indent}: {word.Name}");
                    }

                    state.LocalBase = top;

                    var result = Walk();

                    state.LocalBase = frame;
                    state.LocalTop = top;

                    if (result is Ok) {
                        state.Loops.Count = loops;
                    }

                    return result;

                    Result Walk() {
                        for (var ip = 0; (uint)ip < (uint)code.Length;) {
                            var next = code[ip];
                            var into = false;

                            if (level <= pause) {
                                Show($"{indent}{Stacks(state)} | {Rest(body.Positions[ip], next.Name)}");

                                switch (Choose()) {
                                    case 'I':
                                        into = next.Body is not null;
                                        pause = into ? level + 1 : level;
                                        break;
                                    case 'O':
                                        pause = level - 1;
                                        break;
                                    case 'C':
                                        pause = -1;
                                        break;
                                    case 'Q':
                                        return new Error(Errors.Quit, "");
                                    default:
                                        pause = level;
                                        break;
                                }
                            }

                            var at = ip++;
                            var result = next is Branch branch ? Follow(branch, state, ref ip)
                                : into ? Step(next, level + 1)
                                : next.Action(state);

                            if (result is not Ok) {
                                return result is Error error ? error.Within(body.Code, at).In(body) : result;
                            }
                        }

                        if (level <= pause) {
                            Show($"{indent}{Stacks(state)} | {Rest(body.End, ";")}");
                        }

                        return Result.Ok;
                    }

                    string Rest(int position, string name) {
                        var text = body.Owner.Source ?? "";
                        if (position < 0 || position >= text.Length) {
                            return name.Length > 0 ? name : "...";
                        }

                        var end = text.IndexOf('\n', position);
                        return text[position..(end < 0 ? text.Length : end)].TrimEnd();
                    }
                }

                void Show(string line) {
                    state.Output.EndLine();
                    state.Output.WriteLine(line);
                }

                char Choose() {
                    while (true) {
                        if (state.Input.ReadKey() is not int key) {
                            return ' ';
                        }

                        var choice = char.ToUpperInvariant((char)key);
                        if (choice is '\r' or '\n' or ' ' or 'I' or 'O' or 'C' or 'Q') {
                            return choice;
                        }
                    }
                }
            })),

        ["HELP", """
            ( "name" -- )

            Explains a word.
            HELP DUP explains DUP, for example.

            The first line of the explanation shows what the word does to the stack.
            On the left of the dashes are the items it takes, and on the right are the items it leaves.
            The top of the stack is the last item on each side, so ( x1 x2 -- x2 x1 ) swaps the top two items.
            An item in quotes, like "name" above, isn't on the stack: it's text that you type after the word.
            Items after F: are on the floating-point stack, items after B: are on the big-integer stack, and items after R: are on the return stack.

            Each item is named for the kind of item it is, with a digit after it when there's more than one of that kind:

            - x is any item, and xd is any two.
            - n is a number, and u and +n are numbers that are never negative.
            - d and ud are double-cell numbers, which take up two items each.
            - r is a floating-point number, and b is a big integer.
            - char is the code of a character, and xchar is the code of any Unicode character.
            - flag is -1 for true or 0 for false, and true and false are flags that are always one or the other.
            - addr is an address in memory, and a string is an addr with its length u.
            - a-addr is an aligned address, $addr is the address of a string variable, and a is a native address from the C interface.
            - xt is an execution token, which is a number that stands for a word, and nt is a name token.
            - ior is 0 if something worked, or an exception number if it didn't.
            - fileid stands for an open file, and fam says how to open one.
            - The rest stand for what their names say: wid is a word list, dirid is a folder from OPEN-DIR, fs is a file system, and the others are a server, an interface, a value of an implementation, a vector, a table, a channel, a scanner, JSON, XML, a C library or a color.

            Some words leave different items depending on whether they worked, and | separates the choices, as in DIGIT?'s ( char -- u true | false ).
            The items i*x and j*x stand for any number of items, as in EXECUTE's ( i*x xt -- j*x ), since what it does depends on the word it runs.

            In the examples, the text after \ shows what gets printed.

            For a word that you've defined, HELP shows the definition, and what the stack-effect checker found when it compared the stack comment with the code:

                : SQUARE ( n -- n*n )  DUP * ;
                HELP SQUARE
                \ : SQUARE ( n -- n*n )  DUP * ;
                \ Its stack comment agrees with its code.

            The checker only counts the items that a word takes and leaves, so agreeing doesn't prove that the word is right.
            When it can't count them, as for a word that uses EXECUTE, HELP says the stack comment couldn't be checked.

            You can also get help from the command line, as in ians-forth --help dup.
            Put quotes around names that contain characters like > and *, which mean something else there.

            Both explain the words in the word lists that come with Ian's Forth, such as JSON, even when those lists aren't in the search order.

            HELP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SEE, WORDS
            """
        ] =
            new(state => Find(
                state,
                word => {
                    var output = state.Output;
                    var paint = Highlighter.Painter(state);
                    var described = word.Description.Contains('\n');
                    var first = true;

                    output.EndLine();
                    output.WriteWrapped(word.Help, !output.IsStyled ? null : line => {
                        var heading = first;
                        first = false;

                        if (!described) {
                            return word.Source is null || word.Verdict is { } verdict && verdict.Sentence.Contains(line) ? line : paint(line);
                        }

                        return heading ? Theme.Paint(line, Role.Heading)
                            : line.StartsWith("    ") ? paint(line)
                            : line.StartsWith("See also:") ? $"{Theme.Paint("See also:", Role.Faint)}{line[9..]}"
                            : line;
                    });

                    return Result.Ok;
                },
                builtIn: true
            )),

        ["\\G", """
            ( "ccc<eol>" -- )

            A comment whose text becomes part of the last definition's help, which HELP then shows as it does a built-in word's, with the stack comment from the definition:

                : SQUARE ( n -- n*n )  DUP * ;
                \G Multiplies n by itself.
                \G It's the same as DUP *.
                HELP SQUARE  \ SQUARE ( n -- n*n )
                \ Multiplies n by itself.
                \ It's the same as DUP *.
                \ Its stack comment agrees with its code.

            Use it after each word a package makes public, with one sentence a line, examples indented four spaces, and a line that starts with See also: for related words, so its words read like the built-in ones.
            Without it, HELP shows the definition.

            \G is in Gforth, but isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HELP, \
            """
        ] =
            new(state => {
                var text = state.Tokens.ReadUntil('\n', out _).ToString();

                if (state.Compiler.Latest is not { } word) {
                    return Result.Ok;
                }

                if (!word.Documented) {
                    var effect = word.Description.Length > 0
                        ? word.Description.Split('\n', 2)[0]
                        : word.Source is { } source && source.IndexOf("( ", StringComparison.Ordinal) is var start and >= 0 && source.IndexOf(')', start) is var end and > 0
                            ? source[start..(end + 1)]
                            : "";

                    word.Documented = true;
                    word.Description = $"{effect}\n";
                }

                word.Description += $"\n{text}";
                return Result.Ok;
            }, Immediate: true),

        ["SEE", """
            ( "name" -- )

            Shows how a word was defined.

                : SQUARE ( n -- n*n )  DUP * ;
                SEE SQUARE  \ : SQUARE ( n -- n*n )  DUP * ;

            Built-in words don't have a definition to show, so use HELP to find out about them.

            See also: HELP, WORDS, LOCATE
            """
        ] =
            new(state => Find(state, word => {
                var paint = Highlighter.Painter(state);

                state.Output.EndLine();

                foreach (var line in word.Source?.Split('\n') ?? [$"{word.Name} is built in."]) {
                    state.Output.WriteLine(word.Source is null ? line : paint(line));
                }

                return Result.Ok;
            })),

        ["LOCATE", """
            ( "name" -- )

            Shows where a word was defined, and its definition.

                : SQUARE ( n -- n*n )  DUP * ;
                LOCATE SQUARE
                \ SQUARE wasn't loaded from a file.
                \ : SQUARE ( n -- n*n )  DUP * ;

            When the word was loaded from a file, the first line is the file and the line number instead, as in game.fth:12.
            Then come the lines of the file that hold the definition, as they are now, which is where EDIT would take you.
            A word from a package was loaded from the package's file, under packages.

            A built-in word doesn't have a definition to show, so LOCATE names its word set and its page in the reference instead:

                LOCATE DUP
                \ DUP is built in, in the Stack word set.
                \ https://ian.wold.guru/Forth/reference-stack.html#DUP

            LOCATE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: EDIT, WHERE, SEE, HELP
            """
        ] =
            new(state => Find(state, word => {
                var output = state.Output;
                var paint = Highlighter.Painter(state);

                output.EndLine();

                if (word.File is { } file) {
                    var count = word.Source?.Count(c => c == '\n') + 1 ?? 1;
                    string[] lines;

                    try {
                        lines = [.. File.ReadLines(file).Skip(word.Line - 1).Take(count)];
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                        lines = [];
                    }

                    output.WriteLine($"{Shown(file)}:{word.Line}");

                    foreach (var line in lines.Length == count ? lines : word.Source?.Split('\n') ?? []) {
                        output.WriteLine(paint(line));
                    }
                }
                else if (TryGetBuiltIn(word.Name, out var builtIn, out var list) && ReferenceEquals(builtIn, word)) {
                    if (Reference(word.Name, list) is var (heading, page)) {
                        output.WriteLine($"{word.Name} is built in, in the {heading} word set.");
                        output.WriteLine(page);
                    }
                    else {
                        output.WriteLine($"{word.Name} is built in.");
                    }
                }
                else {
                    output.WriteLine($"{word.Name} wasn't loaded from a file.");

                    foreach (var line in word.Source?.Split('\n') ?? []) {
                        output.WriteLine(paint(line));
                    }
                }

                return Result.Ok;
            })),

        ["EDIT", """
            ( "name" -- )

            Opens the file that a word was loaded from in a text editor, at the line where the word is defined.

            The editor is the one that the VISUAL environment variable names, or else the one that EDITOR names, or else vi.
            On Windows, it's Notepad when neither is set.
            For a word on line 12 of game.fth, it runs vi +12 game.fth, which vi, Vim, nano and Emacs all understand.
            Visual Studio Code gets code -g game.fth:12 instead.

            Changes that you make don't reach Ian's Forth until you load the file again with INCLUDE.
            It throws exception -32 if the word wasn't loaded from a file, and -38 if the file isn't there anymore.

            EDIT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOCATE, WHERE, INCLUDE
            """
        ] =
            new(state => Find(state, word => {
                static string Quote(string text) =>
                    OperatingSystem.IsWindows() ? $"\"{text}\"" : $"'{text.Replace("'", "'\\''")}'";

                if (word.File is not { } file) {
                    return new Error(Errors.InvalidName, "Requires a word that was loaded from a file.");
                }

                if (!File.Exists(file)) {
                    return new Error(Errors.MissingFile, $"File not found: {file}");
                }

                var editor = Environment.GetEnvironmentVariable("VISUAL") is { Length: > 0 } visual
                    ? visual
                    : Environment.GetEnvironmentVariable("EDITOR") is { Length: > 0 } chosen
                        ? chosen
                        : OperatingSystem.IsWindows()
                            ? "notepad"
                            : "vi";

                var command = Path.GetFileNameWithoutExtension(editor.Split(' ')[0]).ToLowerInvariant() switch {
                    "code" or "code-insiders" or "codium" => $"{editor} -g {Quote($"{file}:{word.Line}")}",
                    "notepad" => $"{editor} {Quote(file)}",
                    _ => $"{editor} +{word.Line} {Quote(file)}",
                };

                if (Launch(state, Shell(command), editor, out var process) is Error error) {
                    return error;
                }

                using (process) {
                    process.WaitForExit();
                    state.Job.CommandStatus = process.ExitCode;
                }

                return state.Interrupted ? Interrupt(state) : Result.Ok;
            })),

        ["WHERE", """
            ( "name" -- )

            Shows each line of your definitions that uses a word.

                : SQUARE ( n -- n*n )  DUP * ;
                : CUBE ( n -- n*n*n )  DUP SQUARE * ;
                : FOURTH ( n -- n*n*n*n )  SQUARE SQUARE ;
                WHERE SQUARE
                \ : CUBE ( n -- n*n*n )  DUP SQUARE * ;
                \ : FOURTH ( n -- n*n*n*n )  SQUARE SQUARE ;

            For a definition that was loaded from a file, the line starts with the file and the line number, as in game.fth:14.
            It finds the places where a definition runs the word, including in quotations, and where ['], POSTPONE, TO, IS or ACTION-OF name it.
            It doesn't look at what you typed outside of definitions.

            WHERE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LOCATE, EDIT, SEE
            """
        ] =
            new(state => Find(state, target => {
                var bodies = new HashSet<Body>(ReferenceEqualityComparer.Instance);
                var uses = new Dictionary<Word, bool[]>(ReferenceEqualityComparer.Instance);

                foreach (var word in state.Definitions()) {
                    var body = word.Body!;
                    if (!bodies.Add(body)) {
                        continue;
                    }

                    var text = body.Owner.Source ?? "";

                    for (var i = 0; i < body.Code.Length; i++) {
                        if (ReferenceEquals(body.Code[i], target) || body.Code[i] is Reference reference && ReferenceEquals(reference.Target, target)) {
                            if (!uses.TryGetValue(body.Owner, out var lines)) {
                                uses[body.Owner] = lines = new bool[text.Count('\n') + 1];
                            }

                            lines[text.AsSpan(0, Math.Clamp(body.Positions[i], 0, text.Length)).Count('\n')] = true;
                        }
                    }
                }

                state.Output.EndLine();

                if (uses.Count == 0) {
                    state.Output.WriteLine($"No definition uses {target.Name}.");
                }

                var placed = Comparer<Word>.Create((a, b) =>
                    a.File is null || b.File is null ? (a.File is null).CompareTo(b.File is null)
                    : string.CompareOrdinal(a.File, b.File) is not 0 and var order ? order
                    : a.Line.CompareTo(b.Line));

                foreach (var owner in uses.Keys.Order(placed)) {
                    var lines = (owner.Source ?? "").Split('\n');

                    for (var line = 0; line < lines.Length; line++) {
                        if (uses[owner][line]) {
                            state.Output.WriteLine(owner.File is { } file ? $"{Shown(file)}:{owner.Line + line}: {lines[line].Trim()}" : lines[line].Trim());
                        }
                    }
                }

                return Result.Ok;
            })),

        ["BENCH", """
            ( n xt -- )

            Runs a word n times, and then prints how long it took on average, and how long the fastest run took.

                : SQUARE ( n -- n*n )  DUP * ;
                : SQUARES ( -- )  1000 0 DO I SQUARE DROP LOOP ;
                : SPEED ( -- )  100 ['] SQUARES BENCH ;

            SPEED prints something like this:

                \ Average 35.4 µs, fastest 34.6 µs

            The times are in nanoseconds (ns), microseconds (µs), milliseconds (ms) or seconds (s), whichever suits them.
            The fastest run is often the best guide, because the others can include time when the computer was busy with something else.
            Each run starts with what the last one left on the stack, so the word should leave the stack as it found it.

            It throws exception -24 if n is less than 1, and passes on any exception that the word throws.

            BENCH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROFILE, COUNTER, TIMER
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var token = state.Stack.Pop();
                var count = state.Stack.Pop();

                if (!state.TryGetWord(token, out var word)) {
                    return Errors.Token();
                }

                if (count < 1) {
                    return Errors.Argument("Requires a count of at least 1.");
                }

                var total = 0L;
                var fastest = long.MaxValue;

                for (var run = 0L; run < count; run++) {
                    var start = Stopwatch.GetTimestamp();

                    if (word.Call(state) is not Ok and var result) {
                        return result;
                    }

                    var elapsed = Stopwatch.GetTimestamp() - start;
                    total += elapsed;
                    fastest = Math.Min(fastest, elapsed);

                    if (state.Interrupted && Interrupt(state) is not Ok and var interrupted) {
                        return interrupted;
                    }
                }

                state.Output.EndLine();
                state.Output.WriteLine($"Average {Duration((double)total / count / Stopwatch.Frequency)}, fastest {Duration((double)fastest / Stopwatch.Frequency)}");

                return Result.Ok;
            }),

        ["PROFILE", """
            ( i*x xt -- j*x )

            Runs a word, and then shows how many times each word that you defined was used while it ran, and how long it took.

                : SQUARE ( n -- n*n )  DUP * ;
                : SQUARES ( -- )  1000 0 DO I SQUARE DROP LOOP ;
                : CHECK ( -- )  ['] SQUARES PROFILE ;

            CHECK prints a table like this one, with the slowest word first:

                \ Calls     Time  Word
                \     1   131 µs  SQUARES
                \  1000  65.7 µs  SQUARE

            Each time is how long the word took from start to finish, counting the words that it used, so the word that PROFILE runs comes first.
            Built-in words aren't listed, but their time counts toward the words that used them.
            When a word uses itself, such as with RECURSE, every use counts as a call, but only the outermost use counts toward its time.
            Words made with :NONAME are listed as :NONAME, and quotations as [: in the word that they're in.

            The table is printed even when the word throws an exception, which PROFILE then passes on.
            Counting takes time too, so a word that uses many short words looks slower than it is.
            Use PROFILE to find which words take the most time, and BENCH to time one of them.

            PROFILE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BENCH, DBG, WHERE
            """
        ] =
            Resolving((state, word) => {
                var words = state.Definitions().ToArray();
                var actions = new Instruction[words.Length];
                var calls = new long[words.Length];
                var ticks = new long[words.Length];
                var depths = new int[words.Length];

                for (var i = 0; i < words.Length; i++) {
                    var index = i;
                    var action = actions[i] = words[i].Action;

                    words[i].Action = s => {
                        calls[index]++;

                        if (depths[index]++ > 0) {
                            var inner = action(s);
                            depths[index]--;

                            return inner;
                        }

                        var start = Stopwatch.GetTimestamp();
                        var result = action(s);
                        ticks[index] += Stopwatch.GetTimestamp() - start;
                        depths[index]--;

                        return result;
                    };
                }

                Result outcome;

                try {
                    outcome = word.Call(state);
                }
                finally {
                    for (var i = 0; i < words.Length; i++) {
                        words[i].Action = actions[i];
                    }
                }

                List<int> rows = [];
                var width = "Calls".Length;

                for (var i = 0; i < words.Length; i++) {
                    if (calls[i] > 0) {
                        rows.Add(i);
                        width = Math.Max(width, calls[i].ToString(CultureInfo.InvariantCulture).Length);
                    }
                }

                rows.Sort((a, b) => ticks[a] != ticks[b] ? ticks[b].CompareTo(ticks[a]) : calls[b].CompareTo(calls[a]));

                if (rows.Count > 0) {
                    state.Output.EndLine();
                    state.Output.WriteLine($"{"Calls".PadLeft(width)}  {"Time",7}  Word");
                }

                foreach (var row in rows) {
                    state.Output.WriteLine($"{calls[row].ToString(CultureInfo.InvariantCulture).PadLeft(width)}  {Duration((double)ticks[row] / Stopwatch.Frequency),7}  {words[row].Label}");
                }

                return outcome;
            }),

        ["COVERAGE", """
            ( i*x xt -- j*x )

            Runs a word, and then lists the definitions loaded from files that didn't run while it ran, so you can see what your tests leave out.

                S\" : SQUARE ( n -- n*n )  DUP * ;\n: CUBE ( n -- n*n*n )  DUP SQUARE * ;\n" S" shapes.fth" SPIT-FILE
                S" shapes.fth" INCLUDED
                : TRY ( -- )  T{ 3 SQUARE -> 9 }T ;
                ' TRY COVERAGE
                \ 1 of 2 definitions ran. This one didn't:
                \ shapes.fth:2: CUBE

            When the word loads a file of tests, the definitions in that file aren't listed, because they're the tests themselves, and neither are the definitions from packages.
            A quotation that didn't run is listed as [: in the word that it's in.
            A definition counts as run even when some of its branches never did.
            ians-forth --test --cover does the same for the files of tests that it runs.

            The list is printed even when the word throws an exception, which COVERAGE then passes on.

            COVERAGE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PROFILE, T{
            """
        ] =
            Resolving((state, word) => {
                var previous = state.Testing.Coverage;
                var coverage = state.Testing.Coverage = new Coverage(state);
                Result outcome;

                try {
                    outcome = word.Call(state);
                }
                finally {
                    coverage.Stop();
                    state.Testing.Coverage = previous;
                }

                state.Output.EndLine();

                foreach (var line in Coverage.Describe(coverage.Results(state))) {
                    state.Output.WriteLine(line);
                }

                return outcome;
            }),

        ["WARNINGS", """
            ( -- addr )

            Leaves the address of a cell that says which warnings to give.
            Warnings are on to begin with, 0 WARNINGS ! turns them off, and -1 WARNINGS ! turns them back on.

            A warning never stops a program.
            At the prompt, warnings come after the ok.
            In a file, a warning starts with the file, the line and the column, and ends with the kind of warning in brackets, such as [stack-comment], so that an editor or CI can show it in the right place.

            At the end of each definition, Ian's Forth checks that its code does what its stack comment says, and gives a stack-comment warning if it doesn't:

                : SQUARE ( n -- n*n )  DUP DUP * ;
                \ Warning: SQUARE says ( n -- n*n ) but leaves 2 items.

            The check counts items, without looking at what kind they are.
            It finds out what a built-in word does from the first line of its help, and what your words do from their stack comments.
            A stack comment is any comment with -- in it that comes before the definition's code.
            A definition without one is taken to do what its code does, so the words that use it are checked too.
            Items named d, ud or xd, such as d1, count as two, like the double-cell numbers in HELP's list.
            Items after F: count on the floating-point stack, and a comment without F: can also list them with the other items, as Gforth's comments do.
            Items after B: or R: are on other stacks, which aren't counted.

            A definition isn't checked when what it does depends on what's on the stack, as with EXECUTE and PICK, or when its IF and ELSE, its loops or its EXITs leave different numbers of items.
            A word that leaves different items depending on whether it worked, such as ?DUP or DIGIT?, is checked when an IF, WHILE or UNTIL tests what it left straight away:

                : SKIP-DIGITS ( addr -- )  BEGIN DUP C@ DIGIT? WHILE DROP 1+ REPEAT ;
                \ Warning: SKIP-DIGITS says ( addr -- ) but leaves 1 item.

            To leave out a definition that you know doesn't match its comment, turn warnings off while you define it:

                0 WARNINGS !
                : SQUARE ( n -- n*n )  DUP DUP * ;
                -1 WARNINGS !

            A definition that replaces a built-in word gives a redefined warning, since it changes what the word does in all the code that comes after it:

                : WORDS ( -- )  ." Nothing to list" ;
                \ Warning: WORDS replaces a built-in word.

            With WARNINGS set to -2, or any number below that, a definition that replaces one of your own words gives a redefined warning too:

                -2 WARNINGS !
                : GREET ( -- )  ." Hello" ;
                : GREET ( -- )  ." Hi" ;
                \ Warning: GREET replaces an earlier definition.

            Only a word in the word list that new definitions go into counts, so a word in a word list of your own can have the name of a built-in word without a warning.
            When REQUIRE adds a package's words to the search order, a word that hides another word of the same name, or is hidden by one, gives a hidden-word warning.

            Gforth's WARNINGS has levels too, where -2 adds warnings for beginners, -3 adds pedantic warnings, and -4 makes warnings into errors.
            Here, -2 and below add the redefined warning for your own words, and any other number but 0 gives the usual warnings.
            WARNINGS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: (, :, HELP, REQUIRE
            """
        ] =
            Constant(State.Warnings),

        ["WORDS", """
            ( -- )

            Prints the names of all the words that you can use, in alphabetical order.

            If you've added other word lists to the search order, it only prints the words in the first one.

            See also: HELP, SEE, ORDER
            """
        ] =
            new(state => {
                if (state.Order is [var first, ..]) {
                    state.Output.EndLine();
                    state.Output.WriteWrapped(string.Join(" ", state.Contents(first).Select(word => word.Name).Order(StringComparer.OrdinalIgnoreCase)));
                }

                return Result.Ok;
            }),
    };

    internal static string Shown(string path) =>
        Path.GetRelativePath(Environment.CurrentDirectory, path) is var relative && !relative.StartsWith("..") && !Path.IsPathRooted(relative) ? relative : path;

    private static string Duration(double seconds) {
        var rounded = seconds > 0 ? Math.Round(seconds, Math.Clamp(2 - (int)Math.Floor(Math.Log10(seconds)), 0, 15)) : 0;
        var (value, unit) = rounded switch {
            < 1e-6 => (rounded * 1e9, "ns"),
            < 1e-3 => (rounded * 1e6, "µs"),
            < 1 => (rounded * 1e3, "ms"),
            _ => (rounded, "s"),
        };

        return $"{value.ToString(value < 10 ? "0.00" : value < 100 ? "0.0" : "0", CultureInfo.InvariantCulture)} {unit}";
    }

    private static string Stacks(State state) {
        var radix = TryGetRadix(state, out var valid) ? valid : 10;
        List<string> items = [$"<{state.Stack.Count}>", .. state.Stack.Reverse().Select(value => Number.Format(value, radix))];

        if (state.Floats.Count > 0) {
            items.Add($"F: <{state.Floats.Count}>");
            items.AddRange(state.Floats.Reverse().Select(value => Number.FormatFixed(value, state.Precision)));
        }

        return string.Join(' ', items);
    }
}
