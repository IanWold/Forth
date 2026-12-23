namespace Forth;

internal record HostError(long Code, string Text, Exception Cause) : Error(Code, Text);
