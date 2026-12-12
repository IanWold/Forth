using Forth;

using var writer = Console.IsOutputRedirected
    ? new StreamWriter(Console.OpenStandardOutput(), Console.OutputEncoding, bufferSize: 16384)
    : Console.Out;

var output = new Output(writer);
var input = new Input(Console.In, output.Flush);
var terminal = args.Length == 0 ? ConsoleTerminal.TryCreate() : null;
var interpreter = new Interpreter(output, input, ["ians-forth", .. args], terminal, message => ReportError(output, message));

switch (args) {
    case ["--help", var name] when Words.Dictionary.TryGetValue(name, out var word):
        output.WriteWrapped(word.Help);
        return 0;
    case ["--help", var name]:
        ReportError(output, Errors.Unknown(name).Message);
        return 1;
    case ["--help", ..]:
        output.WriteLine("""
            Usage:
              ians-forth                Start a prompt
              ians-forth FILE...        Run programs
              ians-forth FILE ARG...    Run a program that reads its arguments with NEXT-ARG
              ians-forth --help WORD    Explain a word
            """
        );
        return 0;
}

var status = args.Length > 0 ? RunFiles(interpreter, output) : RunRepl(interpreter, output, terminal);

interpreter.FlushFiles();
return status;

static int RunFiles(Interpreter interpreter, Output output) {
    while (interpreter.NextArgument() is string path) {
        switch (interpreter.Include(path)) {
            case Error { Code: Errors.Quit }:
                output.EndLine();
                return 0;
            case Bye { Status: var status }:
                output.EndLine();
                return status;
            case Error { Code: Errors.Abort }:
                output.EndLine();
                return 1;
            case Error(_, var message):
                ReportError(output, message);
                return 1;
        }
    }

    output.EndLine();
    return 0;
}

static int RunRepl(Interpreter interpreter, Output output, ITerminal? terminal) {
    Console.CancelKeyPress += (_, press) => press.Cancel = interpreter.Interrupt();

    if (terminal is not null) {
        output.WriteLine("Ian's Forth. Try HELP DUP, or type BYE to leave.");
    }

    while (interpreter.ReadLine() is string line) {
        if (!interpreter.IsDefining && line.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase)) {
            break;
        }

        switch (interpreter.Interpret(line)) {
            case Ok:
                output.Write($" {interpreter.Status}");
                break;
            case Error { Code: Errors.Quit or Errors.Abort }:
                break;
            case Error(_, var message):
                ReportError(output, message, terminal is not null && interpreter.Failure is { } failure
                    ? LineEditor.Point(failure.Line, failure.Start, terminal.Width, repeat: !output.IsMarked)
                    : []);
                break;
            case Bye { Status: var status }:
                output.EndLine();
                return status;
        }

        output.EndLine();
    }

    output.EndLine();
    return 0;
}

static void ReportError(Output output, string message, params string[] pointer) {
    output.EndLine();
    output.Flush();

    var previousColor = Console.ForegroundColor;

    foreach (var line in pointer.SkipLast(1)) {
        Console.Error.WriteLine(line);
    }

    Console.ForegroundColor = ConsoleColor.Red;

    foreach (var line in pointer.TakeLast(1).Append(message)) {
        Console.Error.WriteLine(line);
    }

    Console.ForegroundColor = previousColor;
}
