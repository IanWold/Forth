namespace Forth;

internal class GunzipStream(Stream input) : ReadOnlyStream(input.Dispose) {
    private readonly Inflater inflater = new(input);
    private uint crc;
    private uint size;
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

            if (Word() != crc) {
                throw Inflater.Invalid("Requires gzip data whose CRC32 matches what it holds.");
            }

            if (Word() != size) {
                throw Inflater.Invalid("Requires gzip data whose length matches what it holds.");
            }

            inside = false;
        }

        return 0;
    }

    private bool Header() {
        var first = inflater.ReadByte();

        if (started) {
            while (first == 0) {
                first = inflater.ReadByte();
            }

            if (first < 0) {
                return false;
            }
        }

        if (first != 0x1F || Byte() != 0x8B) {
            throw Inflater.Invalid("Requires gzip data, which starts with the bytes 31 and 139.");
        }

        if (Byte() != 8) {
            throw Inflater.Invalid("Requires gzip data compressed with deflate.");
        }

        var flags = Byte();

        if ((flags & 0xE0) != 0) {
            throw Inflater.Invalid("Requires gzip data without reserved flags.");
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
                while (Byte() != 0) {
                }
            }
        }

        if ((flags & 2) != 0) {
            Byte();
            Byte();
        }

        return true;
    }

    private int Byte() =>
        inflater.ReadByte() is var value and >= 0 ? value : throw Inflater.Truncated();

    private uint Word() =>
        (uint)(Byte() | Byte() << 8 | Byte() << 16 | Byte() << 24);
}
