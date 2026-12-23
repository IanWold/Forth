namespace Forth;

internal record Verdict(VerdictKind Kind, string Sentence) {
    public static readonly Verdict Agreed = new(VerdictKind.Agreed, "Its stack comment agrees with its code.");
    public static readonly Verdict Unchecked = new(VerdictKind.Unchecked, "Its stack comment couldn't be checked.");
    public static readonly Verdict Uncommented = new(VerdictKind.Uncommented, "It has no stack comment.");
}
