namespace Forth;

public record Diagnostic(string File, int Line, int Start, int End, Severity Severity, string Message, string Code);
