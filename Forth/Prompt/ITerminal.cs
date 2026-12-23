namespace Forth;

internal interface ITerminal {
    int Width { get; }
    int Height { get; }
    bool KeyAvailable { get; }
    bool Colors { get; }
    ConsoleKeyInfo ReadKey();
    void Write(string text);
    void Begin() { }
    void End() { }
}
