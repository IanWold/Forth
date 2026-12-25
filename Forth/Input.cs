namespace Forth;

internal class Input(TextReader reader, Action? waiting = null) {
    public const long SpecialKey = 1L << 32;
    public const long ShiftMask = 1L << 33;
    public const long ControlMask = 1L << 34;
    public const long AltMask = 1L << 35;

    private static volatile bool blocking;

    private long? ahead;

    public static bool Blocking {
        get => blocking;
        set => blocking = value;
    }

    public bool Interactive => reader == Console.In && !Console.IsInputRedirected;

    public bool? Ready =>
        ahead is not null
        ? true
        : reader is FidReader shared
            ? shared.Ready
            : null;

    public Fid? Bytes => (reader as FidReader)?.Bytes;

    public bool KeyAvailable {
        get {
            waiting?.Invoke();
            return ahead is not null || (Interactive ? Console.KeyAvailable : reader.Peek() >= 0);
        }
    }

    public string? ReadLine() {
        waiting?.Invoke();

        if (ahead is not long code) {
            return reader == Console.In ? Blocked(Console.In.ReadLine) : reader.ReadLine();
        }

        ahead = null;

        return code switch {
            < 0 => null,
            '\n' => "",
            <= char.MaxValue => (char)code + reader.ReadLine(),
            _ => char.ConvertFromUtf32((int)code) + reader.ReadLine(),
        };
    }

    public long ReadCode() {
        if (ahead is long code) {
            ahead = null;
            return code;
        }

        waiting?.Invoke();

        var first = reader == Console.In ? Blocked(Console.In.Read) : reader.Read();
        if (first < 0) {
            return -1;
        }

        return char.IsHighSurrogate((char)first) && reader.Read() is var second and >= 0 && char.IsLowSurrogate((char)second)
            ? char.ConvertToUtf32((char)first, (char)second)
            : first;
    }

    public long PeekCode() =>
        ahead ??= ReadCode();

    public int? ReadKey() {
        if (ahead is long code) {
            ahead = null;
            return code < 0 ? null : (int)code;
        }

        if (Read() is not char first) {
            return null;
        }

        return char.IsHighSurrogate(first) && Read() is char second && char.IsLowSurrogate(second)
            ? char.ConvertToUtf32(first, second)
            : first;
    }

    public long? ReadEvent() {
        if (!Interactive || ahead is not null) {
            return ReadKey();
        }

        waiting?.Invoke();

        var key = Blocked(() => Console.ReadKey(intercept: true));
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

    private static T Blocked<T>(Func<T> read) {
        blocking = true;

        try {
            return read();
        }
        finally {
            blocking = false;
        }
    }

    private static bool IsSpecial(ConsoleKey key) =>
        key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.UpArrow or ConsoleKey.DownArrow
            or ConsoleKey.Home or ConsoleKey.End or ConsoleKey.PageUp or ConsoleKey.PageDown
            or ConsoleKey.Insert or ConsoleKey.Delete or (>= ConsoleKey.F1 and <= ConsoleKey.F12);

    private char? Read() {
        waiting?.Invoke();

        if (Interactive) {
            return Blocked(() => Console.ReadKey(intercept: true)).KeyChar;
        }

        var next = reader == Console.In ? Blocked(Console.In.Read) : reader.Read();
        return next < 0 ? null : (char)next;
    }
}
