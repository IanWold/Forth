using System.Text;

namespace Forth;

internal class TarWritingSystem(State state, Fid file) : WritingSystem(state, file, "tar file", "TAR-SYSTEM", "CREATE-TAR-SYSTEM") {
    private const long Overflow = 1L << 33;

    private ArchiveEntry? waiting;

    protected override void Start(ArchiveEntry entry) { }

    protected override void Store(ArchiveEntry entry, ReadOnlySpan<byte> bytes) {
        if (entry.Declared is { } size) {
            if (!entry.Started) {
                Header(entry, size);
            }

            Put(bytes);
        }
        else {
            (entry.Held ??= new HeldBytes()).Write(bytes);
        }
    }

    protected override void End(ArchiveEntry entry) {
        if (entry.Declared is { } size) {
            if (!entry.Started) {
                Header(entry, size);
            }

            Pad(size);
        }
        else {
            waiting = entry;
        }
    }

    protected override void Add(ArchiveEntry folder) =>
        waiting = folder;

    protected override void Settle() {
        if (waiting is not { } entry) {
            return;
        }

        waiting = null;

        var size = entry.Held?.Length ?? 0;

        Header(entry, size);

        if (entry.Held is { } held) {
            entry.Held = null;

            using (held) {
                held.CopyTo(Put, Checking());
            }
        }

        Pad(size);
    }

    protected override void Complete() =>
        Put(new byte[1024]);

    protected override bool Changeable(ArchiveEntry entry) => !entry.Started;

    private void Pad(long size) {
        if (size % 512 != 0) {
            Put(new byte[512 - size % 512]);
        }
    }

    private void Header(ArchiveEntry entry, long size) {
        entry.Started = true;

        var name = entry.Folder ? $"{entry.Name}/" : entry.Name;
        var ascii = Ascii(name);
        var prefix = "";
        var stored = name;
        var records = new SortedDictionary<string, string>(StringComparer.Ordinal);

        if (!ascii || name.Length > 100) {
            if (ascii && Split(name) is (var before, var after)) {
                prefix = before;
                stored = after;
            }
            else {
                records["path"] = name;
                stored = Shortened(name);
            }
        }

        if (size >= Overflow) {
            records["size"] = $"{size}";
        }

        if (entry.Time is < 0 or >= Overflow) {
            records["mtime"] = $"{entry.Time}";
        }

        if (records.Count > 0) {
            var data = new List<byte>();

            foreach (var (key, value) in records) {
                var rest = Encoding.UTF8.GetByteCount($" {key}={value}\n");
                var length = rest + 1;

                while ($"{length}".Length + rest != length) {
                    length = $"{length}".Length + rest;
                }

                data.AddRange(Encoding.UTF8.GetBytes($"{length} {key}={value}\n"));
            }

            var folder = Parent(entry.Name);
            var last = entry.Name[(entry.Name.LastIndexOf('/') + 1)..];

            Put(Block(Shortened(Join(Join(folder, "PaxHeaders.0"), last)), "", 0x1A4, data.Count, Math.Clamp(entry.Time, 0, Overflow - 1), 'x'));
            Put([.. data]);
            Pad(data.Count);
        }

        Put(Block(stored, prefix, entry.Mode, size < Overflow ? size : 0, entry.Time is >= 0 and < Overflow ? entry.Time : 0, entry.Folder ? '5' : '0'));
    }

    private static byte[] Block(string name, string prefix, long mode, long size, long time, char type) {
        var header = new byte[512];
        var span = header.AsSpan();

        Encoding.ASCII.GetBytes(name, span[..100]);
        Octal(span[100..108], mode);
        Octal(span[108..116], 0);
        Octal(span[116..124], 0);
        Octal(span[124..136], size);
        Octal(span[136..148], time);
        span[148..156].Fill((byte)' ');
        span[156] = (byte)type;
        "ustar\000"u8.CopyTo(span[257..]);
        Octal(span[329..337], 0);
        Octal(span[337..345], 0);
        Encoding.ASCII.GetBytes(prefix, span[345..500]);

        var sum = 0;

        foreach (var b in header) {
            sum += b;
        }

        Octal(span[148..155], sum);

        return header;
    }

    private static void Octal(Span<byte> field, long value) {
        var digits = Convert.ToString(value, 8).PadLeft(field.Length - 1, '0');

        Encoding.ASCII.GetBytes(digits, field);
        field[^1] = 0;
    }

    private static bool Ascii(string name) {
        foreach (var c in name) {
            if (c >= 0x80) {
                return false;
            }
        }

        return true;
    }

    private static (string Prefix, string Name)? Split(string name) {
        var length = name.Length;

        if (length > 156) {
            length = 156;
        }
        else if (name[length - 1] == '/') {
            length--;
        }

        var slash = name.LastIndexOf('/', length - 1);

        return slash <= 0 || name.Length - slash - 1 is 0 or > 100 || slash > 155 ? null : (name[..slash], name[(slash + 1)..]);
    }

    private static string Shortened(string name) {
        var kept = new StringBuilder();

        foreach (var c in name) {
            if (kept.Length == 100) {
                break;
            }

            if (c is >= ' ' and < (char)0x7F) {
                kept.Append(c);
            }
        }

        return kept.ToString();
    }
}
