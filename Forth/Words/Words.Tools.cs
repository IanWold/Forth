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
                return result is Error error ? error.Within(word.Name) : result;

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

                            ip++;

                            var result = next is Branch branch ? Follow(branch, state, ref ip)
                                : into ? Step(next, level + 1)
                                : next.Action(state);

                            if (result is not Ok) {
                                return result is Error error ? error.Within(next.Name) : result;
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
            Items after F: are on the floating-point stack, and items after R: are on the return stack.

            The letters show what kind of item each one is:

            - x is any item.
            - n is a number, and u is a number that's never negative.
            - d and ud are double-cell numbers, which take up two items each.
            - r is a floating-point number.
            - char is the code of a character.
            - flag is -1 for true or 0 for false.
            - addr is an address in memory, and a string is an addr with its length u.
            - xt is an execution token, which is a number that stands for a word.
            - ior is 0 if something worked, or an exception number if it didn't.

            In the examples, the text after \ shows what gets printed.

            For a word that you've defined, HELP shows the definition:

                : SQUARE ( n -- n*n )  DUP * ;
                HELP SQUARE  \ : SQUARE ( n -- n*n )  DUP * ;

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
                            return word.Source is null ? line : paint(line);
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

            Built-in words don't have a definition to show, so use HELP to find out about them.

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
                else if (TryGetBuiltIn(word.Name, out var builtIn, out _) && ReferenceEquals(builtIn, word)) {
                    output.WriteLine($"{word.Name} is built in.");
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
                    state.CommandStatus = process.ExitCode;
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
            ( xt -- )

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
            ( xt -- )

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
                var previous = state.Coverage;
                var coverage = state.Coverage = new Coverage(state);
                Result outcome;

                try {
                    outcome = word.Call(state);
                }
                finally {
                    coverage.Stop();
                    state.Coverage = previous;
                }

                state.Output.EndLine();

                foreach (var line in Coverage.Describe(coverage.Results(state))) {
                    state.Output.WriteLine(line);
                }

                return outcome;
            }),

        ["WARNINGS", """
            ( -- addr )

            Leaves the address of a cell that turns warnings on or off.
            Warnings are on to begin with, and 0 WARNINGS ! turns them off.

            At the end of each definition, Ian's Forth checks that its code does what its stack comment says, and warns you if it doesn't:

                : SQUARE ( n -- n*n )  DUP DUP * ;
                \ Warning: SQUARE says ( n -- n*n ) but leaves 2 items.

            The definition still works as written, so a warning never stops a program.
            At the prompt, warnings come after the ok, and in a file they start with the file's name and line number.

            The check counts items, without looking at what kind they are.
            It finds out what a built-in word does from the first line of its help, and what your words do from their stack comments.
            A stack comment is any comment with -- in it that comes before the definition's code.
            A definition without one is taken to do what its code does, so the words that use it are checked too.
            Items named d or ud, such as d1, count as two, like the double-cell numbers in HELP's list.
            Items after F: count on the floating-point stack, and a comment without F: can also list them with the other items, as Gforth's comments do.

            A definition isn't checked when what it does depends on what's on the stack, as with EXECUTE, PICK and ?DUP, or when its IF and ELSE, its loops or its EXITs leave different numbers of items.
            To leave out a definition that you know doesn't match its comment, turn warnings off while you define it:

                0 WARNINGS !
                : SQUARE ( n -- n*n )  DUP DUP * ;
                -1 WARNINGS !

            Gforth's WARNINGS has levels for more or fewer warnings, but here any number other than 0 turns them on.
            WARNINGS isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: (, :, HELP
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

        ["N>R", """
            ( xn ... x1 n -- ) ( R: -- xn ... x1 n )

            Moves the top n items on the stack to the return stack, along with the number n.

                1 2 3 2 N>R .S  \ <1> 1
                NR> .S  \ <4> 1 2 3 2

            Use NR> to bring them back, in the same order.

            See also: NR>, >R, 2>R
            """
        ] =
            Take((state, n) => {
                if (n < 0 || n > state.Stack.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                Span<long> items = n <= 64 ? stackalloc long[(int)n] : new long[n];

                for (var i = 0; i < n; i++) {
                    items[i] = state.Stack.Pop();
                }

                for (var i = (int)n - 1; i >= 0; i--) {
                    state.ReturnStack.Push(items[i]);
                }

                state.ReturnStack.Push(n);
            
                return Result.Ok;
            }),

        ["NR>", """
            ( -- xn ... x1 n ) ( R: xn ... x1 n -- )

            Brings back the items that N>R moved to the return stack, along with how many there were.

                1 2 3 2 N>R .S  \ <1> 1
                NR> .S  \ <4> 1 2 3 2

            It throws exception -6 if the items aren't there.

            See also: N>R, R>, 2R>
            """
        ] =
            new(state => {
                var returns = state.ReturnStack;

                if (returns.Count < 1 || returns.Peek() < 0 || returns.Peek() >= returns.Count) {
                    return Errors.ReturnUnderflow(1);
                }

                var n = returns.Pop();
                Span<long> items = n <= 64 ? stackalloc long[(int)n] : new long[n];

                for (var i = 0; i < n; i++) {
                    items[i] = returns.Pop();
                }

                for (var i = (int)n - 1; i >= 0; i--) {
                    state.Stack.Push(items[i]);
                }

                state.Stack.Push(n);

                return Result.Ok;
            }),

        ["SYNONYM", """
            ( "name1" "name2" -- )

            Makes a new word name1 that does the same thing as the word name2.

                SYNONYM PRINT .
                5 PRINT  \ 5

            See also: :, DEFER
            """
        ] =
            Defining((state, name) => Find(state, word => {
                state.Define(name, word with { Source = $"SYNONYM {name} {word.Name}", Effect = Checker.EffectOf(word) });
                return Result.Ok;
            })),

        ["NAME>STRING", """
            ( nt -- addr u )

            Leaves the name of a word as a string.
            The word is the one with the name token nt, which is a number that TRAVERSE-WORDLIST leaves.

                : .NAME ( nt -- flag )  NAME>STRING TYPE FALSE ;
                ' .NAME FORTH-WORDLIST TRAVERSE-WORDLIST  \ .NAME

            See also: TRAVERSE-WORDLIST, NAME>INTERPRET, NAME>COMPILE
            """
        ] =
            Resolving((state, word) => {
                state.Stack.Push(state.NameAddress(word), word.Name.EnumerateRunes().Count());
                return Result.Ok;
            }),

        ["NAME>INTERPRET", """
            ( nt -- xt )

            Leaves the execution token of a word, for running it.
            The word is the one with the name token nt, which is a number that TRAVERSE-WORDLIST leaves.

                : INVOKE ( nt -- flag )  NAME>INTERPRET EXECUTE FALSE ;
                : HI ( -- )  ." Hello" ;
                ' INVOKE FORTH-WORDLIST TRAVERSE-WORDLIST  \ Hello

            See also: TRAVERSE-WORDLIST, NAME>STRING, NAME>COMPILE, EXECUTE
            """
        ] =
            Resolving((state, word) => {
                state.Stack.Push(state.ExecutionToken(word));
                return Result.Ok;
            }),

        ["NAME>COMPILE", """
            ( nt -- x xt )

            Leaves two items that add a word to the definition that's being written.
            Using EXECUTE on xt adds the word, or runs it if it's immediate.
            The word is the one with the name token nt, which is a number that TRAVERSE-WORDLIST leaves.

                : ADD-WORD ( nt -- )  NAME>COMPILE EXECUTE ;

            See also: TRAVERSE-WORDLIST, NAME>INTERPRET, COMPILE,, IMMEDIATE
            """
        ] =
            Resolving((state, word) => {
                state.Stack.Push(state.ExecutionToken(word), state.ExecutionToken(Dictionary[word.Immediate ? "EXECUTE" : "COMPILE,"]));
                return Result.Ok;
            }),

        ["TRAVERSE-WORDLIST", """
            ( xt wid -- )

            Runs a word once for each of the words in a word list, starting with the newest.

            Each time, the word with the execution token xt gets a name token, which is a number that stands for one of the words in the list.
            It has to leave a flag, which is true to go on to the next word or false to stop.

                WORDLIST CONSTANT SHAPES
                SHAPES SET-CURRENT : CIRCLE ; : SQUARE ; FORTH-WORDLIST SET-CURRENT
                : .NAME ( nt -- flag )  NAME>STRING TYPE SPACE TRUE ;
                ' .NAME SHAPES TRAVERSE-WORDLIST  \ SQUARE CIRCLE

            It includes words that have been replaced by newer ones with the same name.

            See also: NAME>STRING, NAME>INTERPRET, NAME>COMPILE, WORDS, WORDLIST
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var id = stateStack.Pop();
                var token = stateStack.Pop();

                if (!state.TryGetWordList(id, out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                if (!state.TryGetWord(token, out var visit)) {
                    return Errors.Token();
                }

                foreach (var word in state.Contents(list, hidden: true).ToList()) {
                    stateStack.Push(state.ExecutionToken(word));

                    if (visit.Call(state) is not Ok and var result) {
                        return result;
                    }

                    if (stateStack.Count < 1) {
                        return Errors.Underflow(1);
                    }

                    if (stateStack.Pop() == 0) {
                        break;
                    }
                }

                return Result.Ok;
            }),

        ["ENVIRONMENT?", """
            ( addr u -- 0 | ... -1 )

            Looks up a fact about Ian's Forth.
            If it knows about what the string asks for, it leaves the answer and -1.
            If it doesn't, it only leaves 0.

                S" MAX-N" ENVIRONMENT? . .  \ -1 9223372036854775807

            These are the ones that it knows about:

            - /COUNTED-STRING is the longest that a counted string can be.
            - /HOLD is how many characters fit between <# and #>.
            - /PAD is how many cells there are at PAD.
            - ADDRESS-UNIT-BITS is how many bits are stored at each address.
            - FLOORED is true if / rounds down, or false if it rounds toward zero.
            - MAX-CHAR is the largest character code.
            - MAX-N and MAX-U are the largest ordinary number and unsigned number.
            - MAX-D and MAX-UD are the largest double-cell number and unsigned double-cell number.
            - MAX-FLOAT is the largest floating-point number.
            - STACK-CELLS, RETURN-STACK-CELLS and FLOATING-STACK are how many items programs can expect to fit on each stack.
            - #LOCALS is how many local variables a definition can have.
            - WORDLISTS is how many word lists can be in the search order.

            Programs written for older Forths might also ask whether a set of words is available, such as FLOATING or FILE-EXT.

            See also: [DEFINED], UNUSED
            """
        ] =
            Text((state, query) => {
                object[] values = query.ToUpperInvariant() switch {
                    "/COUNTED-STRING" => [255],
                    "/HOLD" => [State.BufferSize],
                    "/PAD" => [State.BufferSize],
                    "ADDRESS-UNIT-BITS" => [64],
                    "FLOORED" => [Flag(false)],
                    "MAX-CHAR" => [0x10FFFF],
                    "MAX-D" => [-1L, long.MaxValue],
                    "MAX-N" => [long.MaxValue],
                    "MAX-U" => [-1L],
                    "MAX-UD" => [-1L, -1L],
                    "RETURN-STACK-CELLS" => [1 << 20],
                    "STACK-CELLS" => [1 << 20],
                    "FLOATING-STACK" => [1 << 20],
                    "MAX-FLOAT" => [double.MaxValue],
                    "#LOCALS" => [1 << 16],
                    "WORDLISTS" => [1 << 16],
                    "BLOCK" or "BLOCK-EXT" or "CORE" or "CORE-EXT" or "DOUBLE" or "DOUBLE-EXT" or "EXCEPTION" or "EXCEPTION-EXT"
                        or "FACILITY" or "FACILITY-EXT" or "FILE" or "FILE-EXT" or "FLOATING" or "FLOATING-EXT" or "LOCALS"
                        or "LOCALS-EXT" or "MEMORY-ALLOC" or "MEMORY-ALLOC-EXT" or "SEARCH-ORDER" or "SEARCH-ORDER-EXT"
                        or "STRING" or "STRING-EXT" or "TOOLS" or "TOOLS-EXT" or "XCHAR" or "XCHAR-EXT" => [Flag(true)],
                    _ => [],
                };

                foreach (var value in values) {
                    if (value is double real) {
                        state.Floats.Push(real);
                    }
                    else {
                        state.Stack.Push(Convert.ToInt64(value));
                    }
                }

                state.Stack.Push(Flag(values.Length > 0));
                return Result.Ok;
            }),

        ["BYE", """
            ( -- )

            Leaves Ian's Forth.

            You can also type exit at the prompt.
            Use (BYE) instead to leave with an exit status that tells whatever started Ian's Forth that something went wrong.

            See also: (BYE), QUIT, ABORT
            """
        ] =
            new(_ => Result.Bye),

        // Search order
        ["FORTH-WORDLIST", """
            ( -- wid )

            Leaves the number of the word list that contains the built-in words.
            Words that you define go there too, unless you choose another word list.

                S" DUP" FORTH-WORDLIST SEARCH-WORDLIST . DROP  \ -1

            See also: WORDLIST, FORTH, SEARCH-WORDLIST, SET-CURRENT
            """
        ] =
            new(state => {
                state.Stack.Push(state.Forth.Id);
                return Result.Ok;
            }),

        ["WORDLIST", """
            ( -- wid )

            Makes a new, empty word list, and leaves a number that stands for it.

            A word list is a group of words.
            Keeping words in their own list means that their names can't clash with others:

                WORDLIST CONSTANT SHAPES
                SHAPES SET-CURRENT
                : SQUARE ( -- )  ." A square" ;
                FORTH-WORDLIST SET-CURRENT
                [DEFINED] SQUARE .  \ 0
                S" SQUARE" SHAPES SEARCH-WORDLIST DROP EXECUTE  \ A square

            To use the words normally, add the list to the search order with SET-ORDER.

            See also: SET-ORDER, SET-CURRENT, SEARCH-WORDLIST, FORTH-WORDLIST
            """
        ] =
            new(state => {
                state.Stack.Push(state.CreateWordList().Id);
                return Result.Ok;
            }),

        ["GET-ORDER", """
            ( -- widn ... wid1 n )

            Leaves the search order, which is the word lists that Ian's Forth looks in to find a word.
            The number n on top is how many there are, and wid1 is the one that it looks in first.

                GET-ORDER .S  \ <2> 1 1

            See also: SET-ORDER, ORDER, GET-CURRENT
            """
        ] =
            new(state => {
                for (var i = state.Order.Count - 1; i >= 0; i--) {
                    state.Stack.Push(state.Order[i].Id);
                }

                state.Stack.Push(state.Order.Count);
                return Result.Ok;
            }),

        ["SET-ORDER", """
            ( widn ... wid1 n -- )

            Sets the search order, which is the word lists that Ian's Forth looks in to find a word.
            The number n on top is how many there are, and wid1 is the one that it looks in first.

            This adds a word list to the start of the search order:

                WORDLIST CONSTANT SHAPES
                GET-ORDER SHAPES SWAP 1+ SET-ORDER
                ORDER
                \ Search order: 2 FORTH
                \ Compilation: FORTH

            If n is -1, it goes back to the usual search order, which is only FORTH-WORDLIST.
            If n is 0, Ian's Forth can't find any words at all, so you'd have to start it again.

            See also: GET-ORDER, ORDER, ALSO, ONLY, SET-CURRENT
            """
        ] =
            Take((state, n) => {
                if (n == -1) {
                    state.SetOrder([state.Forth]);
                    return Result.Ok;
                }

                if (n < 0 || n > state.Stack.Count) {
                    return Errors.Underflow((int)Math.Min(n + 1, int.MaxValue));
                }

                var lists = new List<WordList>();

                for (var i = 0; i < n; i++) {
                    if (!state.TryGetWordList(state.Stack.Pop(), out var list)) {
                        return Errors.Argument("Invalid word list.");
                    }

                    lists.Add(list);
                }

                state.SetOrder(lists);

                return Result.Ok;
            }),

        ["GET-CURRENT", """
            ( -- wid )

            Leaves the word list that new words are added to.

                GET-CURRENT FORTH-WORDLIST = .  \ -1

            See also: SET-CURRENT, DEFINITIONS, GET-ORDER
            """
        ] =
            new(state => {
                state.Stack.Push(state.Current.Id);
                return Result.Ok;
            }),

        ["SET-CURRENT", """
            ( wid -- )

            Sets the word list that new words are added to.

                WORDLIST CONSTANT SHAPES
                SHAPES SET-CURRENT
                : SQUARE ( -- )  ." A square" ;
                FORTH-WORDLIST SET-CURRENT

            It doesn't change where Ian's Forth looks for words, which is what SET-ORDER does.

            See also: GET-CURRENT, DEFINITIONS, SET-ORDER
            """
        ] =
            Take((state, id) => {
                if (!state.TryGetWordList(id, out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                state.Current = list;

                return Result.Ok;
            }),

        ["DEFINITIONS", """
            ( -- )

            Makes new words get added to the first word list in the search order.

                WORDLIST CONSTANT SHAPES
                GET-ORDER SHAPES SWAP 1+ SET-ORDER
                DEFINITIONS
                ORDER
                \ Search order: 2 FORTH
                \ Compilation: 2

            See also: SET-CURRENT, SET-ORDER, ALSO
            """
        ] =
            new(state => {
                if (state.Order is [var first, ..]) {
                    state.Current = first;
                }

                return Result.Ok;
            }),

        ["SEARCH-WORDLIST", """
            ( addr u wid -- xt n | 0 )

            Looks for the word whose name is in the string, in one word list.
            If it's there, it leaves the word's execution token, and n is 1 if the word is immediate or -1 if it isn't.
            If it isn't there, it only leaves 0.

                5 S" DUP" FORTH-WORDLIST SEARCH-WORDLIST DROP EXECUTE .S  \ <2> 5 5

            See also: FIND, WORDLIST, FORTH-WORDLIST
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var id = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetWordList(id, out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                if (state.TryFind(list, ReadText(state, address, length), out var word)) {
                    stateStack.Push(state.ExecutionToken(word), word.Immediate ? 1 : -1);
                }
                else {
                    stateStack.Push(0);
                }

                return Result.Ok;
            }),

        ["FIND-NAME-IN", """
            ( addr u wid -- nt | 0 )

            Looks for the word whose name is in the string, in one word list.
            If it's there, it leaves the word's name token, which is a number that stands for the word.
            If it isn't there, it leaves 0.

                S" DUP" FORTH-WORDLIST FIND-NAME-IN NAME>STRING TYPE  \ DUP
                S" DUP" WORDLIST FIND-NAME-IN .  \ 0

            FIND-NAME-IN is new in the next version of the Forth standard, so older Forths may not have it.

            See also: FIND-NAME, SEARCH-WORDLIST, NAME>STRING, NAME>INTERPRET
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var id = stateStack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (!state.TryGetWordList(id, out var list)) {
                    return Errors.Argument("Invalid word list.");
                }

                stateStack.Push(state.TryFind(list, ReadText(state, address, length), out var word) ? state.ExecutionToken(word) : 0);

                return Result.Ok;
            }),

        ["ALSO", """
            ( -- )

            Adds another copy of the first word list in the search order.

            Use it before a word that replaces the first word list, such as FORTH, so that the old one is kept too.

                ALSO ORDER
                \ Search order: FORTH FORTH
                \ Compilation: FORTH

            It throws exception -50 if the search order is empty.

            See also: PREVIOUS, ONLY, FORTH, SET-ORDER
            """
        ] =
            new(state => {
                if (state.Order is not [var first, ..]) {
                    return new Error(Errors.OrderUnderflow, "The search order is empty.");
                }

                state.SetOrder([first, .. state.Order]);

                return Result.Ok;
            }),

        ["PREVIOUS", """
            ( -- )

            Removes the first word list from the search order.

                ALSO PREVIOUS ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            It throws exception -50 if the search order is empty.

            See also: ALSO, ONLY, SET-ORDER
            """
        ] =
            new(state => {
                if (state.Order.Count == 0) {
                    return new Error(Errors.OrderUnderflow, "The search order is empty.");
                }

                state.SetOrder(state.Order.Skip(1).ToList());

                return Result.Ok;
            }),

        ["ONLY", """
            ( -- )

            Sets the search order to only FORTH-WORDLIST, which is what it is when Ian's Forth starts.

                ALSO ALSO ONLY ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            See also: FORTH, ALSO, SET-ORDER
            """
        ] =
            new(state => {
                state.SetOrder([state.Forth]);
                return Result.Ok;
            }),

        ["FORTH", """
            ( -- )

            Replaces the first word list in the search order with FORTH-WORDLIST.

                WORDLIST CONSTANT SHAPES
                GET-ORDER SHAPES SWAP 1+ SET-ORDER
                FORTH ORDER
                \ Search order: FORTH FORTH
                \ Compilation: FORTH

            See also: ONLY, ALSO, FORTH-WORDLIST
            """
        ] =
            new(state => {
                state.SetOrder([state.Forth, .. state.Order.Skip(1)]);
                return Result.Ok;
            }),

        ["VOCABULARY", """
            ( "name" -- )

            Makes a new word list with a name.
            Using the name replaces the first word list in the search order with the new one, the way FORTH does with FORTH-WORDLIST.

                VOCABULARY SHAPES
                ALSO SHAPES DEFINITIONS
                : SQUARE ( -- )  ." A square" ;
                PREVIOUS DEFINITIONS
                [DEFINED] SQUARE .  \ 0
                ALSO SHAPES SQUARE  \ A square

            ORDER shows the word list by its name:

                ORDER
                \ Search order: SHAPES FORTH
                \ Compilation: FORTH

            Using the name throws exception -50 if the search order is empty.

            VOCABULARY is new in the next version of the Forth standard, so older Forths may not have it.

            See also: ALSO, PREVIOUS, DEFINITIONS, WORDLIST, FORTH
            """
        ] =
            Defining((state, name) => {
                var list = state.CreateWordList(name);

                state.Define(
                    name,
                    new Word(s => Replace(s, list))
                    {
                        Source = $"VOCABULARY {name}",
                        Effect = Effect.None
                    }
                );
            }),

        ["ORDER", """
            ( -- )

            Prints the search order, which is the word lists that Ian's Forth looks in to find a word, and the word list that new words are added to.

                ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            Word lists that were made by WORDLIST don't have names, so it prints their numbers.

            See also: GET-ORDER, SET-ORDER, DEFINITIONS, WORDS
            """
        ] =
            new(state => {
                state.Output.EndLine();
                state.Output.WriteLine($"Search order: {string.Join(" ", state.Order.Select(list => list.Name))}");
                state.Output.WriteLine($"Compilation: {state.Current.Name}");

                return Result.Ok;
            }),

        ["PACKAGE", """
            ( "name" -- tag )

            Starts a package, which is a word list for the words that only the words defined alongside them need, so their names can't clash with anyone else's.
            New words go in the package's word list until PUBLIC, which sends them to the word list they went in before PACKAGE.
            END-PACKAGE takes the package's word list out of the search order again, so afterwards only the public words can be found:

                PACKAGE SHAPES
                : SIDES ( -- n )  4 ;
                PUBLIC
                : .SQUARE ( -- )  ." A square has " SIDES . ." sides" ;
                END-PACKAGE
                .SQUARE  \ A square has 4 sides
                [DEFINED] SIDES .  \ 0

            PACKAGE leaves a tag that PRIVATE, PUBLIC and END-PACKAGE use, so leave it on the stack until END-PACKAGE.
            Using PACKAGE with a package's name again opens the package again, so more words can use its private words.
            The name on its own replaces the first word list in the search order with the package's, as a name made by VOCABULARY does, so ALSO SHAPES finds SIDES again.

            PACKAGE isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PRIVATE, PUBLIC, END-PACKAGE, VOCABULARY
            """
        ] =
            Defining((state, name) => {
                if (!state.TryFind(name, out var word) || word is not PackageWord { List: var list }) {
                    var made = state.CreateWordList(name);

                    state.Define(name, new PackageWord(made, s => Replace(s, made)) { Source = $"PACKAGE {name}", Effect = Effect.None });
                    list = made;
                }

                list.Parent = state.Current;
                state.SetOrder([list, .. state.Order]);
                state.Current = list;
                state.Stack.Push(list.Id);
            }),

        ["PRIVATE", """
            ( tag -- tag )

            Makes new words go in a package's own word list again after PUBLIC, so that only the words in the package can find them.

                PACKAGE COUNTERS
                PUBLIC
                VARIABLE CLICKS
                PRIVATE
                : BUMP ( -- )  1 CLICKS +! ;
                PUBLIC
                : CLICK ( -- )  BUMP ;
                END-PACKAGE
                CLICK CLICK CLICKS @ .  \ 2

            New words go there after PACKAGE anyway, so PRIVATE is only needed after PUBLIC.
            It throws exception -24 if the tag isn't one that PACKAGE left.

            PRIVATE isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PUBLIC, PACKAGE, END-PACKAGE
            """
        ] =
            Packaging(keep: true, (state, list) => state.Current = list),

        ["PUBLIC", """
            ( tag -- tag )

            Makes new words in a package go in the word list they went in before PACKAGE, so they can still be found after END-PACKAGE.

                PACKAGE GREETINGS
                : NAME ( -- addr u )  S" Ada" ;
                PUBLIC
                : GREET ( -- )  ." Hello, " NAME TYPE ;
                END-PACKAGE
                GREET  \ Hello, Ada

            It throws exception -24 if the tag isn't one that PACKAGE left.

            PUBLIC isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PRIVATE, PACKAGE, END-PACKAGE
            """
        ] =
            Packaging(keep: true, (state, list) => state.Current = Parent(state, list)),

        ["END-PACKAGE", """
            ( tag -- )

            Ends a package: it takes the package's word list out of the search order, and makes new words go in the word list they went in before PACKAGE.

                PACKAGE TOOLS
                : HELPER ( -- n )  42 ;
                END-PACKAGE
                [DEFINED] HELPER .  \ 0
                ORDER
                \ Search order: FORTH
                \ Compilation: FORTH

            It throws exception -24 if the tag isn't one that PACKAGE left.

            END-PACKAGE isn't part of the Forth 2012 standard, so other Forths may not have it. It comes from SwiftForth.

            See also: PACKAGE, PRIVATE, PUBLIC
            """
        ] =
            Packaging(keep: false, (state, list) => {
                var order = state.Order.ToList();

                if (order.IndexOf(list) is >= 0 and var at) {
                    order.RemoveAt(at);
                }

                state.SetOrder(order);
                state.Current = Parent(state, list);
            }),

        // Memory allocation
        ["ALLOCATE", """
            ( u -- addr ior )

            Reserves u cells of memory, which you can give back with FREE when you've finished with it.
            The ior is 0 if it worked or -59 if it didn't, so you can use THROW after it.

                100 ALLOCATE THROW VALUE SCORES
                95 SCORES 3 CELLS + !
                SCORES 3 CELLS + @ .  \ 95
                SCORES FREE THROW

            The cells contain 0 to start with, but they might not in other Forths.
            Unlike the memory from ALLOT, you can give it back in any order.

            See also: FREE, RESIZE, ALLOT, THROW
            """
        ] =
            Take((state, size) => {
                var allocated = state.Memory.TryAllocate(size, out var address);

                state.Stack.Push(address, allocated ? 0 : -59);

                return Result.Ok;
            }),

        ["FREE", """
            ( addr -- ior )

            Gives back memory that was reserved by ALLOCATE.
            The ior is 0 if it worked or -60 if it didn't.

                100 ALLOCATE THROW VALUE SCORES
                SCORES FREE THROW

            Don't use the memory after that.

            See also: ALLOCATE, RESIZE
            """
        ] =
            Take((state, address) => state.Stack.Push(state.Memory.TryFree(address) ? 0 : -60)),

        ["RESIZE", """
            ( addr1 u -- addr2 ior )

            Changes the size of some memory that was reserved by ALLOCATE to u cells.
            The ior is 0 if it worked or -61 if it didn't.

                100 ALLOCATE THROW VALUE SCORES
                SCORES 200 RESIZE THROW TO SCORES
                SCORES FREE THROW

            What's stored in the memory stays the same, except that the end is lost if the new size is smaller.
            The address never changes in Ian's Forth, but it might in other Forths, so always use the new one.

            See also: ALLOCATE, FREE
            """
        ] =
            new(state => {
                var stateStack = state.Stack;
                if (stateStack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var size = stateStack.Pop();
                var address = stateStack.Pop();

                stateStack.Push(address, state.Memory.TryResize(address, size) ? 0 : -61);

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
