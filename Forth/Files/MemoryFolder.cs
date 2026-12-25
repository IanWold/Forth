namespace Forth;

internal class MemoryFolder(long modified) {
    public long Modified { get; set; } = modified;

    public long Mode { get; set; } = 0x1ED;
}
