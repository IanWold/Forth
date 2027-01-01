namespace Forth;

internal static class Errors {
    public const long Abort = -1;
    public const long AbortMessage = -2;
    public const long StackUnderflow = -4;
    public const long ReturnStackOverflow = -5;
    public const long ReturnStackUnderflow = -6;
    public const long DictionaryOverflow = -8;
    public const long InvalidAddress = -9;
    public const long DivisionByZero = -10;
    public const long OutOfRange = -11;
    public const long TypeMismatch = -12;
    public const long Undefined = -13;
    public const long CompileOnly = -14;
    public const long EmptyName = -16;
    public const long PicturedOverflow = -17;
    public const long ParsedOverflow = -18;
    public const long Unsupported = -21;
    public const long ControlMismatch = -22;
    public const long InvalidArgument = -24;
    public const long LoopUnavailable = -26;
    public const long UserInterrupt = -28;
    public const long CompilerNesting = -29;
    public const long NotCreated = -31;
    public const long InvalidName = -32;
    public const long BlockRead = -33;
    public const long BlockWrite = -34;
    public const long InvalidBlock = -35;
    public const long FileError = -37;
    public const long MissingFile = -38;
    public const long EndOfFile = -39;
    public const long FloatBase = -40;
    public const long FloatDivisionByZero = -42;
    public const long FloatOutOfRange = -43;
    public const long FloatUnderflow = -45;
    public const long FloatInvalid = -46;
    public const long OrderOverflow = -49;
    public const long OrderUnderflow = -50;
    public const long Quit = -56;
    public const long Conditional = -58;
    public const long AllocateFailed = -59;
    public const long InvalidToken = -256;
    public const long Protected = -257;
    public const long Unset = -258;
    public const long InvalidEscape = -259;
    public const long NoDefinition = -260;
    public const long Deadlock = -261;
    public const long SetDirFailed = -262;
    public const long OpenDirFailed = -263;
    public const long ReadDirFailed = -264;
    public const long CloseDirFailed = -265;
    public const long MakeDirFailed = -266;
    public const long DeleteDirFailed = -267;
    public const long InvalidPattern = -268;
    public const long InvalidHandle = -269;
    public const long InvalidJson = -270;
    public const long InvalidJsonPath = -271;
    public const long JsonNotFound = -272;
    public const long InvalidEncoding = -273;
    public const long NetworkFailure = -274;
    public const long InvalidRequest = -275;
    public const long SerialFailure = -276;
    public const long NewerVersion = -277;
    public const long UnknownZone = -278;
    public const long AssertionFailed = -279;
    public const long InvalidXml = -280;
    public const long InvalidXmlPath = -281;
    public const long XmlNotFound = -282;
    public const long CopyFileFailed = -283;
    public const long DeleteTreeFailed = -284;
    public const long FileModifiedFailed = -285;
    public const long FileModeFailed = -286;
    public const long SetFileModeFailed = -287;
    public const long InvalidCompressed = -288;
    public const long InvalidArchive = -289;
    public const long CopyFidFailed = -290;
    public const long StartFailed = -291;
    public const long TimeLimit = -292;
    public const long ChannelClosed = -293;
    public const long MissingMethod = -294;
    public const long MissingFunction = -295;
    public const long NoCallbacks = -296;
    public const long LibraryTwice = -297;
    public const long MethodMismatch = -298;
    public const long Cancelled = -299;
    public const long Released = -300;
    public const long NotRegistered = -301;
    public const long NotRunning = -302;
    public const long Forgotten = -305;
    public const long UnreadableFolder = -306;
    public const long ReplaceFileFailed = -307;
    public const long ClosedOutput = -308;
    public const long DatabaseFailure = -309;
    public const long UnknownDriver = -310;
    public const long Leaving = long.MinValue;
    public const long FirstException = -2048;

    private static readonly string[] Standard = [
        "Aborted.",
        "Aborted.",
        "Stack overflow.",
        "Stack underflow.",
        "Return stack overflow.",
        "Return stack underflow.",
        "Do-loops nested too deeply during execution.",
        "Dictionary overflow.",
        "Invalid memory address.",
        "Division by zero.",
        "Result out of range.",
        "Argument type mismatch.",
        "Undefined word.",
        "Interpreting a compile-only word.",
        "Invalid FORGET.",
        "Attempt to use zero-length string as a name.",
        "Pictured numeric output string overflow.",
        "Parsed string overflow.",
        "Definition name too long.",
        "Write to a read-only location.",
        "Unsupported operation.",
        "Control structure mismatch.",
        "Address alignment exception.",
        "Invalid numeric argument.",
        "Return stack imbalance.",
        "Loop parameters unavailable.",
        "Invalid recursion.",
        "User interrupt.",
        "Compiler nesting.",
        "Obsolescent feature.",
        ">body used on non-created definition.",
        "Invalid name argument.",
        "Block read exception.",
        "Block write exception.",
        "Invalid block number.",
        "Invalid file position.",
        "File I/O exception.",
        "Non-existent file.",
        "Unexpected end of file.",
        "Invalid base for floating point conversion.",
        "Loss of precision.",
        "Floating-point divide by zero.",
        "Floating-point result out of range.",
        "Floating-point stack overflow.",
        "Floating-point stack underflow.",
        "Floating-point invalid argument.",
        "Compilation word list deleted.",
        "Invalid postpone.",
        "Search-order overflow.",
        "Search-order underflow.",
        "Compilation word list changed.",
        "Control-flow stack overflow.",
        "Exception stack overflow.",
        "Floating-point underflow.",
        "Floating-point unidentified fault.",
        "quit.",
        "Exception in sending or receiving a character.",
        "[if], [else], or [then] exception.",
        "allocate failed.",
        "free failed.",
        "resize failed.",
        "close-file failed.",
        "create-file failed.",
        "delete-file failed.",
        "file-position failed.",
        "file-size failed.",
        "file-status failed.",
        "flush-file failed.",
        "open-file failed.",
        "read-file failed.",
        "read-line failed.",
        "rename-file failed.",
        "reposition-file failed.",
        "resize-file failed.",
        "write-file failed.",
        "write-line failed.",
        "Malformed xchar.",
        "substitute failed.",
        "replaces failed.",
    ];

    private static readonly string[] Extended = [
        "Invalid execution token.",
        "Cannot redefine that word.",
        "Requires an action set with is.",
        "Invalid escape.",
        "Requires a definition.",
        "No other task can run.",
        "set-dir failed.",
        "open-dir failed.",
        "read-dir failed.",
        "close-dir failed.",
        "make-dir failed.",
        "delete-dir failed.",
        "Invalid pattern.",
        "Invalid handle.",
        "Invalid JSON.",
        "Invalid JSON path.",
        "JSON value not found.",
        "Invalid encoding.",
        "Network failure.",
        "Invalid request.",
        "Serial port failure.",
        "Requires a newer Ian's Forth.",
        "Unknown time zone.",
        "Assertion failed.",
        "Invalid XML.",
        "Invalid XML path.",
        "XML value not found.",
        "copy-file failed.",
        "delete-tree failed.",
        "file-modified failed.",
        "file-mode failed.",
        "set-file-mode failed.",
        "Invalid compressed data.",
        "Invalid archive.",
        "copy-fid failed.",
        "Unable to start a program.",
        "Time limit reached.",
        "Channel closed.",
        "Missing method.",
        "C function not found.",
        "No callbacks left.",
        "Library loaded twice.",
        "Method disagrees with its selector.",
        "Task cancelled.",
        "Registration already released.",
        "Registration not in this scope.",
        "Task isn't running.",
    ];

    public static Error Thrown(long code) =>
        new(code, code switch {
            < 0 and >= -79 => Standard[-code - 1],
            <= InvalidToken when InvalidToken - code < Extended.Length => Extended[InvalidToken - code],
            Forgotten => "Word forgotten.",
            UnreadableFolder => "Unable to read a folder.",
            ReplaceFileFailed => "replace-file failed.",
            ClosedOutput => "Standard output closed.",
            DatabaseFailure => "Database failure.",
            UnknownDriver => "Unknown database driver.",
            _ => $"Uncaught exception {code}.",
        });

    public static Error Overflow() =>
        Thrown(ReturnStackOverflow);

    public static Error Underflow(int count) =>
        new(StackUnderflow, Requires(count, "the stack"));

    public static Error FloatsUnderflow(int count) =>
        new(FloatUnderflow, Requires(count, "the float stack"));

    public static Error BigsUnderflow(int count) =>
        new(StackUnderflow, Requires(count, "the big-integer stack"));

    public static Error ReturnUnderflow(int count) =>
        new(ReturnStackUnderflow, Requires(count, "the return stack"));

    public static Error Argument(string message) =>
        new(InvalidArgument, message);

    public static Error Address() =>
        new(InvalidAddress, "Invalid address.");

    public static Error Range() =>
        new(InvalidAddress, "Invalid address range.");

    public static Error Radix() =>
        new(InvalidArgument, "Invalid base.");

    public static Error Mismatch(string message) =>
        new(ControlMismatch, message);

    public static Error Unknown(ReadOnlySpan<char> name) =>
        new(Undefined, Unrecognized($"Unable to recognize {name}.", name.ToString())) { Unknown = name.ToString() };

    public static string Unrecognized(string text, string name) =>
        Words.Whereabouts(name) is { } where ? $"{text} {where}" : text;

    public static Error Token() =>
        new(InvalidToken, "Invalid execution token.");

    public static Error Name() =>
        new(EmptyName, "Requires a name.");

    public static Error TooLong(long most = Memory.Limit) =>
        new(AllocateFailed, $"Requires a string of at most {most} characters.");

    public static Error OutOfMemory() =>
        new(AllocateFailed, "Out of memory.");

    public static Error Inspecting() =>
        new(Unsupported, "Not done while inspecting a program, since inspecting never runs it.");

    public static Error NoBlocks() =>
        new(AllocateFailed, "Requires a free block of memory, but every block is in use.");

    public static Error Unallocated(long size) =>
        size is < 0 or > Memory.Limit
        ? new(AllocateFailed, $"Requires a size from 0 to {Memory.Limit} cells, not {size}.")
        : NoBlocks();

    public static Error NotFound(long code, string what, string name) =>
        new(code, $"{what} not found: {name}");

    public static Error Unable(long code, string doing, Exception exception) =>
        new(code, Own(exception) ? exception.Message : $"Unable to {doing}: {Sentence(exception.Message)}");

    public static bool Own(Exception exception) =>
        exception.Message.StartsWith("Requires ", StringComparison.Ordinal);

    public static string Sentence(string text) =>
        text.EndsWith('.') ? text : $"{text}.";

    public static string Fid(long id) => id switch {
        State.StandardInput => "stdin",
        State.StandardOutput => "stdout",
        State.StandardError => "stderr",
        _ => $"file id {id}",
    };

    public static Error Unreadable(long code, long id, Fid file) =>
        new(
            code,
            file.CanWrite
            ? $"Requires a file id that reads, but {Fid(id)} only writes."
            : $"Requires a file id that reads, not {Fid(id)}."
        );

    public static Error Unwritable(long code, long id, Fid file) =>
        new(
            code,
            file.CanRead
            ? $"Requires a file id that writes, but {Fid(id)} only reads."
            : $"Requires a file id that writes, not {Fid(id)}."
        );

    private static string Requires(int count, string where) =>
        count == 1 ? $"Requires 1 value on {where}." : $"Requires {count} values on {where}.";
}
