namespace Forth;

internal class Corrupt(string message) : IOException(message);
