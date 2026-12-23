namespace Forth.Embedding;

/// <summary>
/// An execution token: a word that a host can run or push.
/// It belongs to the interpreter it came from, and works only there.
/// It lasts until MARKER forgets the word or the interpreter is disposed.
/// </summary>
public readonly record struct Xt {
    internal Xt(Interpreter owner, long token, string name) {
        Owner = owner;
        Token = token;
        Name = name;
    }

    /// <summary>
    /// The word's name, or an empty string for a word made by :NONAME.
    /// </summary>
    public string Name { get; }

    internal Interpreter? Owner { get; }

    internal long Token { get; }
}
