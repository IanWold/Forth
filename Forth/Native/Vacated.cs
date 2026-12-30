namespace Forth;

internal record Vacated(nint Address, string Message, TextWriter? Output, long Thrown, bool Reusable);
