namespace Forth;

internal struct PollEntry {
    public int Handle;
    public short Events;
    public short Returned;
}
