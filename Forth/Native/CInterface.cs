namespace Forth;

internal class CInterface {
    public List<Callback> Callbacks { get; } = [];
    public string LibraryError { get; set; } = "";
}
