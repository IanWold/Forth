namespace Forth.Tests;

public class SerialTests {
    private static Interpreter Start(SerialPair pair) =>
        Run(new(new Output(new StringWriter()), new Input(TextReader.Null)), $"""
            REQUIRE serial
            S" {pair.First}" 9600 OPEN-SERIAL VALUE NEAR
            S" {pair.Second}" 9600 OPEN-SERIAL VALUE FAR
            : HEARD ( n -- addr u )  PAD 80 ROT READ-LINE THROW DROP PAD SWAP ;
            """);

    private static Interpreter Run(Interpreter interpreter, string code) {
        Assert.IsType<Ok>(interpreter.Interpret(code).Value);
        return interpreter;
    }

    private static async Task<Error> Interrupted(Interpreter interpreter, string line) {
        var running = Task.Run(() => interpreter.Interpret(line), TestContext.Current.CancellationToken);

        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.True(interpreter.Interrupt());

        return Assert.IsType<Error>((await running.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).Value);
    }

    [Fact]
    public async Task InterruptStopsReadingFromAPort() {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Uses pseudo-terminals.");

        using var pair = new SerialPair();
        var interpreter = Start(pair);
        var error = await Interrupted(interpreter, "FAR HEARD");

        Assert.Equal(Errors.UserInterrupt, error.Code);
        Assert.StartsWith("HEARD: READ-LINE: READ-FILE: READ-PORT: ", error.Message);
        Assert.EndsWith("User interrupt.", error.Message);

        Run(interpreter, "S\" Hello\" NEAR WRITE-LINE THROW  FAR HEARD S\" Hello\" COMPARE");
        Assert.Equal("ok <1> 0", interpreter.Status);
    }

    [Fact]
    public async Task InterruptStopsReadingWhileTasksRun() {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Uses pseudo-terminals.");

        using var pair = new SerialPair();
        var interpreter = Run(Start(pair), "TASK NAPPER  NAPPER CONSTRUCT  :NONAME 10000 MS ; NAPPER START-TASK");
        var error = await Interrupted(interpreter, "FAR HEARD");

        Assert.Equal(Errors.UserInterrupt, error.Code);
        Assert.StartsWith("HEARD: READ-LINE: READ-FILE: READ-PORT: ", error.Message);
        Assert.EndsWith("User interrupt.", error.Message);
    }

    [Fact]
    public void AnUnpluggedPortReadsAsTheEnd() {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Uses pseudo-terminals.");

        using var pair = new SerialPair();
        var interpreter = Start(pair);

        pair.HangUp();

        Run(interpreter, "PAD 80 FAR READ-LINE  S\" Lost\" FAR WRITE-LINE 0=");
        Assert.Equal("ok <4> 0 0 0 0", interpreter.Status);
    }

    [Fact]
    public void ExplainsWhyAPortWontOpen() {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Uses Linux's messages.");

        using var pair = new SerialPair();
        var interpreter = Run(new(new Output(new StringWriter()), new Input(TextReader.Null)), "REQUIRE serial  S\" Text\" S\" serial.txt\" SPIT-FILE");

        Assert.Equal("OPEN-SERIAL: serial: Unable to open /dev/ians-forth-no-port: No such file or directory.", Error(interpreter, "S\" /dev/ians-forth-no-port\" 9600 OPEN-SERIAL"));
        Assert.Equal("OPEN-SERIAL: serial: serial.txt isn't a serial port.", Error(interpreter, "S\" serial.txt\" 9600 OPEN-SERIAL"));
        Assert.Equal("OPEN-SERIAL: serial: Requires a speed of at least 1 baud, not 0.", Error(interpreter, "S\" serial.txt\" 0 OPEN-SERIAL"));

        Run(interpreter, $"S\" {pair.First}\" 9600 OPEN-SERIAL VALUE NEAR");
        
        Assert.Equal($"OPEN-SERIAL: serial: Unable to open {pair.First}: Device or resource busy.", Error(interpreter, $"S\" {pair.First}\" 9600 OPEN-SERIAL"));

        File.Delete("serial.txt");
    }

    private static string Error(Interpreter interpreter, string code) =>
        Assert.IsType<Error>(interpreter.Interpret(code).Value).Message;
}
