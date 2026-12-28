namespace Forth;

internal static class Standard {
    public static readonly (string Set, string[] Words)[] Sets = [
        ("Core", ["!", "#", "#>", "#S", "'", "(", "*", "*/", "*/MOD", "+", "+!", "+LOOP", ",", "-", ".", ".\"", "/", "/MOD", "0<", "0=", "1+", "1-", "2!", "2*", "2/", "2@", "2DROP", "2DUP", "2OVER", "2SWAP", ":", ";", "<", "<#", "=", ">", ">BODY", ">IN", ">NUMBER", ">R", "?DUP", "@", "ABORT", "ABORT\"", "ABS", "ACCEPT", "ALIGN", "ALIGNED", "ALLOT", "AND", "BASE", "BEGIN", "BL", "C!", "C,", "C@", "CELL+", "CELLS", "CHAR", "CHAR+", "CHARS", "CONSTANT", "COUNT", "CR", "CREATE", "DECIMAL", "DEPTH", "DO", "DOES>", "DROP", "DUP", "ELSE", "EMIT", "ENVIRONMENT?", "EVALUATE", "EXECUTE", "EXIT", "FILL", "FIND", "FM/MOD", "HERE", "HOLD", "I", "IF", "IMMEDIATE", "INVERT", "J", "KEY", "LEAVE", "LITERAL", "LOOP", "LSHIFT", "M*", "MAX", "MIN", "MOD", "MOVE", "NEGATE", "OR", "OVER", "POSTPONE", "QUIT", "R>", "R@", "RECURSE", "REPEAT", "ROT", "RSHIFT", "S\"", "S>D", "SIGN", "SM/REM", "SOURCE", "SPACE", "SPACES", "STATE", "SWAP", "THEN", "TYPE", "U.", "U<", "UM*", "UM/MOD", "UNLOOP", "UNTIL", "VARIABLE", "WHILE", "WORD", "XOR", "[", "[']", "[CHAR]", "]"]),
        ("Core extensions", [".(", ".R", "0<>", "0>", "2>R", "2R>", "2R@", ":NONAME", "<>", "?DO", "ACTION-OF", "AGAIN", "BUFFER:", "C\"", "CASE", "COMPILE,", "DEFER", "DEFER!", "DEFER@", "ENDCASE", "ENDOF", "ERASE", "FALSE", "HEX", "HOLDS", "IS", "MARKER", "NIP", "OF", "PAD", "PARSE", "PARSE-NAME", "PICK", "REFILL", "RESTORE-INPUT", "ROLL", "S\\\"", "SAVE-INPUT", "SOURCE-ID", "TO", "TRUE", "TUCK", "U.R", "U>", "UNUSED", "VALUE", "WITHIN", "[COMPILE]", "\\"]),
        ("Block", ["BLK", "BLOCK", "BUFFER", "EVALUATE", "FLUSH", "LOAD", "SAVE-BUFFERS", "UPDATE"]),
        ("Block extensions", ["EMPTY-BUFFERS", "LIST", "REFILL", "SCR", "THRU", "\\"]),
        ("Double-Number", ["2CONSTANT", "2LITERAL", "2VARIABLE", "D+", "D-", "D.", "D.R", "D0<", "D0=", "D2*", "D2/", "D<", "D=", "D>S", "DABS", "DMAX", "DMIN", "DNEGATE", "M*/", "M+"]),
        ("Double-Number extensions", ["2ROT", "2VALUE", "DU<"]),
        ("Exception", ["CATCH", "THROW"]),
        ("Exception extensions", ["ABORT", "ABORT\""]),
        ("Facility", ["AT-XY", "KEY?", "PAGE"]),
        ("Facility extensions", ["+FIELD", "BEGIN-STRUCTURE", "CFIELD:", "EKEY", "EKEY>CHAR", "EKEY>FKEY", "EKEY?", "EMIT?", "END-STRUCTURE", "FIELD:", "K-ALT-MASK", "K-CTRL-MASK", "K-DELETE", "K-DOWN", "K-END", "K-F1", "K-F10", "K-F11", "K-F12", "K-F2", "K-F3", "K-F4", "K-F5", "K-F6", "K-F7", "K-F8", "K-F9", "K-HOME", "K-INSERT", "K-LEFT", "K-NEXT", "K-PRIOR", "K-RIGHT", "K-SHIFT-MASK", "K-UP", "MS", "TIME&DATE"]),
        ("File-Access", ["(", "BIN", "CLOSE-FILE", "CREATE-FILE", "DELETE-FILE", "FILE-POSITION", "FILE-SIZE", "INCLUDE-FILE", "INCLUDED", "OPEN-FILE", "R/O", "R/W", "READ-FILE", "READ-LINE", "REPOSITION-FILE", "RESIZE-FILE", "S\"", "SOURCE-ID", "W/O", "WRITE-FILE", "WRITE-LINE"]),
        ("File-Access extensions", ["FILE-STATUS", "FLUSH-FILE", "INCLUDE", "REFILL", "RENAME-FILE", "REQUIRE", "REQUIRED", "S\\\""]),
        ("Floating-Point", [">FLOAT", "D>F", "F!", "F*", "F+", "F-", "F/", "F0<", "F0=", "F<", "F>D", "F@", "FALIGN", "FALIGNED", "FCONSTANT", "FDEPTH", "FDROP", "FDUP", "FLITERAL", "FLOAT+", "FLOATS", "FLOOR", "FMAX", "FMIN", "FNEGATE", "FOVER", "FROT", "FROUND", "FSWAP", "FVARIABLE", "REPRESENT"]),
        ("Floating-Point extensions", ["DF!", "DF@", "DFALIGN", "DFALIGNED", "DFFIELD:", "DFLOAT+", "DFLOATS", "F**", "F.", "F>S", "FABS", "FACOS", "FACOSH", "FALOG", "FASIN", "FASINH", "FATAN", "FATAN2", "FATANH", "FCOS", "FCOSH", "FE.", "FEXP", "FEXPM1", "FFIELD:", "FLN", "FLNP1", "FLOG", "FS.", "FSIN", "FSINCOS", "FSINH", "FSQRT", "FTAN", "FTANH", "FTRUNC", "FVALUE", "F~", "PRECISION", "S>F", "SET-PRECISION", "SF!", "SF@", "SFALIGN", "SFALIGNED", "SFFIELD:", "SFLOAT+", "SFLOATS"]),
        ("Locals", ["(LOCAL)"]),
        ("Locals extensions", ["LOCALS|", "{:"]),
        ("Memory-Allocation", ["ALLOCATE", "FREE", "RESIZE"]),
        ("Programming-Tools", [".S", "?", "DUMP", "SEE", "WORDS"]),
        ("Programming-Tools extensions", [";CODE", "AHEAD", "ASSEMBLER", "BYE", "CODE", "CS-PICK", "CS-ROLL", "EDITOR", "FORGET", "N>R", "NAME>COMPILE", "NAME>INTERPRET", "NAME>STRING", "NR>", "STATE", "SYNONYM", "TRAVERSE-WORDLIST", "[DEFINED]", "[ELSE]", "[IF]", "[THEN]", "[UNDEFINED]"]),
        ("Search-Order", ["DEFINITIONS", "FIND", "FORTH-WORDLIST", "GET-CURRENT", "GET-ORDER", "SEARCH-WORDLIST", "SET-CURRENT", "SET-ORDER", "WORDLIST"]),
        ("Search-Order extensions", ["ALSO", "FORTH", "ONLY", "ORDER", "PREVIOUS"]),
        ("String", ["-TRAILING", "/STRING", "BLANK", "CMOVE", "CMOVE>", "COMPARE", "SEARCH", "SLITERAL"]),
        ("String extensions", ["REPLACES", "SUBSTITUTE", "UNESCAPE"]),
        ("Extended-Character", ["X-SIZE", "XC!+", "XC!+?", "XC,", "XC-SIZE", "XC@+", "XCHAR+", "XEMIT", "XKEY", "XKEY?"]),
        ("Extended-Character extensions", ["+X/STRING", "-TRAILING-GARBAGE", "CHAR", "EKEY>XCHAR", "PARSE", "X-WIDTH", "XC-WIDTH", "XCHAR-", "XHOLD", "X\\STRING-", "[CHAR]"]),
    ];

    private static readonly Dictionary<string, string> Owners = Owned();

    public static bool Contains(string name) =>
        Owners.ContainsKey(name);

    public static string? Set(string name) =>
        Owners.GetValueOrDefault(name);

    private static Dictionary<string, string> Owned() {
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (set, words) in Sets) {
            foreach (var word in words) {
                owners.TryAdd(word, set);
            }
        }

        return owners;
    }
}
