namespace Forth;

internal class ZipEntryStream : EntryStream {
    private readonly Stream archive;
    private readonly ZipEntry entry;
    private readonly long start;
    private Window packed;
    private Inflater? inflater;
    private uint crc;

    public ZipEntryStream(Stream archive, ZipEntry entry, long start, Action check) : base(entry.Size, check) {
        this.archive = archive;
        this.entry = entry;
        this.start = start;
        (packed, inflater) = Begin();
    }

    protected override int Next(Span<byte> output) {
        var read = inflater?.Read(output) ?? packed.Read(output);

        if (read == 0) {
            throw new Corrupt($"Requires {entry.Name} to be as long as the zip file says.");
        }

        crc = Checksum.Crc32(output[..read], crc);

        return read;
    }

    protected override void Restart() {
        (packed, inflater) = Begin();
        crc = 0;
    }

    protected override void Finish() {
        Span<byte> spare = stackalloc byte[1];

        if ((inflater?.Read(spare) ?? packed.Read(spare)) > 0) {
            throw new Corrupt($"Requires {entry.Name} to be as long as the zip file says.");
        }

        if (crc != entry.Crc) {
            throw new Corrupt($"Requires {entry.Name} to match its CRC32.");
        }
    }

    private (Window, Inflater?) Begin() {
        var window = new Window(archive, start, entry.Packed, $"Requires all of {entry.Name} to be inside the zip file.");

        return (window, entry.Method == 8 ? new Inflater(window, start, Check) : null);
    }
}
