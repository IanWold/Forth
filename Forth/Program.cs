using Forth;

var stack = new Stack<double>();

if (args.Length > 0) {
    foreach (var path in args) {
        if (!RunFile(path, stack)) {
            return 1;
        }
    }

    return 0;
}

RunRepl(stack);
return 0;

static void RunRepl(Stack<double> stack) {
    while (true) {
        Console.WriteLine(">");
        if (Console.ReadLine() is not string input) {
            break;
        }

        if (input.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase)) {
            break;
        }

        foreach (var word in Tokenize(input)) {
            if (Execute(word, stack) is string error) {
                ReportError($"{word}: {error}");
            }
        }
    }
}

static bool RunFile(string path, Stack<double> stack) {
    if (!File.Exists(path)) {
        ReportError($"File not found: {path}");
        return false;
    }

    var lineNumber = 0;

    foreach (var line in File.ReadLines(path)) {
        lineNumber++;
        
        foreach (var word in Tokenize(line)) {
            if (Execute(word, stack) is string error) {
                ReportError($"{path}:{lineNumber}: {word}: {error}");
                return false;
            }
        }
    }

    return true;
}

static string[] Tokenize(string line) =>
    line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

static string? Execute(string word, Stack<double> stack) {
    if (Words.Dictionary.TryGetValue(word, out var action)) {
        return action(stack);
    }

    if (double.TryParse(word, out var value)) {
        stack.Push(value);
        return null;
    }

    return "Unable to recognize word.";
}

static void ReportError(string message) {
    var previousColor = Console.ForegroundColor;
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine(message);
    Console.ForegroundColor = previousColor;
}
