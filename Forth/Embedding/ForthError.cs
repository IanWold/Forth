namespace Forth.Embedding;

/// <summary>
/// An error that a call returned, or that a task failed with.
/// It holds what ians-forth would print for the same error.
/// </summary>
public class ForthError {
    internal ForthError(Error error) {
        Code = error.Code;
        Message = error.Message;
        Lines = error.Lines();
        Place = error.Place;
        Task = error.Task;
        Exception = error is HostError host ? host.Cause : null;
    }

    /// <summary>
    /// The error's code, as CATCH would leave it.
    /// </summary>
    public long Code { get; }

    /// <summary>
    /// The error's first line, as ians-forth prints it.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// The message, then the words and files it passed through, as ians-forth prints them.
    /// </summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>
    /// The file, line and column, as file:line:column, for an error in a file the program included.
    /// </summary>
    public string? Place { get; }

    /// <summary>
    /// The task's name, for an error that a task failed with.
    /// </summary>
    public string? Task { get; }

    /// <summary>
    /// The .NET exception a C# word threw, if that's what the error came from.
    /// </summary>
    public Exception? Exception { get; }

    /// <summary>
    /// The lines, one after another.
    /// </summary>
    public override string ToString() =>
        string.Join('\n', Lines);
}
