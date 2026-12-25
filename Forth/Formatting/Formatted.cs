namespace Forth;

internal record Formatted(string?[] Lines, List<Change> Changes, List<Left> Left) {
    public bool Changed =>
        Changes.Count > 0;
}
