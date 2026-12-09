using Forth;

var stack = new Stack<double>();

if (args.Length > 0) {
    foreach (var path in args) {
        if (!RunFile(path, stack)) {
            return 1;
        }
    }

    Output.EndLine();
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

        foreach (var word in new Tokenizer(input)) {
            if (Execute(word, stack) is string error) {
                ReportError($"{word}: {error}");
            }
        }

        Output.EndLine();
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
        
        foreach (var word in new Tokenizer(line)) {
            if (Execute(word, stack) is string error) {
                ReportError($"{path}:{lineNumber}: {word}: {error}");
                return false;
            }
        }
    }

    return true;
}

static string? Execute(ReadOnlySpan<char> word, Stack<double> stack) {
    if (TryParseInteger(word, out var integer)) {
        stack.Push(integer);
        return null;
    }

    if (Words.TryGet(word, out var action)) {
        return action(stack);
    }

    if (double.TryParse(word, out var value)) {
        stack.Push(value);
        return null;
    }

    return "Unable to recognize word.";
}

static bool TryParseInteger(ReadOnlySpan<char> word, out double value) {
    var negative = word.StartsWith('-');
    var digits = negative ? word[1..] : word;
    value = 0;

    if (digits.IsEmpty || digits.Length > 15) {
        return false;
    }

    long result = 0;
    foreach (var c in digits) {
        if (!char.IsAsciiDigit(c)) {
            return false;
        }

        result = result * 10 + (c - '0');
    }

    value = negative ? -(double)result : result;
    return true;
}

static void ReportError(string message) {
    Output.EndLine();
    var previousColor = Console.ForegroundColor;
    Console.ForegroundColor = ConsoleColor.Red;
    Console.Error.WriteLine(message);
    Console.ForegroundColor = previousColor;
}
