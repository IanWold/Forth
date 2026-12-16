using System.Buffers.Binary;
using System.Text;

namespace Forth;

public class ZipEntry(string name, long offset, long packed, long size, uint crc, int method, int flags) {
    public string Name => name;
    public long Offset => offset;
    public long Packed => packed;
    public long Size => size;
    public uint Crc => crc;
    public int Method => method;
    public int Flags => flags;
}

public static class Zip {
    private const string Cp437 = "ÇüéâäàåçêëèïîìÄÅÉæÆôöòûùÿÖÜ¢£¥₧ƒáíóúñÑªº¿⌐¬½¼¡«»░▒▓│┤╡╢╖╕╣║╗╝╜╛┐└┴┬├─┼╞╟╚╔╩╦╠═╬╧╨╤╥╙╘╒╓╫╪┘┌█▄▌▐▀αßΓπΣσµτΦΘΩδ∞φε∩≡±≥≤⌠⌡÷≈°∙·√ⁿ²■ ";

    public static List<ZipEntry> Entries(Stream file) {
        var length = file.Length;

        if (length < 22) {
            throw Invalid("Requires a zip file, which ends with a list of the files in it.");
        }

        var tail = new byte[(int)Math.Min(length, 22 + 65535 + 20)];

        file.Position = length - tail.Length;
        file.ReadExactly(tail);

        var end = tail.Length - 22;

        while (end >= 0 && BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end)) != 0x06054B50) {
            end--;
        }

        if (end < 0) {
            throw Invalid("Requires a zip file, which ends with a list of the files in it.");
        }

        long count = BinaryPrimitives.ReadUInt16LittleEndian(tail.AsSpan(end + 10));
        long size = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end + 12));
        long offset = BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end + 16));

        if ((count == 0xFFFF || size == 0xFFFFFFFF || offset == 0xFFFFFFFF) && end >= 20 && BinaryPrimitives.ReadUInt32LittleEndian(tail.AsSpan(end - 20)) == 0x07064B50) {
            var record = new byte[56];
            var at = BinaryPrimitives.ReadInt64LittleEndian(tail.AsSpan(end - 12));

            if (at < 0 || at + record.Length > length) {
                throw Invalid("Requires a Zip64 record inside the file.");
            }

            file.Position = at;
            file.ReadExactly(record);

            if (BinaryPrimitives.ReadUInt32LittleEndian(record) != 0x06064B50) {
                throw Invalid("Requires a Zip64 record where the zip file says it is.");
            }

            count = BinaryPrimitives.ReadInt64LittleEndian(record.AsSpan(32));
            size = BinaryPrimitives.ReadInt64LittleEndian(record.AsSpan(40));
            offset = BinaryPrimitives.ReadInt64LittleEndian(record.AsSpan(48));
        }

        if (offset < 0 || size < 0 || size > int.MaxValue || offset + size > length || count < 0 || count > size / 46) {
            throw Invalid("Requires a list of files inside the zip file.");
        }

        var list = new byte[size];

        file.Position = offset;
        file.ReadExactly(list);

        var entries = new List<ZipEntry>((int)count);
        var p = 0;

        for (var i = 0L; i < count; i++) {
            var entry = list.AsSpan(p);

            if (entry.Length < 46 || BinaryPrimitives.ReadUInt32LittleEndian(entry) != 0x02014B50) {
                throw Invalid("Requires each file in the list to start where the one before it ends.");
            }

            var flags = BinaryPrimitives.ReadUInt16LittleEndian(entry[8..]);
            var method = BinaryPrimitives.ReadUInt16LittleEndian(entry[10..]);
            var crc = BinaryPrimitives.ReadUInt32LittleEndian(entry[16..]);
            long packed = BinaryPrimitives.ReadUInt32LittleEndian(entry[20..]);
            long unpacked = BinaryPrimitives.ReadUInt32LittleEndian(entry[24..]);
            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(entry[28..]);
            var extraLength = BinaryPrimitives.ReadUInt16LittleEndian(entry[30..]);
            var commentLength = BinaryPrimitives.ReadUInt16LittleEndian(entry[32..]);
            long local = BinaryPrimitives.ReadUInt32LittleEndian(entry[42..]);

            if (46 + nameLength + extraLength + commentLength > entry.Length) {
                throw Invalid("Requires each file's name to fit in the list.");
            }

            var name = entry.Slice(46, nameLength);
            var extra = entry.Slice(46 + nameLength, extraLength);

            while (extra.Length >= 4) {
                var id = BinaryPrimitives.ReadUInt16LittleEndian(extra);
                var fieldLength = BinaryPrimitives.ReadUInt16LittleEndian(extra[2..]);
                var field = extra.Slice(4, Math.Min(fieldLength, extra.Length - 4));

                if (id == 1) {
                    if (unpacked == 0xFFFFFFFF && field.Length >= 8) {
                        unpacked = BinaryPrimitives.ReadInt64LittleEndian(field);
                        field = field[8..];
                    }

                    if (packed == 0xFFFFFFFF && field.Length >= 8) {
                        packed = BinaryPrimitives.ReadInt64LittleEndian(field);
                        field = field[8..];
                    }

                    if (local == 0xFFFFFFFF && field.Length >= 8) {
                        local = BinaryPrimitives.ReadInt64LittleEndian(field);
                    }
                }

                extra = extra[Math.Min(extra.Length, 4 + fieldLength)..];
            }

            entries.Add(new ZipEntry(Name(name, (flags & 0x800) != 0), local, packed, unpacked, crc, method, flags));
            p += 46 + nameLength + extraLength + commentLength;
        }

        return entries;
    }

    public static byte[] Extract(Stream file, ZipEntry entry, int limit) {
        if ((entry.Flags & 1) != 0) {
            throw new NotSupportedException($"Requires a zip file without encryption, but {entry.Name} is encrypted.");
        }

        if (entry.Method is not (0 or 8)) {
            throw new NotSupportedException($"Requires files that are stored or compressed with deflate, but {entry.Name} uses compression method {entry.Method}.");
        }

        if (entry.Size > limit) {
            throw new InsufficientMemoryException($"Requires a file of at most {limit} bytes, but {entry.Name} has {entry.Size}.");
        }

        var header = new byte[30];

        if (entry.Offset < 0 || entry.Offset + header.Length > file.Length) {
            throw Invalid($"Requires {entry.Name} to be inside the zip file.");
        }

        file.Position = entry.Offset;
        file.ReadExactly(header);

        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != 0x04034B50) {
            throw Invalid($"Requires {entry.Name} to be where the list of files says it is.");
        }

        var start = entry.Offset + 30 + BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(26)) + BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(28));

        if (start + entry.Packed > file.Length || entry.Packed < 0) {
            throw Invalid($"Requires all of {entry.Name} to be inside the zip file.");
        }

        file.Position = start;

        var data = new byte[entry.Size];
        var spare = new byte[1];

        if (entry.Method == 0) {
            if (entry.Packed != entry.Size) {
                throw Invalid($"Requires {entry.Name} to be as long as the zip file says.");
            }

            file.ReadExactly(data);
        }
        else {
            var inflater = new Inflater(file);
            var read = 0;

            while (read < data.Length && inflater.Read(data.AsSpan(read)) is var got and > 0) {
                read += got;
            }

            if (read < data.Length || inflater.Read(spare) > 0) {
                throw Invalid($"Requires {entry.Name} to be as long as the zip file says.");
            }
        }

        if (Checksum.Crc32(data) != entry.Crc) {
            throw Invalid($"Requires {entry.Name} to match its CRC32.");
        }

        return data;
    }

    private static string Name(ReadOnlySpan<byte> bytes, bool utf8) {
        if (utf8 || !bytes.ContainsAnyInRange((byte)0x80, (byte)0xFF)) {
            return Encoding.UTF8.GetString(bytes);
        }

        var name = new StringBuilder(bytes.Length);

        foreach (var value in bytes) {
            name.Append(value < 0x80 ? (char)value : Cp437[value - 0x80]);
        }

        return name.ToString();
    }

    private static Corrupt Invalid(string message) =>
        new(message);
}

public class TarReader(Stream input) {
    private readonly byte[] header = new byte[512];
    private long skip;
    private long left;

    public string Name { get; private set; } = "";
    public long Size { get; private set; }
    public bool IsFile { get; private set; }

    public static Stream Open(string path) {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        Span<byte> magic = stackalloc byte[2];
        var gzipped = file.ReadAtLeast(magic, 2, throwOnEndOfStream: false) == 2 && magic[0] == 0x1F && magic[1] == 0x8B;

        file.Position = 0;

        return gzipped ? new GunzipStream(file) : file;
    }

    public bool Next() {
        string? longName = null;
        long? longSize = null;

        while (true) {
            Skip(skip + left);
            skip = left = 0;

            var read = input.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);

            if (read == 0 || read == header.Length && !header.AsSpan().ContainsAnyExcept((byte)0)) {
                return false;
            }

            if (read < header.Length) {
                throw Invalid("Requires a tar file that doesn't end in the middle of a header.");
            }

            var sum = 0L;

            for (var i = 0; i < header.Length; i++) {
                sum += i is >= 148 and < 156 ? ' ' : header[i];
            }

            if (Number(header.AsSpan(148, 8)) != sum) {
                throw Invalid("Requires a tar file whose headers match their checksums.");
            }

            var type = (char)header[156];
            var size = longSize ?? Number(header.AsSpan(124, 12));

            if (size < 0) {
                throw Invalid("Requires a tar file whose sizes aren't negative.");
            }

            left = size;
            skip = (512 - size % 512) % 512;

            switch (type) {
                case 'L' or 'x' when size > 1 << 20:
                    throw Invalid("Requires a tar file whose long names and extended headers are at most 1 MB.");

                case 'L':
                    longName = Text(Data(size));
                    continue;

                case 'x':
                    foreach (var (key, value) in Records(Text(Data(size)))) {
                        if (key == "path") {
                            longName = value;
                        }
                        else if (key == "size" && long.TryParse(value, out var bigSize)) {
                            longSize = bigSize;
                        }
                    }

                    continue;

                case 'g' or 'K':
                    continue;
            }

            var name = longName ?? Text(header.AsSpan(0, 100));

            if (longName is null && header.AsSpan(257, 6).SequenceEqual("ustar\0"u8) && header[345] != 0) {
                name = $"{Text(header.AsSpan(345, 155))}/{name}";
            }

            while (name.StartsWith("./", StringComparison.Ordinal)) {
                name = name[2..];
            }

            Name = name;
            Size = size;
            IsFile = type is '0' or '\0' or '7';

            return true;
        }
    }

    public byte[] Data(long size) {
        if (size > left) {
            throw Invalid("Requires a tar file whose entries are as long as their headers say.");
        }

        var data = new byte[size];

        if (input.ReadAtLeast(data, data.Length, throwOnEndOfStream: false) < data.Length) {
            throw Invalid("Requires a tar file that doesn't end in the middle of a file.");
        }

        left -= size;

        return data;
    }

    private void Skip(long count) {
        if (count == 0) {
            return;
        }

        if (input.CanSeek) {
            if (input.Position + count > input.Length) {
                throw Invalid("Requires a tar file that doesn't end in the middle of a file.");
            }

            input.Position += count;
            return;
        }

        var scratch = new byte[(int)Math.Min(count, 1 << 16)];

        while (count > 0) {
            var read = input.Read(scratch, 0, (int)Math.Min(count, scratch.Length));

            if (read == 0) {
                throw Invalid("Requires a tar file that doesn't end in the middle of a file.");
            }

            count -= read;
        }
    }

    private static long Number(ReadOnlySpan<byte> field) {
        if ((field[0] & 0x80) != 0) {
            var value = (long)(field[0] & 0x3F);

            foreach (var digit in field[1..]) {
                value = value << 8 | digit;
            }

            return (field[0] & 0x40) != 0 ? -1 : value;
        }

        var number = 0L;
        var i = 0;

        while (i < field.Length && field[i] == ' ') {
            i++;
        }

        for (; i < field.Length && field[i] is >= (byte)'0' and <= (byte)'7'; i++) {
            number = number * 8 + field[i] - '0';
        }

        if (i < field.Length && field[i] is not ((byte)' ' or 0)) {
            throw Invalid("Requires a tar file whose numbers are written in octal.");
        }

        return number;
    }

    private static string Text(ReadOnlySpan<byte> field) {
        var end = field.IndexOf((byte)0);

        return Encoding.UTF8.GetString(end < 0 ? field : field[..end]);
    }

    private static List<(string Key, string Value)> Records(string text) {
        var records = new List<(string, string)>();
        var at = 0;

        while (at < text.Length) {
            var space = text.IndexOf(' ', at);
            var equals = space < 0 ? -1 : text.IndexOf('=', space);
            var end = text.IndexOf('\n', Math.Max(equals, at));

            if (space < 0 || equals < 0 || end < 0) {
                break;
            }

            records.Add((text[(space + 1)..equals], text[(equals + 1)..end]));
            at = end + 1;
        }

        return records;
    }

    private static Corrupt Invalid(string message) =>
        new(message);
}
