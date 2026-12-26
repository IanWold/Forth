using System.Text;

namespace Forth;

internal class TarReader(Stream input, Action? check = null) {
    public const int MaxRecord = 1 << 20;
    public const long MaxSize = 1L << 62;

    private readonly byte[] header = new byte[512];
    private long skip;
    private long left;
    private long offset;
    private long at;

    public string Name { get; private set; } = "";
    public long Size { get; private set; }
    public long Start { get; private set; }
    public bool IsFile { get; private set; }
    public bool IsFolder { get; private set; }

    public static Action Checking(State state) => () => {
        if (state.Interrupted && state.Scheduler.Check() is Error error) {
            throw new Interruption(error);
        }
    };

    public static Stream Open(Stream file, Action? check = null) {
        Span<byte> magic = stackalloc byte[2];
        var gzipped = file.ReadAtLeast(magic, 2, throwOnEndOfStream: false) == 2 && magic[0] == 0x1F && magic[1] == 0x8B;

        file.Position = 0;

        return gzipped ? new GunzipStream(file, check) : file;
    }

    public bool Next() {
        string? longName = null;
        long? longSize = null;

        while (true) {
            check?.Invoke();
            Skip(skip + left);
            skip = left = 0;
            at = offset;

            var read = input.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);

            offset += read;

            if (read == 0 || read == header.Length && !header.AsSpan().ContainsAnyExcept((byte)0)) {
                return false;
            }

            if (read < header.Length) {
                throw Invalid("Requires a tar file that doesn't end in the middle of a header");
            }

            var sum = 0L;

            for (var i = 0; i < header.Length; i++) {
                sum += i is >= 148 and < 156 ? ' ' : header[i];
            }

            if (Number(header.AsSpan(148, 8)) != sum) {
                throw Invalid("Requires a tar file whose headers match their checksums");
            }

            var type = (char)header[156];
            var size = longSize ?? Number(header.AsSpan(124, 12));

            if (size is < 0 or > MaxSize) {
                throw Invalid("Requires a tar file whose sizes are from 0 to 2^62");
            }

            left = size;
            skip = (512 - size % 512) % 512;

            switch (type) {
                case 'L' or 'x' when size > MaxRecord:
                    throw Invalid($"Requires a tar file whose long names and extended headers are at most {MaxRecord} bytes");

                case 'L':
                    longName = Text(Data(size));
                    continue;

                case 'x':
                    foreach (var (key, value) in Records(Data(size))) {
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
            Start = offset;
            IsFile = type is '0' or '\0' or '7';
            IsFolder = type == '5';

            return true;
        }
    }

    public byte[] Data(long size) {
        if (size > left || size > Array.MaxLength) {
            throw Invalid("Requires a tar file whose entries are as long as their headers say");
        }

        if (input.CanSeek && input.Length - input.Position < size) {
            throw Invalid("Requires a tar file that doesn't end in the middle of a file");
        }

        var data = new byte[Math.Min(size, 1 << 16)];
        var read = 0;

        while (read < size) {
            if (read == data.Length) {
                Array.Resize(ref data, (int)Math.Min(size, data.Length * 2L));
                check?.Invoke();
            }

            read += Read(data.AsSpan(read));
        }

        return data;
    }

    public int Read(Span<byte> output) {
        if (left == 0 || output.IsEmpty) {
            return 0;
        }

        var got = input.Read(output[..(int)Math.Min(output.Length, left)]);

        if (got == 0) {
            throw Invalid("Requires a tar file that doesn't end in the middle of a file");
        }

        left -= got;
        offset += got;

        return got;
    }

    private void Skip(long count) {
        if (count == 0) {
            return;
        }

        if (input.CanSeek) {
            if (input.Position + count > input.Length) {
                throw Invalid("Requires a tar file that doesn't end in the middle of a file");
            }

            input.Position += count;
            offset += count;
            return;
        }

        var scratch = new byte[(int)Math.Min(count, 1 << 16)];

        while (count > 0) {
            var read = input.Read(scratch, 0, (int)Math.Min(count, scratch.Length));

            if (read == 0) {
                throw Invalid("Requires a tar file that doesn't end in the middle of a file");
            }

            count -= read;
            offset += read;
            check?.Invoke();
        }
    }

    private long Number(ReadOnlySpan<byte> field) {
        if ((field[0] & 0x80) != 0) {
            var value = (long)(field[0] & 0x3F);

            foreach (var digit in field[1..]) {
                if (value > MaxSize >> 8) {
                    throw Invalid("Requires a tar file whose sizes are from 0 to 2^62");
                }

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
            throw Invalid("Requires a tar file whose numbers are written in octal");
        }

        return number;
    }

    private static string Text(ReadOnlySpan<byte> field) {
        var end = field.IndexOf((byte)0);

        return Encoding.UTF8.GetString(end < 0 ? field : field[..end]);
    }

    private List<(string Key, string Value)> Records(ReadOnlySpan<byte> bytes) {
        var records = new List<(string, string)>();
        var place = 0;

        while (place < bytes.Length) {
            var rest = bytes[place..];
            var space = rest.IndexOf((byte)' ');
            var length = 0;

            for (var i = 0; i < space && i < 8; i++) {
                length = rest[i] is >= (byte)'0' and <= (byte)'9' ? length * 10 + rest[i] - '0' : -1;

                if (length < 0) {
                    break;
                }
            }

            if (space is < 1 or > 7 || length <= space + 2 || length > rest.Length || rest[length - 1] != '\n') {
                throw Invalid("Requires extended header records whose lengths match them");
            }

            var record = rest[(space + 1)..(length - 1)];
            var equals = record.IndexOf((byte)'=');

            if (equals < 1) {
                throw Invalid("Requires extended header records written as key=value");
            }

            records.Add((Encoding.UTF8.GetString(record[..equals]), Encoding.UTF8.GetString(record[(equals + 1)..])));
            
            place += length;
        }

        return records;
    }

    public Corrupt Invalid(string message) =>
        new($"{message}, at byte {at}.");
}
