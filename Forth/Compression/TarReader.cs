using System.Text;

namespace Forth;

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
