namespace Forth;

public class Input(TextReader reader, Action? waiting = null) {
    public const long SpecialKey = 1L << 32;
    public const long ShiftMask = 1L << 33;
    public const long ControlMask = 1L << 34;
    public const long AltMask = 1L << 35;

    private bool Interactive => reader == Console.In && !Console.IsInputRedirected;

    public bool KeyAvailable {
        get {
            waiting?.Invoke();
            return Interactive ? Console.KeyAvailable : reader.Peek() >= 0;
        }
    }

    public string? ReadLine() {
        waiting?.Invoke();
        return reader.ReadLine();
    }

    public int? ReadKey() {
        if (Read() is not char first) {
            return null;
        }

        return char.IsHighSurrogate(first) && Read() is char second && char.IsLowSurrogate(second)
            ? char.ConvertToUtf32(first, second)
            : first;
    }

    public long? ReadEvent() {
        if (!Interactive) {
            return ReadKey();
        }

        waiting?.Invoke();

        var key = Console.ReadKey(intercept: true);
        if (key.KeyChar != '\0' && !IsSpecial(key.Key)) {
            return char.IsHighSurrogate(key.KeyChar) && Read() is char second && char.IsLowSurrogate(second)
                ? char.ConvertToUtf32(key.KeyChar, second)
                : key.KeyChar;
        }

        var modifiers = (key.Modifiers.HasFlag(ConsoleModifiers.Shift) ? ShiftMask : 0)
            | (key.Modifiers.HasFlag(ConsoleModifiers.Control) ? ControlMask : 0)
            | (key.Modifiers.HasFlag(ConsoleModifiers.Alt) ? AltMask : 0);

        return SpecialKey | (long)key.Key | modifiers;
    }

    private static bool IsSpecial(ConsoleKey key) =>
        key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.UpArrow or ConsoleKey.DownArrow
            or ConsoleKey.Home or ConsoleKey.End or ConsoleKey.PageUp or ConsoleKey.PageDown
            or ConsoleKey.Insert or ConsoleKey.Delete or (>= ConsoleKey.F1 and <= ConsoleKey.F12);

    private char? Read() {
        waiting?.Invoke();

        if (Interactive) {
            return Console.ReadKey(intercept: true).KeyChar;
        }

        var next = reader.Read();
        return next < 0 ? null : (char)next;
    }
}
