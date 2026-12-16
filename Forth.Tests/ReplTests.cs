using System.Net.Sockets;

namespace Forth.Tests;

public class ReplTests {
    private readonly StringWriter printed = new();

    private Interpreter Start(ITerminal? terminal = null) =>
        new(new Output(printed), new Input(TextReader.Null), terminal: terminal);

    private static Interpreter Run(Interpreter interpreter, string line) {
        Assert.IsType<Ok>(interpreter.Interpret(line).Value);
        return interpreter;
    }

    private static async Task<Error> Interrupted(Interpreter interpreter, string line) {
        var running = Task.Run(() => interpreter.Interpret(line), TestContext.Current.CancellationToken);

        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.True(interpreter.Interrupt());

        return Assert.IsType<Error>((await running.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public void StatusIsPlainWhenThereIsNothingToShow() =>
        Assert.Equal("ok", Start().Status);

    [Fact]
    public void StatusShowsTheStack() {
        Assert.Equal("ok <2> 1 -2", Run(Start(), "1 -2").Status);
        Assert.Equal("ok F: <1> 1.5", Run(Start(), "1.5E").Status);
        Assert.Equal("ok <1> 7 F: <2> 1. 2.5", Run(Start(), "7 1E 2.5E").Status);
    }

    [Fact]
    public void StatusShowsTheBigIntegerStack() {
        Assert.Equal("ok B: <1> 5", Run(Start(), "BIG 5").Status);
        Assert.Equal("ok <1> 7 F: <1> 1.5 B: <2> 1 -2", Run(Start(), "7 1.5E BIG 1 BIG -2").Status);
        Assert.Equal("ok hex B: <1> FF", Run(Start(), "BIG 255 HEX").Status);
        Assert.Equal("ok B: <1> 1267650600...(31 digits)", Run(Start(), "BIG 2 100 B**").Status);
        Assert.Equal("ok B: <1> -253530120...(31 digits)", Run(Start(), "BIG -2 101 B**").Status);
        Assert.Equal("ok B: <1> (2000001 bits)", Run(Start(), "BIG 2 2000000 B**").Status);
    }

    [Fact]
    public void AnErrorEmptiesTheBigIntegerStack() {
        var interpreter = Run(Start(), "BIG 5");

        Assert.IsType<Error>(interpreter.Interpret("NONSENSE").Value);
        Assert.Equal("ok", interpreter.Status);
    }

    [Fact]
    public void StatusShortensADeepStack() {
        var status = Run(Start(), string.Join(' ', Enumerable.Range(1, 100))).Status;

        Assert.StartsWith("ok <100> ... ", status);
        Assert.EndsWith(" 98 99 100", status);
        Assert.True(status.Length < 60);
    }

    [Fact]
    public void StatusShowsTheBase() {
        Assert.Equal("ok hex <2> 1F -A", Run(Start(), "31 -10 HEX").Status);
        Assert.Equal("ok base 2 <1> 101", Run(Start(), "5 2 BASE !").Status);
        Assert.Equal("ok base 99 <1> 5", Run(Start(), "5 99 BASE !").Status);
    }

    [Fact]
    public void StatusShowsWhatIsOpen() {
        Assert.Equal("compiled : SQUARE", Run(Start(), ": SQUARE").Status);
        Assert.Equal("compiled :NONAME DO IF", Run(Start(), ":NONAME 10 0 DO I IF").Status);
        Assert.Equal("compiled : WAIT BEGIN WHILE CASE OF", Run(Start(), ": WAIT BEGIN DUP WHILE CASE 1 OF").Status);
        Assert.Equal("compiled : OUTER [: BEGIN", Run(Start(), ": OUTER [: BEGIN").Status);
        Assert.Equal("compiled <1> 5 | : LATER", Run(Start(), "5 : LATER").Status);
        Assert.Equal("ok <1> 5", Run(Start(), "5 : LATER ;").Status);
    }

    [Fact]
    public void CompletesWordsWithTheirStackEffects() {
        var completion = Start().Complete("1 2DU", 5);

        Assert.Equal(2, completion.Start);
        Assert.Contains(new Candidate("2DUP", "( x1 x2 -- x1 x2 x1 x2 )"), completion.Candidates);
        Assert.All(completion.Candidates, candidate => Assert.StartsWith("2DU", candidate.Text));
    }

    [Fact]
    public void CompletesInTheCaseTyped() {
        var interpreter = Start();

        Assert.Contains("swap", interpreter.Complete("sw", 2).Candidates.Select(candidate => candidate.Text));
        Assert.Contains("SWAP", interpreter.Complete("Sw", 2).Candidates.Select(candidate => candidate.Text));
    }

    [Fact]
    public void CompletesNewWordsAndLocals() {
        var interpreter = Run(Start(), ": SQUARE ( n -- n*n ) DUP * ;");

        Assert.Equal([new Candidate("SQUARE", "( n -- n*n )")], interpreter.Complete("SQUA", 4).Candidates);

        Run(interpreter, ": AREA {: width height :}");

        Assert.Equal([new Candidate("width", "local")], interpreter.Complete("wid", 3).Candidates);
    }

    [Fact]
    public void CompletesWordsOnlyFromTheSearchOrder() {
        var interpreter = Start();

        Assert.Empty(interpreter.Complete("S>JS", 4).Candidates);
        Assert.Equal([new Candidate("JSON", "( -- )")], interpreter.Complete("JSO", 3).Candidates);

        Run(interpreter, "ALSO JSON");

        Assert.Equal([new Candidate("S>JSON", "( addr u -- j )")], interpreter.Complete("S>JS", 4).Candidates);
        Assert.Contains(new Candidate("JSON-COUNT", "( j addr u -- n )"), interpreter.Complete("JSO", 3).Candidates);
    }

    [Fact]
    public void CompletesNothingWithoutAPrefix() =>
        Assert.Empty(Start().Complete("1 ", 2).Candidates);

    [Fact]
    public void CompletesFileNamesAfterInclude() {
        var folder = Suite.CreateWorkspace(nameof(CompletesFileNamesAfterInclude));
        Directory.CreateDirectory(Path.Combine(folder, "games"));
        File.WriteAllText(Path.Combine(folder, "greet.fth"), "");
        File.WriteAllText(Path.Combine(folder, ".hidden.fth"), "");
        File.WriteAllText(Path.Combine(folder, "with space.fth"), "");

        var interpreter = Start();
        var line = $"INCLUDE {folder}/g";

        Assert.Equal(
            [new Candidate($"{folder}/games{Path.DirectorySeparatorChar}", Finished: false), new Candidate($"{folder}/greet.fth")],
            interpreter.Complete(line, line.Length).Candidates
        );

        line = $"require {folder}/";

        Assert.Equal(2, interpreter.Complete(line, line.Length).Candidates.Count);

        line = $"INCLUDE {folder}/.";

        Assert.Equal([new Candidate($"{folder}/.hidden.fth")], interpreter.Complete(line, line.Length).Candidates);

        line = $"INCLUDE {folder}/missing/";

        Assert.Empty(interpreter.Complete(line, line.Length).Candidates);
    }

    [Fact]
    public async Task InterruptStopsALoop() {
        var interpreter = Run(Start(), ": SPIN BEGIN AGAIN ;");
        var running = Task.Run(() => interpreter.Interpret("5 SPIN"), TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(interpreter.Interrupt());

        var result = await running.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        var error = Assert.IsType<Error>(result.Value);

        Assert.Equal(Errors.UserInterrupt, error.Code);
        Assert.Equal("SPIN: AGAIN: User interrupt.", error.Message);
        Assert.Equal("ok", interpreter.Status);
    }

    [Fact]
    public async Task InterruptCanBeCaught() {
        var interpreter = Run(Start(), ": FOREVER [: 0 0 DO LOOP ;] CATCH ;");
        var running = Task.Run(() => interpreter.Interpret("FOREVER"), TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken);
        interpreter.Interrupt();

        Assert.IsType<Ok>((await running.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Value);
        Assert.Equal("ok <1> -28", interpreter.Status);
    }

    [Fact]
    public void InterruptOnlyCountsOnce() {
        var interpreter = Start();

        Assert.True(interpreter.Interrupt());
        Assert.False(interpreter.Interrupt());
    }

    [Fact]
    public void MarksNumbersAndUnknownWords() =>
        Assert.Equal(["Number 1", "Number 2.5E", "Unknown FROB", "Number $FF"], Marked(Start(), "1 2.5E DUP FROB $FF"));

    [Fact]
    public void MarksCommentsAndText() {
        Assert.Equal(["Name GREET", "Comment ( -- )", "Text Hi, you\"", "Comment \\ says hi"], Marked(Start(), ": GREET ( -- )  .\" Hi, you\" CR ; \\ says hi"));
        Assert.Equal(["Text a\\\"b\"", "Unknown X"], Marked(Start(), "S\\\" a\\\"b\" X"));
        Assert.Equal(["Comment ( open"], Marked(Start(), "( open"));
    }

    [Fact]
    public void MarksNamesThatWordsParse() {
        Assert.Equal(["Name SQUARE", "Number 5"], Marked(Start(), ": SQUARE DUP * ; 5 SQUARE"));
        Assert.Equal(["Name DUP", "Name A", "Name NEW", "Name OLD", "Number 123"], Marked(Start(), "' DUP CHAR A SYNONYM NEW OLD BIG 123"));
        Assert.Equal(["Name X", "Name Y"], Marked(Start(), ": F [CHAR] X ['] Y ;").Skip(1));
    }

    [Fact]
    public void MarksImmediateAndParsingWords() {
        Assert.Equal(["Parsing :", "Name SQUARE", "Immediate IF", "Immediate THEN", "Immediate ;"], Marked(Start(), ": SQUARE DUP IF * THEN ;", words: true));
        Assert.Equal(["Parsing '", "Name DUP", "Parsing HELP", "Name SWAP", "Immediate BIG", "Number 123"], Marked(Start(), "' DUP HELP SWAP BIG 123", words: true));
        Assert.Equal(["Parsing :"], Marked(Start(), ":", words: true));
    }

    [Fact]
    public void MarksLocals() {
        Assert.Equal(["Name AREA", "Name w", "Name h"], Marked(Start(), ": AREA {: w h :} w h * ;"));
        Assert.Empty(Marked(Run(Start(), ": F {: a b :}"), "a b +"));
    }

    [Fact]
    public void MarksNumbersInTheBaseTheLineSets() =>
        Assert.Equal(["Number FF", "Unknown FF"], Marked(Start(), "HEX FF DECIMAL FF"));

    [Fact]
    public void LeavesAWordBeingTypedUnmarked() {
        Assert.Equal(["Number 1"], Marked(Start(), "1 SWA", cursor: 5));
        Assert.Equal(["Number 1", "Unknown SWA"], Marked(Start(), "1 SWA"));
        Assert.Equal(["Number 1", "Unknown SWAZ"], Marked(Start(), "1 SWAZ", cursor: 6));
    }

    [Fact]
    public void HintsAtTheWordByTheCursor() {
        var interpreter = Run(Start(), ": SQUARE ( n -- n*n )  DUP * ;");

        Assert.Equal("SWAP ( x1 x2 -- x2 x1 )  Swaps the top two items on the stack.", interpreter.Annotate("1 2 SWAP", 8).Hint);
        Assert.Equal("SWAP ( x1 x2 -- x2 x1 )  Swaps the top two items on the stack.", interpreter.Annotate("1 2 SWAP  3", 9).Hint);
        Assert.StartsWith("DUP ( x -- x x )", interpreter.Annotate("DUP SWAP", 0).Hint);
        Assert.Equal("SQUARE ( n -- n*n )", interpreter.Annotate("5 SQUARE", 8).Hint);
    }

    [Fact]
    public void HintsAtNothingElse() {
        var interpreter = Run(Start(), ": BARE 1 ;");

        Assert.Equal("", interpreter.Annotate("1 2", 3).Hint);
        Assert.Equal("", interpreter.Annotate("( a comment )", 5).Hint);
        Assert.Equal("", interpreter.Annotate("BARE", 4).Hint);
        Assert.Equal("", interpreter.Annotate("FROB", 4).Hint);
        Assert.Equal("", interpreter.Annotate("SWAP", -1).Hint);
    }

    [Fact]
    public void HintsAtWhatIsOpen() {
        var interpreter = Run(Start(), ": SQUARE 1 IF");

        Assert.Equal("Inside : SQUARE IF", interpreter.Annotate("", 0).Hint);
        Assert.Equal("Inside : SQUARE IF", interpreter.Annotate("2", 1).Hint);
        Assert.StartsWith("DUP ( x -- x x )", interpreter.Annotate("DUP", 3).Hint);
    }

    [Fact]
    public void StackLineShowsTheStacks() {
        Assert.Equal("<0>", Start().StackLine(colors: false));
        Assert.Equal("<0>  F: <1> 1.", Run(Start(), "1E").StackLine(colors: false));
        Assert.Equal("<3> 1 2 3", Run(Start(), "1 2 3").StackLine(colors: false));
        Assert.Equal("<1> 7  F: <2> 1. 2.5", Run(Start(), "7 1E 2.5E").StackLine(colors: false));
        Assert.StartsWith("<100> ... ", Run(Start(), string.Join(' ', Enumerable.Range(1, 100))).StackLine(colors: false));
    }

    [Fact]
    public void StackLineShowsTheBase() {
        Assert.Equal("<2> 1F -A  hex", Run(Start(), "31 -10 HEX").StackLine(colors: false));
        Assert.Equal("<0>  base 2", Run(Start(), "2 BASE !").StackLine(colors: false));
    }

    [Fact]
    public void StackLineWaitsForADefinitionToEnd() =>
        Assert.Equal("", Run(Start(), "5 : LATER").StackLine(colors: false));

    [Fact]
    public void StackLineShowsItemsAsChips() =>
        Assert.Equal($"{Theme.Paint("<2>", Role.Faint)} \e[97;100m 1 \e[0m \e[97;100m -2 \e[0m", Run(Start(), "1 -2").StackLine(colors: true));

    [Fact]
    public void SuggestsCloseWords() {
        var interpreter = Run(Start(), ": square ( n -- n*n )  dup * ;");

        Assert.Equal("Did you mean square?", interpreter.Suggest(interpreter.Interpret("5 sqaure")));
        Assert.Equal("Did you mean SWAP?", interpreter.Suggest(interpreter.Interpret("1 2 SWPA")));
        Assert.Equal("Did you mean VARIABLE?", interpreter.Suggest(interpreter.Interpret("VARAIBLE X")));
        Assert.Equal("Did you mean square?", interpreter.Suggest(interpreter.Interpret("' SQAURE")));
    }

    [Fact]
    public void SuggestsNothingFarOff() {
        var interpreter = Start();

        Assert.Null(interpreter.Suggest(interpreter.Interpret("FROBNICATE")));
        Assert.Null(interpreter.Suggest(interpreter.Interpret("XY")));
        Assert.Null(interpreter.Suggest(interpreter.Interpret("1 0 /")));
    }

    private static string[] Marked(Interpreter interpreter, string line, int cursor = -1, bool words = false) =>
        [.. interpreter.Annotate(line, cursor).Marks.Where(mark => mark.Role != Role.Plain && (words || mark.Word is null)).Select(mark => $"{mark.Role} {line[mark.Start..mark.End]}")];

    [Fact]
    public void RemembersWhereALineFailed() {
        var interpreter = Start();

        Assert.IsType<Error>(interpreter.Interpret("1 2 + + +").Value);
        Assert.Equal(("1 2 + + +", 6), interpreter.Failure);

        Assert.IsType<Error>(interpreter.Interpret(": BROKEN 1 0 / ; 3 BROKEN").Value);
        Assert.Equal((": BROKEN 1 0 / ; 3 BROKEN", 19), interpreter.Failure);

        Assert.IsType<Error>(interpreter.Interpret("S\" 1 +\" EVALUATE").Value);
        Assert.Equal(("S\" 1 +\" EVALUATE", 8), interpreter.Failure);

        Assert.IsType<Ok>(interpreter.Interpret("1").Value);
        Assert.Null(interpreter.Failure);
    }

    [Fact]
    public void ReadsThroughTheEditor() {
        var screen = new Screen { Colors = false };
        var output = new Output(screen.Writer);
        var interpreter = new Interpreter(output, new Input(TextReader.Null), terminal: screen);

        screen.Type("1 2\r");
        Run(interpreter, interpreter.ReadLine()!);

        screen.Type("\t3\r");
        Assert.Equal("3", interpreter.ReadLine());
        Assert.True(output.IsMarked);

        Run(interpreter, "3 .");
        Assert.False(output.IsMarked);

        Assert.Equal(["||> 1 2", "<2> 1 2", "||> 3", "    3"], screen.Lines);
    }

    [Fact]
    public void ShowsTheStackBeforeEachPromptButTheFirst() {
        var screen = new Screen { Colors = false };
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        screen.Type("5\r: F\r;\r\r");

        for (var i = 0; i < 4; i++) {
            Run(interpreter, interpreter.ReadLine()!);
        }

        Assert.Equal(["||> 5", "<1> 5", "||> : F", "... ;", "<1> 5", "||>", ""], screen.Lines);
    }

    [Fact]
    public void ControlCAbandonsADefinition() {
        var screen = new Screen();
        var output = new Output(screen.Writer);
        var interpreter = new Interpreter(output, new Input(TextReader.Null), terminal: screen);

        screen.Type("1 2 : HALF\r");
        Run(interpreter, interpreter.ReadLine()!);
        Assert.True(interpreter.IsDefining);

        screen.Type("DUP\u0003");
        Assert.Equal("", interpreter.ReadLine());
        Assert.False(interpreter.IsDefining);
        Assert.Equal("ok <2> 1 2", interpreter.Status);
        Assert.Equal(["||> 1 2 : HALF", "... DUP^C", ""], screen.Lines);
    }

    [Fact]
    public void ControlCStopsReadingMore() {
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        screen.Type("\u0003");
        Run(interpreter, "REFILL .");

        Assert.Equal(["||> ^C", "    0"], screen.Lines);
    }

    [Fact]
    public void RunsTasksWhileWaitingToRead() {
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Run(interpreter, "TASK GREETER  GREETER CONSTRUCT  :NONAME .\" Hello\" CR ; GREETER START-TASK");
        screen.Type("1\r");

        Assert.Equal("1", interpreter.ReadLine());
        Assert.Equal(["    Hello", "||> 1", ""], screen.Lines);
    }

    [Fact]
    public void KeepsTheLineWhileTasksPrint() {
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Run(interpreter, "TASK LATER  LATER CONSTRUCT  :NONAME 30 MS .\" Done\" ; LATER START-TASK");
        screen.Paste("1 2").Type("\r");

        Assert.Equal("1 2", interpreter.ReadLine());
        Assert.Equal(["    Done", "||> 1 2", ""], screen.Lines);
    }

    [Fact]
    public void TasksPrintAboveTheStack() {
        var screen = new Screen { Colors = false };
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        screen.Type("5\r");
        Run(interpreter, interpreter.ReadLine()!);
        Run(interpreter, "TASK LATER  LATER CONSTRUCT  :NONAME 30 MS .\" Done\" ; LATER START-TASK");
        screen.Type("\r");

        Assert.Equal("", interpreter.ReadLine());
        Assert.Equal(["||> 5", "    Done", "<1> 5", "||>", ""], screen.Lines);
    }

    [Fact]
    public void ReportsErrorsInTasksAboveTheLine() {
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Run(interpreter, "TASK BROKEN  BROKEN CONSTRUCT  : FAIL 1 0 / ;  ' FAIL BROKEN START-TASK");
        screen.Type("\r");

        Assert.Equal("", interpreter.ReadLine());
        Assert.Equal(["    BROKEN: FAIL: /: Division by zero.", "||>", ""], screen.Lines);
    }

    [Fact]
    public async Task InterruptStopsTheCommandBeforeATask() {
        var interpreter = Run(Start(), "TASK RUNAWAY  RUNAWAY CONSTRUCT  : SPIN BEGIN AGAIN ;  ' SPIN RUNAWAY START-TASK");
        var running = Task.Run(() => interpreter.Interpret("5 1000 MS"), TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(interpreter.Interrupt());

        var error = Assert.IsType<Error>((await running.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Value);

        Assert.Equal(Errors.UserInterrupt, error.Code);
        Assert.Equal("MS: User interrupt.", error.Message);
        Assert.Equal("ok", interpreter.Status);
    }

    [Fact]
    public async Task InterruptStopsWaitingForAConnection() {
        var interpreter = Run(Start(), "ALSO NET  8781 CREATE-SERVER VALUE SERVER");
        var error = await Interrupted(interpreter, "SERVER ACCEPT-SOCKET");

        Assert.Equal(Errors.UserInterrupt, error.Code);
        Assert.Equal("ACCEPT-SOCKET: User interrupt.", error.Message);

        Run(interpreter, "S\" localhost\" 8781 OPEN-SOCKET VALUE CALLER  SERVER ACCEPT-SOCKET VALUE ANSWERER  CALLER CLOSE-SOCKET  ANSWERER CLOSE-SOCKET  SERVER CLOSE-SERVER");
        Assert.Equal("ok", interpreter.Status);
    }

    [Fact]
    public async Task InterruptStopsReadingFromASocket() {
        var interpreter = Run(Start(), "ALSO NET  8782 CREATE-SERVER VALUE SERVER  S\" localhost\" 8782 OPEN-SOCKET VALUE CALLER  SERVER ACCEPT-SOCKET VALUE ANSWERER");
        var error = await Interrupted(interpreter, "PAD 80 ANSWERER READ-LINE");

        Assert.Equal("READ-LINE: User interrupt.", error.Message);

        Run(interpreter, "S\" Hello\" CALLER WRITE-LINE THROW  PAD 80 ANSWERER READ-LINE THROW DROP PAD SWAP S\" Hello\" COMPARE");
        Assert.Equal("ok <1> 0", interpreter.Status);
    }

    [Fact]
    public async Task InterruptStopsAnHttpRequest() {
        WebServer.Start();

        var interpreter = Run(Start(), "ALSO NET");
        var error = await Interrupted(interpreter, "S\" http://localhost:8765/slow\" HTTP-GET");

        Assert.Equal("HTTP-GET: User interrupt.", error.Message);
        Assert.Equal("ok", interpreter.Status);
    }

    [Fact]
    public async Task InterruptStopsANetworkWaitWhileTasksRun() {
        var interpreter = Run(Start(), "ALSO NET  TASK NAPPER  NAPPER CONSTRUCT  :NONAME 10000 MS ; NAPPER START-TASK  8783 CREATE-SERVER VALUE SERVER");
        var error = await Interrupted(interpreter, "SERVER ACCEPT-SOCKET");

        Assert.Equal("ACCEPT-SOCKET: User interrupt.", error.Message);
    }

    [Fact]
    public async Task ATaskServesWhileThePromptWaits() {
        var cancellation = TestContext.Current.CancellationToken;
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Run(interpreter, "ALSO NET  TASK HOST  HOST CONSTRUCT  : GREET ( n -- )  S\" Hello\" ROT WRITE-LINE THROW  1 THROW ;");
        Run(interpreter, ":NONAME  8784 ['] GREET ['] SERVE CATCH DROP 2DROP ; HOST START-TASK");
        screen.Type("\r");

        var reading = Task.Run(interpreter.ReadLine, cancellation);
        TcpClient client;

        while (true) {
            client = new TcpClient();

            try {
                await client.ConnectAsync("localhost", 8784, cancellation);
                break;
            }
            catch (SocketException) {
                client.Dispose();
                await Task.Delay(10, cancellation);
            }
        }

        using (client) {
            using var reader = new StreamReader(client.GetStream());
            Assert.Equal("Hello", await reader.ReadLineAsync(cancellation));
        }

        Assert.Equal("", await reading.WaitAsync(TimeSpan.FromSeconds(10), cancellation));
    }

    [Fact]
    public async Task InterruptStopsARunawayTaskAtThePrompt() {
        var screen = new Screen(60);
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Run(interpreter, "TASK RUNAWAY  RUNAWAY CONSTRUCT  : SPIN BEGIN AGAIN ;  ' SPIN RUNAWAY START-TASK");
        screen.Type("\r");

        var reading = Task.Run(interpreter.ReadLine, TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(interpreter.Interrupt());

        Assert.Equal("", await reading.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal(["    RUNAWAY: SPIN: AGAIN: User interrupt.", "||>", ""], screen.Lines);
    }

    [Fact]
    public async Task InterruptClearsTheLineWhileTasksWait() {
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Run(interpreter, "TASK NAPPER  NAPPER CONSTRUCT  :NONAME 10000 MS ; NAPPER START-TASK");
        screen.Paste("DUP");

        var reading = Task.Run(interpreter.ReadLine, TestContext.Current.CancellationToken);

        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(interpreter.Interrupt());

        Assert.Equal("", await reading.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal(["||> DUP^C", ""], screen.Lines);
    }

    [Fact]
    public void ReadsWithoutTheEditor() {
        var interpreter = new Interpreter(new Output(printed), new Input(new StringReader("3 4\n")));

        Run(interpreter, "1 2");

        Assert.Equal("3 4", interpreter.ReadLine());
        Assert.Null(interpreter.ReadLine());
        Assert.Empty(printed.ToString());
    }
}
