namespace Forth;

public class CInterface {
    public CLibrary? CLibrary { get; set; }
    public CFunction? LastFunction { get; set; }
    public Signature? LastSignature { get; set; }
    public List<Callback> Callbacks { get; } = [];
    public string LibraryError { get; set; } = "";
}
