namespace Forth;

public static class Output {
    private static bool atLineStart = true;

    public static void Write(ReadOnlySpan<char> text) {
        if (text.IsEmpty) {
            return;
        }

        Console.Out.Write(text);
        atLineStart = text[^1] == '\n';
    }

    public static void WriteLine(string text = "") {
        Console.Out.WriteLine(text);
        atLineStart = true;
    }

    public static void EndLine() {
        if (!atLineStart) {
            WriteLine();
        }
    }

    public static void Clear() {
        if (!Console.IsOutputRedirected) {
            Console.Clear();
        }

        atLineStart = true;
    }
}
