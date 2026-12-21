namespace Forth;

public record Mark(int Start, int End, Role Role, Word? Word = null, string? Item = null);
