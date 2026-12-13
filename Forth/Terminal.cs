using System.Runtime.InteropServices;

namespace Forth;

public interface ITerminal {
    int Width { get; }
    int Height { get; }
    bool KeyAvailable { get; }
    bool Colors { get; }
    ConsoleKeyInfo ReadKey();
    void Write(string text);
    void Begin() { }
    void End() { }
}

public partial class ConsoleTerminal : ITerminal {
    private ConsoleTerminal() { }

    public int Width => Console.WindowWidth is > 0 and var width ? width : 80;
    public int Height => Console.WindowHeight is > 0 and var height ? height : 24;
    public bool KeyAvailable => Console.KeyAvailable;
    public bool Colors => Theme.Enabled;

    public static ConsoleTerminal? TryCreate() =>
        !Console.IsInputRedirected && !Console.IsOutputRedirected && EnableEscapes() ? new() : null;

    public ConsoleKeyInfo ReadKey() =>
        Console.ReadKey(intercept: true);

    public void Write(string text) {
        Console.Out.Write(text);
        Console.Out.Flush();
    }

    public void Begin() =>
        Console.TreatControlCAsInput = true;

    public void End() =>
        Console.TreatControlCAsInput = false;

    public static bool EnableEscapes(bool errors = false) {
        if (!OperatingSystem.IsWindows()) {
            return true;
        }

        var output = GetStdHandle(errors ? -12 : -11);
        return GetConsoleMode(output, out var mode) != 0 && SetConsoleMode(output, mode | 4) != 0;
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int handle);

    [LibraryImport("kernel32.dll")]
    private static partial int GetConsoleMode(nint handle, out uint mode);

    [LibraryImport("kernel32.dll")]
    private static partial int SetConsoleMode(nint handle, uint mode);
}
