namespace Forth;

internal class GunzipStream(Stream input, Action? check = null) : ReadOnlyStream(input.Dispose) {
    public const int MaxField = 1 << 20;

    private readonly Inflater inflater = new(input, 0, check);
    private uint crc;
    private uint size;
    private uint headerCrc;
    private bool inside;
    private bool started;
    private bool ended;

    public override int Read(Span<byte> output) {
        while (!ended && !output.IsEmpty) {
            if (!inside) {
                if (!Header()) {
                    ended = true;
                    break;
                }

                inside = started = true;
                crc = size = 0;
                inflater.Start();
            }

            var read = inflater.Read(output);

            if (read > 0) {
                crc = Checksum.Crc32(output[..read], crc);
                size += (uint)read;

                return read;
            }

            var at = inflater.NextByte;

            if (Word() != crc) {
                throw inflater.Invalid("Requires gzip data whose CRC32 matches what it holds.", at);
            }

            if (Word() != size) {
                throw inflater.Invalid("Requires gzip data whose length matches what it holds.", at + 4);
            }

            inside = false;
        }

        return 0;
    }

    private bool Header() {
        var at = inflater.NextByte;
        var first = inflater.ReadByte();

        if (started) {
            while (first == 0) {
                first = inflater.ReadByte();
            }

            if (first < 0) {
                return false;
            }

            at = inflater.NextByte - 1;
        }
        else if (first < 0) {
            throw inflater.Truncated();
        }

        headerCrc = Checksum.Crc32([(byte)first]);

        if (first != 0x1F || Byte() != 0x8B) {
            throw inflater.Invalid("Requires gzip data, which starts with the bytes 31 and 139.", at);
        }

        if (Byte() != 8) {
            throw inflater.Invalid("Requires gzip data compressed with deflate.", at + 2);
        }

        var flags = Byte();

        if ((flags & 0xE0) != 0) {
            throw inflater.Invalid("Requires gzip data without reserved flags.", at + 3);
        }

        for (var i = 0; i < 6; i++) {
            Byte();
        }

        if ((flags & 4) != 0) {
            var extra = Byte() | Byte() << 8;

            for (var i = 0; i < extra; i++) {
                Byte();
            }
        }

        for (var text = 8; text <= 16; text <<= 1) {
            if ((flags & text) != 0) {
                for (var length = 0; Byte() != 0; length++) {
                    if (length == MaxField) {
                        throw inflater.Invalid($"Requires a gzip header whose name and comment are at most {MaxField} bytes each");
                    }
                }
            }
        }

        if ((flags & 2) != 0) {
            var check = inflater.NextByte;
            var expected = (ushort)headerCrc;

            if ((Byte() | Byte() << 8) != expected) {
                throw inflater.Invalid("Requires a gzip header whose CRC16 matches what it holds.", check);
            }
        }

        return true;
    }

    private int Byte() {
        var value = inflater.ReadByte();

        if (value < 0) {
            throw inflater.Truncated();
        }

        headerCrc = Checksum.Crc32([(byte)value], headerCrc);

        return value;
    }

    private uint Word() =>
        (uint)(Byte() | Byte() << 8 | Byte() << 16 | Byte() << 24);
}
