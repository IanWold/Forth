namespace Forth;

internal class StringSource : Source {
    public StringSource(string text, long address) {
        Address = address;
        Load(text);
    }

    public long Address { get; }
    public override long Id => -1;
}
