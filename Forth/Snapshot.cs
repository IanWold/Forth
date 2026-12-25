namespace Forth;

internal record Snapshot(int Here, Word? Latest, int WordListCount, int[] Counts, WordList[] Order, WordList Current, int Included, int Interfaces, int Implementations, int Callbacks, int Tokens);
