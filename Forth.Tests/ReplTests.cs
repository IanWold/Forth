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
    public void ReadsThroughTheEditor() {
        var screen = new Screen { Colors = false };
        var output = new Output(screen.Writer);
        var interpreter = new Interpreter(output, new Input(TextReader.Null), terminal: screen);

        screen.Type("1 2\r");
        Run(interpreter, interpreter.ReadLine()!);

        screen.Type("\t3\r");
        Assert.Equal("3", interpreter.ReadLine());

        Run(interpreter, "3 .");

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
    public void ShowsWhatIsOnTheStacks() {
        var screen = new Screen(60) { Colors = false };
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        screen.Type("1E\rFDROP 1 2 3\rDROP DROP DROP 7 1E 2.5E\rDROP FDROP FDROP 31 -10 HEX\rDECIMAL 2DROP 2 BASE !\rDECIMAL : UP-TO 1+ 1 DO I LOOP ; 100 UP-TO\r\r");

        for (var i = 0; i < 6; i++) {
            Run(interpreter, interpreter.ReadLine()!);
        }

        interpreter.ReadLine();

        Assert.Equal(
            [
                "||> 1E",
                "<0>  F: <1> 1.",
                "||> FDROP 1 2 3",
                "<3> 1 2 3",
                "||> DROP DROP DROP 7 1E 2.5E",
                "<1> 7  F: <2> 1. 2.5",
                "||> DROP FDROP FDROP 31 -10 HEX",
                "<2> 1F -A  hex",
                "||> DECIMAL 2DROP 2 BASE !",
                "<0>  base 2",
                "||> DECIMAL : UP-TO 1+ 1 DO I LOOP ; 100 UP-TO",
                "<100> ... 88 89 90 91 92 93 94 95 96 97 98 99 100",
                "||>",
                "",
            ],
            screen.Lines
        );
    }

    [Fact]
    public void ShowsStackItemsAsChips() {
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        screen.Type("1 -2\r\r");
        Run(interpreter, interpreter.ReadLine()!);
        interpreter.ReadLine();

        Assert.Contains($"{Theme.Paint("<2>", Role.Faint)} \e[97;100m 1 \e[0m \e[97;100m -2 \e[0m", screen.Printed);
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
    public void TasksDefineWordsWhileADefinitionIsTyped() {
        var screen = new Screen();
        var interpreter = new Interpreter(new Output(screen.Writer), new Input(TextReader.Null), terminal: screen);

        Run(interpreter, "TASK DEFINER  DEFINER CONSTRUCT  :NONAME STOP S\" : FROM-TASK ( -- n )  9 ;\" EVALUATE ; DEFINER START-TASK");
        screen.Type(": TYPED ( -- n )\r");
        Run(interpreter, interpreter.ReadLine()!);
        screen.Type("4 [ DEFINER AWAKEN ]\r");
        Run(interpreter, interpreter.ReadLine()!);
        screen.Type(";\r");
        Run(interpreter, interpreter.ReadLine()!);
        Run(interpreter, "TYPED FROM-TASK");

        Assert.Equal("ok <2> 4 9", interpreter.Status);
        Assert.Equal(["||> : TYPED ( -- n )", "... 4 [ DEFINER AWAKEN ]", "... ;", ""], screen.Lines);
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

        var interpreter = Run(Start(), "REQUIRE net  ALSO NET");
        var error = await Interrupted(interpreter, "S\" http://localhost:8765/slow\" HTTP-GET");

        Assert.Equal("HTTP-GET: net: User interrupt.", error.Message);
        Assert.Equal("ok", interpreter.Status);

        Suite.EndProgram(interpreter);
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

}
