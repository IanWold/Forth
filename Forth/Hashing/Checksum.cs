namespace Forth;

internal static class Checksum {
    private static uint[]? crcTable;

    public static uint Crc32(ReadOnlySpan<byte> bytes, uint crc = 0) {
        var table = crcTable;

        if (table is null) {
            table = new uint[256];

            for (var n = 0u; n < table.Length; n++) {
                var entry = n;

                for (var bit = 0; bit < 8; bit++) {
                    entry = (entry & 1) != 0 ? 0xEDB88320 ^ (entry >> 1) : entry >> 1;
                }

                table[n] = entry;
            }

            crcTable = table;
        }

        crc = ~crc;

        foreach (var value in bytes) {
            crc = table[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        return ~crc;
    }

    public static uint Adler32(ReadOnlySpan<byte> bytes, uint adler = 1) {
        var low = adler & 0xFFFF;
        var high = adler >> 16;

        while (!bytes.IsEmpty) {
            var chunk = bytes[..Math.Min(bytes.Length, 5552)];

            foreach (var value in chunk) {
                low += value;
                high += low;
            }

            low %= 65521;
            high %= 65521;
            bytes = bytes[chunk.Length..];
        }

        return high << 16 | low;
    }
}
