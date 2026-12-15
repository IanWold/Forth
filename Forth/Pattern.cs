using System.Text.RegularExpressions;

namespace Forth;

public class Pattern(string source) : Regex(source) {
    public TimeSpan Limit {
        set => internalMatchTimeout = value;
    }
}
