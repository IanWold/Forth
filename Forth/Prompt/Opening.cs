namespace Forth;

internal record Opening(string Opener, Role Role, string Closer, int Line, int Column, int Depth = 0, bool Skipping = false, bool ToElse = false);
