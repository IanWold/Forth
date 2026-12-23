using System.Text.RegularExpressions;

namespace Forth;

internal class Pattern(string source) : Regex(source) {
    public TimeSpan Limit {
        set => internalMatchTimeout = value;
    }
}
