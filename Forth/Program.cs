using Forth;

using var writer = Console.IsOutputRedirected
    ? new StreamWriter(Console.OpenStandardOutput(), Console.OutputEncoding, bufferSize: 16384)
    : Console.Out;

var output = new Output(writer);
var input = new Input(Console.In, output.Flush);
var interpreter = new Interpreter(output, input);

if (args.Length > 0) {
    foreach (var path in args) {
        switch (interpreter.Include(path)) {
            case Error { Code: Errors.Quit }:
            case Bye:
                output.EndLine();
                return 0;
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

RunRepl(interpreter, input, output);
return 0;

static void RunRepl(Interpreter interpreter, Input input, Output output) {
    while (true) {
        output.WriteLine(">");
        if (input.ReadLine() is not string line) {
            break;
        }

        if (!interpreter.IsDefining && line.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase)) {
            break;
        }

        switch (interpreter.Interpret(line)) {
            case Error { Code: Errors.Quit or Errors.Abort }:
                break;
            case Error(_, var message):
                ReportError(output, message);
                break;
            case Bye:
                output.EndLine();
                return;
        }

        output.EndLine();
    }
}

static void ReportError(Output output, string message) {
    output.EndLine();
    output.Flush();

    var previousColor = Console.ForegroundColor;
    
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine(message);
    Console.ForegroundColor = previousColor;
}
