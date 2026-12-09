using Forth;

var output = new Output(Console.Out);
var input = new Input(Console.In);
var interpreter = new Interpreter(output, input, multiLineComments: args.Length > 0);

if (args.Length > 0) {
    foreach (var path in args) {
        switch (RunFile(path, interpreter)) {
            case Error(var message):
                ReportError(output, message);
                return 1;
            case Bye:
                output.EndLine();
                return 0;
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
            case Error(var message):
                ReportError(output, message);
                break;
            case Bye:
                output.EndLine();
                return;
        }

        output.EndLine();
    }
}

static Result RunFile(string path, Interpreter interpreter) {
    if (!File.Exists(path)) {
        return new Error($"File not found: {path}");
    }

    var lineNumber = 0;

    foreach (var line in File.ReadLines(path)) {
        lineNumber++;

        switch (interpreter.Interpret(line)) {
            case Error(var message):
                return new Error($"{path}:{lineNumber}: {message}");
            case Bye:
                return Result.Bye;
        }
    }

    return interpreter.EndOfFile() is Error(var unclosed) ? new Error($"{path}: {unclosed}") : Result.Ok;
}

static void ReportError(Output output, string message) {
    output.EndLine();
    var previousColor = Console.ForegroundColor;
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine(message);
    Console.ForegroundColor = previousColor;
}
