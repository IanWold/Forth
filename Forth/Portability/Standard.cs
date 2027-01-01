namespace Forth;

internal static class Standard {
    public static readonly (string Set, string[] Words)[] Sets = [
        ("Core", ["!", "#", "#>", "#s", "'", "(", "*", "*/", "*/mod", "+", "+!", "+loop", ",", "-", ".", ".\"", "/", "/mod", "0<", "0=", "1+", "1-", "2!", "2*", "2/", "2@", "2drop", "2dup", "2over", "2swap", ":", ";", "<", "<#", "=", ">", ">body", ">in", ">number", ">r", "?dup", "@", "abort", "abort\"", "abs", "accept", "align", "aligned", "allot", "and", "base", "begin", "bl", "c!", "c,", "c@", "cell+", "cells", "char", "char+", "chars", "constant", "count", "cr", "create", "decimal", "depth", "do", "does>", "drop", "dup", "else", "emit", "environment?", "evaluate", "execute", "exit", "fill", "find", "fm/mod", "here", "hold", "i", "if", "immediate", "invert", "j", "key", "leave", "literal", "loop", "lshift", "m*", "max", "min", "mod", "move", "negate", "or", "over", "postpone", "quit", "r>", "r@", "recurse", "repeat", "rot", "rshift", "s\"", "s>d", "sign", "sm/rem", "source", "space", "spaces", "state", "swap", "then", "type", "u.", "u<", "um*", "um/mod", "unloop", "until", "variable", "while", "word", "xor", "[", "[']", "[char]", "]"]),
        ("Core extensions", [".(", ".r", "0<>", "0>", "2>r", "2r>", "2r@", ":noname", "<>", "?do", "action-of", "again", "buffer:", "c\"", "case", "compile,", "defer", "defer!", "defer@", "endcase", "endof", "erase", "false", "hex", "holds", "is", "marker", "nip", "of", "pad", "parse", "parse-name", "pick", "refill", "restore-input", "roll", "s\\\"", "save-input", "source-id", "to", "true", "tuck", "u.r", "u>", "unused", "value", "within", "[compile]", "\\"]),
        ("Block", ["blk", "block", "buffer", "evaluate", "flush", "load", "save-buffers", "update"]),
        ("Block extensions", ["empty-buffers", "list", "refill", "scr", "thru", "\\"]),
        ("Double-Number", ["2constant", "2literal", "2variable", "d+", "d-", "d.", "d.r", "d0<", "d0=", "d2*", "d2/", "d<", "d=", "d>s", "dabs", "dmax", "dmin", "dnegate", "m*/", "m+"]),
        ("Double-Number extensions", ["2rot", "2value", "du<"]),
        ("Exception", ["catch", "throw"]),
        ("Exception extensions", ["abort", "abort\""]),
        ("Facility", ["at-xy", "key?", "page"]),
        ("Facility extensions", ["+field", "begin-structure", "cfield:", "ekey", "ekey>char", "ekey>fkey", "ekey?", "emit?", "end-structure", "field:", "k-alt-mask", "k-ctrl-mask", "k-delete", "k-down", "k-end", "k-f1", "k-f10", "k-f11", "k-f12", "k-f2", "k-f3", "k-f4", "k-f5", "k-f6", "k-f7", "k-f8", "k-f9", "k-home", "k-insert", "k-left", "k-next", "k-prior", "k-right", "k-shift-mask", "k-up", "ms", "time&date"]),
        ("File-Access", ["(", "bin", "close-file", "create-file", "delete-file", "file-position", "file-size", "include-file", "included", "open-file", "r/o", "r/w", "read-file", "read-line", "reposition-file", "resize-file", "s\"", "source-id", "w/o", "write-file", "write-line"]),
        ("File-Access extensions", ["file-status", "flush-file", "include", "refill", "rename-file", "require", "required", "s\\\""]),
        ("Floating-Point", [">float", "d>f", "f!", "f*", "f+", "f-", "f/", "f0<", "f0=", "f<", "f>d", "f@", "falign", "faligned", "fconstant", "fdepth", "fdrop", "fdup", "fliteral", "float+", "floats", "floor", "fmax", "fmin", "fnegate", "fover", "frot", "fround", "fswap", "fvariable", "represent"]),
        ("Floating-Point extensions", ["df!", "df@", "dfalign", "dfaligned", "dffield:", "dfloat+", "dfloats", "f**", "f.", "f>s", "fabs", "facos", "facosh", "falog", "fasin", "fasinh", "fatan", "fatan2", "fatanh", "fcos", "fcosh", "fe.", "fexp", "fexpm1", "ffield:", "fln", "flnp1", "flog", "fs.", "fsin", "fsincos", "fsinh", "fsqrt", "ftan", "ftanh", "ftrunc", "fvalue", "f~", "precision", "s>f", "set-precision", "sf!", "sf@", "sfalign", "sfaligned", "sffield:", "sfloat+", "sfloats"]),
        ("Locals", ["(local)"]),
        ("Locals extensions", ["locals|", "{:"]),
        ("Memory-Allocation", ["allocate", "free", "resize"]),
        ("Programming-Tools", [".s", "?", "dump", "see", "words"]),
        ("Programming-Tools extensions", [";code", "ahead", "assembler", "bye", "code", "cs-pick", "cs-roll", "editor", "forget", "n>r", "name>compile", "name>interpret", "name>string", "nr>", "state", "synonym", "traverse-wordlist", "[defined]", "[else]", "[if]", "[then]", "[undefined]"]),
        ("Search-Order", ["definitions", "find", "forth-wordlist", "get-current", "get-order", "search-wordlist", "set-current", "set-order", "wordlist"]),
        ("Search-Order extensions", ["also", "forth", "only", "order", "previous"]),
        ("String", ["-trailing", "/string", "blank", "cmove", "cmove>", "compare", "search", "sliteral"]),
        ("String extensions", ["replaces", "substitute", "unescape"]),
        ("Extended-Character", ["x-size", "xc!+", "xc!+?", "xc,", "xc-size", "xc@+", "xchar+", "xemit", "xkey", "xkey?"]),
        ("Extended-Character extensions", ["+x/string", "-trailing-garbage", "char", "ekey>xchar", "parse", "x-width", "xc-width", "xchar-", "xhold", "x\\string-", "[char]"]),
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
