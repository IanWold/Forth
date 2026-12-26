namespace Forth;

internal class Inflater(Stream input, long origin = 0, Action? check = null) {
    private static int[]? fixedLiterals;
    private static int[]? fixedDistances;

    private readonly byte[] buffer = new byte[1 << 14];
    private readonly byte[] window = new byte[Deflate.Window];
    private readonly byte[] lengths = new byte[320];
    private readonly int[] literalTable = new int[1 << 15];
    private readonly int[] distanceTable = new int[1 << 15];
    private readonly int[] codeTable = new int[1 << 7];
    private int[] literals = [];
    private int[] distances = [];
    private int literalBits;
    private int distanceBits;
    private int start;
    private int end;
    private ulong bits;
    private int count;
    private long produced;
    private long filled;
    private int position;
    private int stored;
    private int copy;
    private int distance;
    private bool last;
    private Block block = Block.Header;

    private enum Block {
        Header,
        Stored,
        Huffman,
        Done,
    }

    public long Position => origin + (Math.Max(8 * (filled - (end - start)) - count - 1, 0) >> 3);

    public long NextByte => origin + filled - (end - start) - count / 8;

    public void Start() {
        block = Block.Header;
        last = false;
        produced = 0;
        copy = 0;
    }

    public int ReadByte() {
        var drop = count & 7;

        bits >>= drop;
        count -= drop;

        if (count >= 8) {
            var value = (int)(bits & 0xFF);

            bits >>= 8;
            count -= 8;

            return value;
        }

        return start < end || Fill() ? buffer[start++] : -1;
    }

    public int Read(Span<byte> output) {
        var written = 0;

        while (written < output.Length) {
            if (written > 0 && start == end && copy == 0) {
                break;
            }

            if (copy > 0) {
                var mask = Deflate.Window - 1;

                while (copy > 0 && written < output.Length) {
                    var value = window[(position - distance) & mask];

                    window[position] = value;
                    position = (position + 1) & mask;
                    output[written++] = value;
                    copy--;
                }

                continue;
            }

            switch (block) {
                case Block.Done:
                    produced += written;
                    return written;

                case Block.Header:
                    ReadHeader();
                    break;

                case Block.Stored when stored == 0:
                    block = last ? Block.Done : Block.Header;
                    break;

                case Block.Stored when count >= 8:
                    Put((byte)bits, output, ref written);
                    bits >>= 8;
                    count -= 8;
                    stored--;
                    break;

                case Block.Stored:
                    if (start == end && !Fill()) {
                        throw Truncated();
                    }

                    var size = Math.Min(Math.Min(stored, end - start), output.Length - written);
                    var chunk = buffer.AsSpan(start, size);

                    chunk.CopyTo(output[written..]);
                    Remember(chunk);

                    start += size;
                    written += size;
                    stored -= size;
                    break;

                default:
                    var symbol = Decode(literals, literalBits);

                    if (symbol < 256) {
                        Put((byte)symbol, output, ref written);
                    }
                    else if (symbol == 256) {
                        block = last ? Block.Done : Block.Header;
                    }
                    else {
                        symbol -= 257;

                        if (symbol >= 29) {
                            throw Invalid("Requires a length code from 257 to 285.");
                        }

                        copy = Deflate.LengthBase[symbol] + (int)Take(Deflate.LengthExtra[symbol]);

                        var code = Decode(distances, distanceBits);

                        if (code >= 30) {
                            throw Invalid("Requires a distance code from 0 to 29.");
                        }

                        distance = Deflate.DistanceBase[code] + (int)Take(Deflate.DistanceExtra[code]);

                        if (distance > produced + written) {
                            throw Invalid("Requires a distance that goes back no further than the start of the data.");
                        }
                    }

                    break;
            }
        }

        produced += written;

        return written;
    }

    private void Put(byte value, Span<byte> output, ref int written) {
        window[position] = value;
        position = (position + 1) & (Deflate.Window - 1);
        output[written++] = value;
    }

    private void Remember(ReadOnlySpan<byte> data) {
        if (data.Length >= Deflate.Window) {
            data[^Deflate.Window..].CopyTo(window);
            position = 0;
            return;
        }

        var first = Math.Min(data.Length, Deflate.Window - position);

        data[..first].CopyTo(window.AsSpan(position));
        data[first..].CopyTo(window);
        position = (position + data.Length) & (Deflate.Window - 1);
    }

    private void ReadHeader() {
        last = Take(1) == 1;

        switch (Take(2)) {
            case 0:
                var drop = count & 7;

                bits >>= drop;
                count -= drop;

                var length = Take(16);

                if (length != (~Take(16) & 0xFFFF)) {
                    throw Invalid("Requires a stored block whose length matches its check.");
                }

                stored = (int)length;
                block = Block.Stored;
                break;

            case 1:
                if (fixedLiterals is null) {
                    Span<byte> fixedLengths = stackalloc byte[288];

                    fixedLengths[..144].Fill(8);
                    fixedLengths[144..256].Fill(9);
                    fixedLengths[256..280].Fill(7);
                    fixedLengths[280..].Fill(8);

                    var literalFixed = new int[1 << 9];
                    var distanceFixed = new int[1 << 5];

                    Build(fixedLengths, literalFixed);
                    fixedLengths[..32].Fill(5);
                    Build(fixedLengths[..32], distanceFixed);

                    fixedDistances = distanceFixed;
                    fixedLiterals = literalFixed;
                }

                literals = fixedLiterals;
                distances = fixedDistances!;
                literalBits = 9;
                distanceBits = 5;
                block = Block.Huffman;
                break;

            case 2:
                ReadTables();
                block = Block.Huffman;
                break;

            default:
                throw Invalid("Requires a block of type 0, 1 or 2.");
        }
    }

    private void ReadTables() {
        var literalCount = (int)Take(5) + 257;
        var distanceCount = (int)Take(5) + 1;
        var codeCount = (int)Take(4) + 4;

        if (literalCount > 286 || distanceCount > 30) {
            throw Invalid("Requires at most 286 length codes and 30 distance codes.");
        }

        Span<byte> codeLengths = stackalloc byte[19];

        codeLengths.Clear();

        for (var i = 0; i < codeCount; i++) {
            codeLengths[Deflate.Order[i]] = (byte)Take(3);
        }

        var codeBits = Build(codeLengths, codeTable);
        var all = lengths.AsSpan(0, literalCount + distanceCount);

        for (var i = 0; i < all.Length;) {
            var symbol = Decode(codeTable, codeBits);

            if (symbol < 16) {
                all[i++] = (byte)symbol;
                continue;
            }

            if (symbol == 16 && i == 0) {
                throw Invalid("Requires a length before the first repeat.");
            }

            var value = symbol == 16 ? all[i - 1] : (byte)0;
            var repeat = symbol switch {
                16 => 3 + (int)Take(2),
                17 => 3 + (int)Take(3),
                _ => 11 + (int)Take(7),
            };

            if (i + repeat > all.Length) {
                throw Invalid("Requires repeats that stay inside the table.");
            }

            all.Slice(i, repeat).Fill(value);
            i += repeat;
        }

        if (all[256] == 0) {
            throw Invalid("Requires a table with a code for the end of the block.");
        }

        literalBits = Build(all[..literalCount], literalTable);
        distanceBits = Build(all[literalCount..], distanceTable);
        literals = literalTable;
        distances = distanceTable;
    }

    private int Build(ReadOnlySpan<byte> codeLengths, int[] table) {
        Span<int> counts = stackalloc int[16];
        Span<int> next = stackalloc int[16];

        counts.Clear();

        foreach (var length in codeLengths) {
            counts[length]++;
        }

        counts[0] = 0;

        var longest = 15;

        while (longest > 1 && counts[longest] == 0) {
            longest--;
        }

        var left = 1;

        for (var length = 1; length < 16; length++) {
            left = (left << 1) - counts[length];

            if (left < 0) {
                throw Invalid("Requires codes that fit in their lengths.");
            }
        }

        for (int length = 1, code = 0; length < 16; length++) {
            code = (code + counts[length - 1]) << 1;
            next[length] = code;
        }

        var size = 1 << longest;

        table.AsSpan(0, size).Clear();

        for (var symbol = 0; symbol < codeLengths.Length; symbol++) {
            var length = codeLengths[symbol];

            if (length == 0) {
                continue;
            }

            for (var i = Deflate.Reverse(next[length]++, length); i < size; i += 1 << length) {
                table[i] = symbol << 4 | length;
            }
        }

        return longest;
    }

    private int Decode(int[] table, int width) {
        Need(width);

        var entry = table[(int)(bits & ((1UL << width) - 1))];
        var length = entry & 15;

        if (length == 0) {
            throw count < width ? Truncated() : Invalid("Requires a code that the block's table has.");
        }

        if (length > count) {
            throw Truncated();
        }

        bits >>= length;
        count -= length;

        return entry >> 4;
    }

    private uint Take(int length) {
        if (length == 0) {
            return 0;
        }

        if (!Need(length)) {
            throw Truncated();
        }

        var value = (uint)(bits & ((1UL << length) - 1));

        bits >>= length;
        count -= length;

        return value;
    }

    private bool Need(int length) {
        while (count < length) {
            if (start == end && !Fill()) {
                return false;
            }

            bits |= (ulong)buffer[start++] << count;
            count += 8;
        }

        return true;
    }

    private bool Fill() {
        check?.Invoke();

        start = 0;
        end = input.Read(buffer, 0, buffer.Length);
        filled += end;

        return end > 0;
    }

    public Corrupt Invalid(string message) =>
        Invalid(message, Position);

    public Corrupt Invalid(string message, long at) =>
        new($"{message.TrimEnd('.')}, at byte {at}.");

    public CutOff Truncated() =>
        new($"Requires the rest of the compressed data, but it ends at byte {origin + filled}.");
}
