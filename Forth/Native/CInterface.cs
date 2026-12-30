namespace Forth;

internal class CInterface {
    public List<Callback> Callbacks { get; } = [];
    public int Made { get; set; }
    public string LibraryError { get; set; } = "";
}
