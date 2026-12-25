namespace Forth;

internal record JsonStep(string Text, string? Key, int Index) {
    public bool Every => Key is null && Index < 0;
}
