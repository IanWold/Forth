using System.Buffers.Binary;

namespace Forth;

internal static class Deflate {
    public const int Window = 1 << 15;

    public static ReadOnlySpan<ushort> LengthBase => [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258];
    public static ReadOnlySpan<byte> LengthExtra => [0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0];
    public static ReadOnlySpan<ushort> DistanceBase => [1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577];
    public static ReadOnlySpan<byte> DistanceExtra => [0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13];
    public static ReadOnlySpan<byte> Order => [16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15];
    public static ReadOnlySpan<byte> GzipHeader => [0x1F, 0x8B, 8, 0, 0, 0, 0, 0, 0, 255];

    public static byte[] Compress(ReadOnlySpan<byte> data) {
        var output = new MemoryStream(data.Length / 2 + 64);

        Compress(data, output);

        return output.ToArray();
    }

    public static byte[] Gzip(ReadOnlySpan<byte> data) {
        var output = new MemoryStream(data.Length / 2 + 64);
        Span<byte> trailer = stackalloc byte[8];

        output.Write(GzipHeader);
        Compress(data, output);
        BinaryPrimitives.WriteUInt32LittleEndian(trailer, Checksum.Crc32(data));
        BinaryPrimitives.WriteUInt32LittleEndian(trailer[4..], (uint)data.Length);
        output.Write(trailer);

        return output.ToArray();
    }

    public static byte[] Zlib(ReadOnlySpan<byte> data) {
        var output = new MemoryStream(data.Length / 2 + 64);
        Span<byte> trailer = stackalloc byte[4];

        output.Write([0x78, 0x9C]);
        Compress(data, output);
        BinaryPrimitives.WriteUInt32BigEndian(trailer, Checksum.Adler32(data));
        output.Write(trailer);

        return output.ToArray();
    }

    public static int Reverse(int code, int length) {
        var reversed = 0;

        for (var i = 0; i < length; i++) {
            reversed = reversed << 1 | code & 1;
            code >>= 1;
        }

        return reversed;
    }

    private static void Compress(ReadOnlySpan<byte> data, MemoryStream output) {
        var deflater = new Deflater(output.Write);

        deflater.Write(data);
        deflater.Finish();
    }
}
