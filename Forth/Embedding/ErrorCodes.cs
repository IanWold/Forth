namespace Forth.Embedding;

/// <summary>
/// The error codes a host meets most often, as CATCH leaves them.
/// Codes -1 to -79 are the Forth 2012 standard's, and codes -256 to -308 are Ian's Forth's own.
/// </summary>
public static class ErrorCodes {
    /// <summary>
    /// ABORT, or ABORT" with its message.
    /// </summary>
    public const long Abort = -1;

    /// <summary>
    /// A word needed more values than the stack held.
    /// </summary>
    public const long StackUnderflow = -4;

    /// <summary>
    /// An address outside the interpreter's memory.
    /// </summary>
    public const long InvalidAddress = -9;

    /// <summary>
    /// A name the search order doesn't find.
    /// </summary>
    public const long Undefined = -13;

    /// <summary>
    /// Something unsupported, and also any .NET exception from a C# word other than <see cref="ForthException"/>.
    /// </summary>
    public const long Unsupported = -21;

    /// <summary>
    /// An argument out of its range, such as a cell that isn't a character.
    /// </summary>
    public const long InvalidArgument = -24;

    /// <summary>
    /// The call was cancelled, by <see cref="Interpreter.Cancel"/>, its cancellation token or Ctrl+C.
    /// </summary>
    public const long UserInterrupt = -28;

    /// <summary>
    /// A word needed more values than the float stack held.
    /// </summary>
    public const long FloatStackUnderflow = -45;

    /// <summary>
    /// A number that isn't an execution token.
    /// </summary>
    public const long InvalidToken = -256;

    /// <summary>
    /// Every task is waiting for another, so none can run.
    /// </summary>
    public const long Deadlock = -261;

    /// <summary>
    /// TIMEOUT-EXECUTE's time ran out.
    /// </summary>
    public const long TimeLimit = -292;

    /// <summary>
    /// KILL, or Dispose, cancelled a task.
    /// </summary>
    public const long Cancelled = -299;

    /// <summary>
    /// An execution token whose word MARKER has forgotten.
    /// </summary>
    public const long Forgotten = -305;

    /// <summary>
    /// The first code that EXCEPTION and <see cref="Interpreter.Exception"/> make.
    /// Later ones count down from it.
    /// </summary>
    public const long FirstException = -2048;
}
