namespace Forth.Embedding;

/// <summary>
/// What a C# word throws to fail with a Forth error, as THROW does in Forth.
/// CATCH catches it with its code.
/// The stacks throw it too, when a value is missing or isn't what was asked for.
/// </summary>
public class ForthException : Exception {
    private readonly bool described;

    /// <summary>
    /// Makes an exception with a code, such as one from <see cref="Interpreter.Exception"/>.
    /// Without a message, it has the code's own, as THROW gives.
    /// </summary>
    public ForthException(long code, string? message = null, Exception? inner = null) : base(message ?? Errors.Thrown(code).Text, inner) {
        ArgumentOutOfRangeException.ThrowIfZero(code);

        Code = code;
        described = message is not null;
    }

    internal ForthException(Error error) : base(error.Message) {
        Code = error.Code;
        Error = error;
    }

    /// <summary>
    /// The code, as CATCH would leave it.
    /// </summary>
    public long Code { get; }

    internal Error? Error { get; }

    internal Error ToError(State state) {
        if (Error is { } error) {
            return error;
        }

        var text = described ? Message : Words.Thrown(state, Code).Text;

        return InnerException is { } inner ? new HostError(Code, text, inner) : new Error(Code, text);
    }
}
