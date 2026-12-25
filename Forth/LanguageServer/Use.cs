namespace Forth;

internal record Use(int Line, int Start, int End, Word Word, bool Declares = false, bool Tested = false);
