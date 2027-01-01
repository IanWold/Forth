namespace Forth;

internal record Change(int Line, int Column, string Message, string Code = "format");
