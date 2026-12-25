using System.Buffers.Binary;
using System.Text;

namespace Forth;

internal class ZipWritingSystem : WritingSystem {
    private const uint Most = uint.MaxValue;
    private const long Earliest = 315532800;
    private const long Latest = 4354819198;

    private readonly Deflater deflater;
    private readonly List<ArchiveEntry> written = [];
    private ArchiveEntry? current;

    public ZipWritingSystem(State state, Fid file) : base(state, file, "zip file", "ZIP-SYSTEM", "CREATE-ZIP-SYSTEM") =>
        deflater = new Deflater(Pack);

    protected override void Start(ArchiveEntry entry) {
        deflater.Reset();
        current = entry;
        written.Add(entry);
    }

    protected override void Store(ArchiveEntry entry, ReadOnlySpan<byte> bytes) {
        Begin(entry);

        entry.Crc = Checksum.Crc32(bytes, entry.Crc);
        deflater.Write(bytes);
    }

    protected override void End(ArchiveEntry entry) {
        Begin(entry);
        deflater.Finish();

        entry.Wide |= entry.Packed >= Most || entry.Written >= Most;

        Span<byte> descriptor = stackalloc byte[24];

        BinaryPrimitives.WriteUInt32LittleEndian(descriptor, 0x08074B50);
        BinaryPrimitives.WriteUInt32LittleEndian(descriptor[4..], entry.Crc);

        if (entry.Wide) {
            BinaryPrimitives.WriteInt64LittleEndian(descriptor[8..], entry.Packed);
            BinaryPrimitives.WriteInt64LittleEndian(descriptor[16..], entry.Written);
        }
        else {
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor[8..], (uint)entry.Packed);
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor[12..], (uint)entry.Written);
        }

        current = null;
        Put(descriptor[..(entry.Wide ? 24 : 16)]);
    }

    protected override void Add(ArchiveEntry folder) {
        written.Add(folder);
        Begin(folder);
    }

    protected override void Complete() {
        var start = Offset;

        foreach (var entry in written) {
            Central(entry);
        }

        var size = Offset - start;
        long count = written.Count;

        if (count >= ushort.MaxValue || size >= Most || start >= Most) {
            var end = Offset;
            Span<byte> records = stackalloc byte[76];

            BinaryPrimitives.WriteUInt32LittleEndian(records, 0x06064B50);
            BinaryPrimitives.WriteInt64LittleEndian(records[4..], 44);
            BinaryPrimitives.WriteUInt16LittleEndian(records[12..], 45);
            BinaryPrimitives.WriteUInt16LittleEndian(records[14..], 45);
            BinaryPrimitives.WriteInt64LittleEndian(records[24..], count);
            BinaryPrimitives.WriteInt64LittleEndian(records[32..], count);
            BinaryPrimitives.WriteInt64LittleEndian(records[40..], size);
            BinaryPrimitives.WriteInt64LittleEndian(records[48..], start);
            BinaryPrimitives.WriteUInt32LittleEndian(records[56..], 0x07064B50);
            BinaryPrimitives.WriteInt64LittleEndian(records[64..], end);
            BinaryPrimitives.WriteUInt32LittleEndian(records[72..], 1);

            Put(records);

            count = ushort.MaxValue;
            size = Most;
            start = Most;
        }

        Span<byte> last = stackalloc byte[22];

        BinaryPrimitives.WriteUInt32LittleEndian(last, 0x06054B50);
        BinaryPrimitives.WriteUInt16LittleEndian(last[8..], (ushort)count);
        BinaryPrimitives.WriteUInt16LittleEndian(last[10..], (ushort)count);
        BinaryPrimitives.WriteUInt32LittleEndian(last[12..], (uint)size);
        BinaryPrimitives.WriteUInt32LittleEndian(last[16..], (uint)start);

        Put(last);
    }

    protected override bool Changeable(ArchiveEntry entry) => !Finished;

    private void Pack(ReadOnlySpan<byte> bytes) {
        Put(bytes);
        current!.Packed += bytes.Length;
    }

    private void Begin(ArchiveEntry entry) {
        if (entry.Started) {
            return;
        }

        entry.Started = true;
        entry.Offset = Offset;
        entry.Wide = entry.Declared >= Most;

        var name = Name(entry);
        var header = new byte[30 + name.Length + (entry.Wide ? 20 : 0) + (Stamped(entry) ? 9 : 0)];
        var span = header.AsSpan();

        BinaryPrimitives.WriteUInt32LittleEndian(span, 0x04034B50);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], (ushort)(entry.Wide ? 45 : 20));
        BinaryPrimitives.WriteUInt16LittleEndian(span[6..], (ushort)(entry.Folder ? 0x800 : 0x808));
        BinaryPrimitives.WriteUInt16LittleEndian(span[8..], (ushort)(entry.Folder ? 0 : 8));
        Dos(entry.Time, span[10..]);

        if (entry.Wide) {
            BinaryPrimitives.WriteUInt32LittleEndian(span[18..], Most);
            BinaryPrimitives.WriteUInt32LittleEndian(span[22..], Most);
        }

        BinaryPrimitives.WriteUInt16LittleEndian(span[26..], (ushort)name.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(span[28..], (ushort)(header.Length - 30 - name.Length));
        name.CopyTo(span[30..]);

        var extra = span[(30 + name.Length)..];

        if (entry.Wide) {
            BinaryPrimitives.WriteUInt16LittleEndian(extra, 1);
            BinaryPrimitives.WriteUInt16LittleEndian(extra[2..], 16);
            extra = extra[20..];
        }

        if (Stamped(entry)) {
            Stamp(entry, extra);
        }

        Put(header);
    }

    private void Central(ArchiveEntry entry) {
        var name = Name(entry);
        var unpacked = entry.Written >= Most;
        var packed = entry.Packed >= Most;
        var far = entry.Offset >= Most;
        var wide = (unpacked ? 8 : 0) + (packed ? 8 : 0) + (far ? 8 : 0);
        var zip64 = entry.Wide || wide > 0;
        var header = new byte[46 + name.Length + (wide > 0 ? 4 + wide : 0) + (Stamped(entry) ? 9 : 0)];
        var span = header.AsSpan();
        var type = entry.Folder ? 0x4000L : 0x8000L;

        BinaryPrimitives.WriteUInt32LittleEndian(span, 0x02014B50);
        BinaryPrimitives.WriteUInt16LittleEndian(span[4..], (ushort)(zip64 ? 0x32D : 0x314));
        BinaryPrimitives.WriteUInt16LittleEndian(span[6..], (ushort)(zip64 ? 45 : 20));
        BinaryPrimitives.WriteUInt16LittleEndian(span[8..], (ushort)(entry.Folder ? 0x800 : 0x808));
        BinaryPrimitives.WriteUInt16LittleEndian(span[10..], (ushort)(entry.Folder ? 0 : 8));
        Dos(entry.Time, span[12..]);
        BinaryPrimitives.WriteUInt32LittleEndian(span[16..], entry.Crc);
        BinaryPrimitives.WriteUInt32LittleEndian(span[20..], packed ? Most : (uint)entry.Packed);
        BinaryPrimitives.WriteUInt32LittleEndian(span[24..], unpacked ? Most : (uint)entry.Written);
        BinaryPrimitives.WriteUInt16LittleEndian(span[28..], (ushort)name.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(span[30..], (ushort)(header.Length - 46 - name.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(span[38..], (uint)((type | entry.Mode) << 16 | (entry.Folder ? 0x10L : 0L)));
        BinaryPrimitives.WriteUInt32LittleEndian(span[42..], far ? Most : (uint)entry.Offset);
        name.CopyTo(span[46..]);

        var extra = span[(46 + name.Length)..];

        if (wide > 0) {
            BinaryPrimitives.WriteUInt16LittleEndian(extra, 1);
            BinaryPrimitives.WriteUInt16LittleEndian(extra[2..], (ushort)wide);
            extra = extra[4..];

            if (unpacked) {
                BinaryPrimitives.WriteInt64LittleEndian(extra, entry.Written);
                extra = extra[8..];
            }

            if (packed) {
                BinaryPrimitives.WriteInt64LittleEndian(extra, entry.Packed);
                extra = extra[8..];
            }

            if (far) {
                BinaryPrimitives.WriteInt64LittleEndian(extra, entry.Offset);
                extra = extra[8..];
            }
        }

        if (Stamped(entry)) {
            Stamp(entry, extra);
        }

        Put(header);
    }

    private static byte[] Name(ArchiveEntry entry) =>
        Encoding.UTF8.GetBytes(entry.Folder ? $"{entry.Name}/" : entry.Name);

    private static bool Stamped(ArchiveEntry entry) =>
        entry.Time is >= 0 and <= Most;

    private static void Stamp(ArchiveEntry entry, Span<byte> extra) {
        BinaryPrimitives.WriteUInt16LittleEndian(extra, 0x5455);
        BinaryPrimitives.WriteUInt16LittleEndian(extra[2..], 5);
        extra[4] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(extra[5..], (uint)entry.Time);
    }

    private static void Dos(long seconds, Span<byte> field) {
        var time = DateTime.UnixEpoch.AddSeconds(Math.Clamp(seconds, Earliest, Latest));

        BinaryPrimitives.WriteUInt16LittleEndian(field, (ushort)(time.Hour << 11 | time.Minute << 5 | time.Second / 2));
        BinaryPrimitives.WriteUInt16LittleEndian(field[2..], (ushort)((time.Year - 1980) << 9 | time.Month << 5 | time.Day));
    }
}
