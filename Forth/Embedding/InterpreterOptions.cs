namespace Forth.Embedding;

/// <summary>
/// Where an interpreter's text goes and comes from, and how it ends.
/// </summary>
public class InterpreterOptions {
    /// <summary>
    /// Where TYPE, EMIT, . and the other output words write.
    /// </summary>
    public TextWriter Output { get; init; } = Console.Out;

    /// <summary>
    /// Where warnings, the LOG- words and task failures that nothing joined go.
    /// </summary>
    public TextWriter Errors { get; init; } = Console.Error;

    /// <summary>
    /// Where KEY, ACCEPT and the other input words read.
    /// </summary>
    public TextReader Input { get; init; } = TextReader.Null;

    /// <summary>
    /// Called when a task fails and nothing joins it, after the failure is written to <see cref="Errors"/>.
    /// It runs on the failing task's thread while the other tasks wait, so it should be quick, and it mustn't call back into the interpreter.
    /// </summary>
    public Action<ForthError>? TaskFailed { get; init; }

    /// <summary>
    /// How long <see cref="Interpreter.Dispose"/> waits for the program to end before it returns anyway.
    /// </summary>
    public TimeSpan DisposeTimeout { get; init; } = TimeSpan.FromSeconds(5);
}
