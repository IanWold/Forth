namespace Forth;

internal class InflateStream(Stream input, bool zlib) : ReadOnlyStream(input.Dispose) {
    private readonly Inflater inflater = new(input);
    private uint adler = 1;
    private bool started;
    private bool ended;

    public static bool IsZlib(ReadOnlySpan<byte> start) =>
        start.Length >= 2 && (start[0] & 0x0F) == 8 && start[0] >> 4 <= 7 && (start[0] << 8 | start[1]) % 31 == 0;

    public override int Read(Span<byte> output) {
        if (ended || output.IsEmpty) {
            return 0;
        }

        if (!started) {
            started = true;

            if (zlib) {
                var at = inflater.NextByte;
                var method = Byte();
                var flags = Byte();

                if ((method & 0x0F) != 8 || method >> 4 > 7 || (method << 8 | flags) % 31 != 0) {
                    throw inflater.Invalid("Requires zlib data, which starts with a deflate header.", at);
                }

                if ((flags & 0x20) != 0) {
                    throw new NotSupportedException("Requires zlib data without a preset dictionary.");
                }
            }

            inflater.Start();
        }

        var read = inflater.Read(output);

        if (read > 0) {
            if (zlib) {
                adler = Checksum.Adler32(output[..read], adler);
            }

            return read;
        }

        ended = true;

        if (zlib) {
            var at = inflater.NextByte;

            if ((uint)(Byte() << 24 | Byte() << 16 | Byte() << 8 | Byte()) != adler) {
                throw inflater.Invalid("Requires zlib data whose Adler-32 matches what it holds.", at);
            }
        }

        var after = inflater.NextByte;

        if (inflater.ReadByte() >= 0) {
            throw inflater.Invalid("Requires nothing after the compressed data", after);
        }

        return 0;
    }

    private int Byte() =>
        inflater.ReadByte() is var value and >= 0 ? value : throw inflater.Truncated();
}
