namespace Forth;

public record Use(int Line, int Start, int End, Word Word, bool Declares = false);
