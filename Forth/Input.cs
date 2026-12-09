namespace Forth;

public class Input(TextReader reader) {
    public string? ReadLine() =>
        reader.ReadLine();

    public int? ReadKey() {
        if (Read() is not char first) {
            return null;
        }

        return char.IsHighSurrogate(first) && Read() is char second && char.IsLowSurrogate(second)
            ? char.ConvertToUtf32(first, second)
            : first;
    }

    private char? Read() {
        if (reader == Console.In && !Console.IsInputRedirected) {
            return Console.ReadKey(intercept: true).KeyChar;
        }

        var next = reader.Read();
        return next < 0 ? null : (char)next;
    }
}
