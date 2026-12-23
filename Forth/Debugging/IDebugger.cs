namespace Forth;

internal interface IDebugger {
    bool CanBreak { get; }
    bool Debugging { get; }
    void Stopping();
    void Resuming();
    string? ReadStep(out bool interrupted);
    Result RunStep(string line);
    Result Stop(Job job, Error error);
}
