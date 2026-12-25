namespace Forth;

internal class ArchiveEntry(string name, bool folder, long time) {
    public string Name => name;
    public bool Folder => folder;
    public long Time => time;
    public long Mode { get; set; } = folder ? 0x1ED : 0x1A4;
    public long Written { get; set; }
    public long? Declared { get; set; }
    public bool Started { get; set; }
    public bool Ended { get; set; }
    public HeldBytes? Held { get; set; }
    public long Offset { get; set; }
    public uint Crc { get; set; }
    public long Packed { get; set; }
    public bool Wide { get; set; }
}
