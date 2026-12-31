namespace Forth;

internal record Diagnostic(string File, int Line, int Start, int End, Severity Severity, string Message, string Code, string? Unloaded = null);
