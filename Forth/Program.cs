using Forth;

var stack = new Stack<double>();

while (true) {
    Console.WriteLine(">");
    if (Console.ReadLine() is not string input) {
        continue;
    }

    if (input?.Trim().ToLowerInvariant() == "exit") {
        break;
    }

    var words = new List<string>();
    var currentWord = string.Empty;
    foreach (var c in input!) {
        if (char.IsWhiteSpace(c) && !string.IsNullOrEmpty(currentWord)) {
            words.Add(currentWord);
            currentWord = string.Empty;
        }
        else {
            currentWord += c;
        }
    }

    foreach (var word in words) {
        if (Words.Dictionary.TryGetValue(word, out var action)) {
            var result = action(stack);
            if (result is not null) {
                var previousColor = Console.ForegroundColor;
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"{word}: {result}");
                Console.ForegroundColor = previousColor;
            }
        }
        else if (double.TryParse(word, out var value)) {
            stack.Push(value);
        }
        else {
            Console.WriteLine($"Unable to recognize word: {word}.");
        }
    }
}
