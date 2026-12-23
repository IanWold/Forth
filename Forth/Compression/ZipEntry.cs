namespace Forth;

internal class ZipEntry(string name, long offset, long packed, long size, uint crc, int method, int flags) {
    public string Name => name;
    public long Offset => offset;
    public long Packed => packed;
    public long Size => size;
    public uint Crc => crc;
    public int Method => method;
    public int Flags => flags;
}
