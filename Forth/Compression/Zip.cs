using System.Buffers.Binary;
using System.Text;

namespace Forth;

internal static class Zip {
    public const int MaxEntries = 1_000_000;
    public const int MaxList = 64 << 20;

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

        if (count > MaxEntries || size > MaxList) {
            throw Invalid($"Requires a zip file of at most {MaxEntries} files, listed in at most {MaxList} bytes, not {count} in {size}.");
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

        byte[] data;
        var spare = new byte[1];

        if (entry.Method == 0) {
            if (entry.Packed != entry.Size) {
                throw Invalid($"Requires {entry.Name} to be as long as the zip file says.");
            }

            data = new byte[entry.Size];
            file.ReadExactly(data);
        }
        else {
            var inflater = new Inflater(file, start);
            var read = 0;

            data = new byte[Math.Min(entry.Size, 1 << 16)];

            while (read < entry.Size) {
                if (read == data.Length) {
                    Array.Resize(ref data, (int)Math.Min(entry.Size, data.Length * 2L));
                }

                var got = inflater.Read(data.AsSpan(read));

                if (got == 0) {
                    break;
                }

                read += got;
            }

            if (read < entry.Size || inflater.Read(spare) > 0) {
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
