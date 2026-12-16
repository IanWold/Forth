using System.Buffers.Binary;

namespace Forth;

public class Corrupt(string message) : IOException(message);

public static class Deflate {
    private class BitWriter(int capacity) {
        private byte[] bytes = new byte[Math.Max(capacity, 16)];
        private int count;
        private ulong bits;
        private int pending;

        public void Write(uint value, int length) {
            bits |= (ulong)value << pending;
            pending += length;

            while (pending >= 8) {
                Put((byte)bits);
                bits >>= 8;
                pending -= 8;
            }
        }

        public void Align() {
            if (pending > 0) {
                Put((byte)bits);
                bits = 0;
                pending = 0;
            }
        }

        public void WriteBytes(ReadOnlySpan<byte> data) {
            if (count + data.Length > bytes.Length) {
                Array.Resize(ref bytes, Math.Max(bytes.Length * 2, count + data.Length));
            }

            data.CopyTo(bytes.AsSpan(count));
            count += data.Length;
        }

        public byte[] ToArray() {
            Align();
            return bytes[..count];
        }

        private void Put(byte value) {
            if (count == bytes.Length) {
                Array.Resize(ref bytes, bytes.Length * 2);
            }

            bytes[count++] = value;
        }
    }
    
    public const int Window = 1 << 15;

    private const int MinMatch = 3;
    private const int MaxMatch = 258;
    private const int HashBits = 15;
    private const int MaxChain = 128;
    private const int Nice = 128;
    private const int Lazy = 32;
    private const int TooFar = 4096;
    private const int BlockTokens = 1 << 14;

    public static ReadOnlySpan<ushort> LengthBase => [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258];
    public static ReadOnlySpan<byte> LengthExtra => [0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0];
    public static ReadOnlySpan<ushort> DistanceBase => [1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577];
    public static ReadOnlySpan<byte> DistanceExtra => [0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13];
    public static ReadOnlySpan<byte> Order => [16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15];

    public static byte[] Compress(ReadOnlySpan<byte> data) {
        var writer = new BitWriter(data.Length / 2 + 64);
        var head = new int[1 << HashBits];
        var previous = new int[Window];
        var symbols = new ushort[BlockTokens];
        var distances = new ushort[BlockTokens];
        var tokens = 0;
        var blockStart = 0;
        var position = 0;
        var waitingLength = 0;
        var waitingDistance = 0;
        var waiting = false;

        head.AsSpan().Fill(-1);

        while (position < data.Length) {
            Insert(data, position, head, previous);

            var (length, distance) = waitingLength >= Lazy ? (0, 0) : Find(data, position, Math.Max(waitingLength, MinMatch - 1), head, previous);

            if (waitingLength >= MinMatch && length <= waitingLength) {
                Add(waitingLength, waitingDistance);

                var end = position - 1 + waitingLength;

                while (++position < end) {
                    Insert(data, position, head, previous);
                }

                waiting = false;
                waitingLength = 0;
            }
            else {
                if (waiting) {
                    Add(data[position - 1], 0);
                }

                waiting = true;
                waitingLength = length;
                waitingDistance = distance;
                position++;
            }

            if (tokens == BlockTokens) {
                var flushed = waiting ? position - 1 : position;

                WriteBlock(writer, data[blockStart..flushed], symbols.AsSpan(0, tokens), distances.AsSpan(0, tokens), last: false);

                blockStart = flushed;
                tokens = 0;
            }
        }

        if (waiting) {
            Add(data[^1], 0);
        }

        WriteBlock(writer, data[blockStart..], symbols.AsSpan(0, tokens), distances.AsSpan(0, tokens), last: true);

        return writer.ToArray();

        void Add(int symbol, int distance) {
            symbols[tokens] = (ushort)symbol;
            distances[tokens++] = (ushort)distance;
        }
    }

    public static byte[] Gzip(ReadOnlySpan<byte> data) {
        var body = Compress(data);
        var result = new byte[10 + body.Length + 8];

        result[0] = 0x1F;
        result[1] = 0x8B;
        result[2] = 8;
        result[9] = 255;
        body.CopyTo(result, 10);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(10 + body.Length), Checksum.Crc32(data));
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(14 + body.Length), (uint)data.Length);

        return result;
    }

    public static byte[] Zlib(ReadOnlySpan<byte> data) {
        var body = Compress(data);
        var result = new byte[2 + body.Length + 4];

        result[0] = 0x78;
        result[1] = 0x9C;
        body.CopyTo(result, 2);
        BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(2 + body.Length), Checksum.Adler32(data));

        return result;
    }

    private static int Hash(ReadOnlySpan<byte> data, int position) =>
        (int)((uint)(data[position] << 16 | data[position + 1] << 8 | data[position + 2]) * 2654435761u >> (32 - HashBits));

    private static void Insert(ReadOnlySpan<byte> data, int position, int[] head, int[] previous) {
        if (position + MinMatch > data.Length) {
            return;
        }

        var hash = Hash(data, position);

        previous[position & (Window - 1)] = head[hash];
        head[hash] = position;
    }

    private static (int Length, int Distance) Find(ReadOnlySpan<byte> data, int position, int shortest, int[] head, int[] previous) {
        var longest = Math.Min(MaxMatch, data.Length - position);

        if (longest < MinMatch || shortest >= longest) {
            return (0, 0);
        }

        var best = shortest;
        var bestDistance = 0;
        var chain = MaxChain;
        var target = data.Slice(position, longest);

        for (var candidate = previous[position & (Window - 1)]; candidate >= 0 && position - candidate <= Window && chain-- > 0; candidate = previous[candidate & (Window - 1)]) {
            if (data[candidate + best] != target[best]) {
                continue;
            }

            var length = data.Slice(candidate, longest).CommonPrefixLength(target);

            if (length > best) {
                best = length;
                bestDistance = position - candidate;

                if (length >= Math.Min(Nice, longest)) {
                    break;
                }
            }
        }

        return bestDistance == 0 || best == MinMatch && bestDistance > TooFar ? (0, 0) : (best, bestDistance);
    }

    private static void WriteBlock(BitWriter writer, ReadOnlySpan<byte> raw, ReadOnlySpan<ushort> symbols, ReadOnlySpan<ushort> distances, bool last) {
        Span<int> literalCounts = stackalloc int[286];
        Span<int> distanceCounts = stackalloc int[30];

        literalCounts.Clear();
        distanceCounts.Clear();

        for (var i = 0; i < symbols.Length; i++) {
            if (distances[i] == 0) {
                literalCounts[symbols[i]]++;
            }
            else {
                literalCounts[257 + LengthCode(symbols[i])]++;
                distanceCounts[DistanceCode(distances[i])]++;
            }
        }

        literalCounts[256] = 1;

        Span<byte> literalLengths = stackalloc byte[286];
        Span<byte> distanceLengths = stackalloc byte[30];

        Lengths(literalCounts, literalLengths, 15);
        Lengths(distanceCounts, distanceLengths, 15);

        var literalUsed = 286;
        var distanceUsed = 30;

        while (literalUsed > 257 && literalLengths[literalUsed - 1] == 0) {
            literalUsed--;
        }

        while (distanceUsed > 1 && distanceLengths[distanceUsed - 1] == 0) {
            distanceUsed--;
        }

        Span<byte> combined = stackalloc byte[316];
        Span<int> runs = stackalloc int[316];
        literalLengths[..literalUsed].CopyTo(combined);
        distanceLengths[..distanceUsed].CopyTo(combined[literalUsed..]);

        var runCount = Runs(combined[..(literalUsed + distanceUsed)], runs);
        Span<int> codeCounts = stackalloc int[19];
        Span<byte> codeLengths = stackalloc byte[19];

        codeCounts.Clear();

        foreach (var run in runs[..runCount]) {
            codeCounts[run & 31]++;
        }

        Lengths(codeCounts, codeLengths, 7);

        var codesUsed = 19;

        while (codesUsed > 4 && codeLengths[Order[codesUsed - 1]] == 0) {
            codesUsed--;
        }

        var dynamicBits = 3L + 5 + 5 + 4 + 3 * codesUsed;
        var fixedBits = 3L;

        foreach (var run in runs[..runCount]) {
            dynamicBits += codeLengths[run & 31] + (run & 31) switch { 16 => 2, 17 => 3, 18 => 7, _ => 0 };
        }

        for (var symbol = 0; symbol < 286; symbol++) {
            var extra = symbol > 256 ? LengthExtra[symbol - 257] : 0;

            dynamicBits += (long)literalCounts[symbol] * (literalLengths[symbol] + extra);
            fixedBits += (long)literalCounts[symbol] * (FixedLength(symbol) + extra);
        }

        for (var code = 0; code < 30; code++) {
            dynamicBits += (long)distanceCounts[code] * (distanceLengths[code] + DistanceExtra[code]);
            fixedBits += (long)distanceCounts[code] * (5 + DistanceExtra[code]);
        }

        var storedBits = raw.Length * 8L + Math.Max(1, (raw.Length + 65534) / 65535) * 40L + 7;

        if (storedBits <= Math.Min(dynamicBits, fixedBits)) {
            do {
                var size = Math.Min(raw.Length, 65535);

                writer.Write(last && size == raw.Length ? 1u : 0u, 3);
                writer.Align();
                writer.Write((uint)size, 16);
                writer.Write((uint)~size & 0xFFFF, 16);
                writer.WriteBytes(raw[..size]);

                raw = raw[size..];
            } while (!raw.IsEmpty);

            return;
        }

        Span<ushort> literalCodes = stackalloc ushort[288];
        Span<ushort> distanceCodes = stackalloc ushort[30];
        Span<byte> fixedLengths = stackalloc byte[288];

        if (fixedBits <= dynamicBits) {
            for (var symbol = 0; symbol < 288; symbol++) {
                fixedLengths[symbol] = (byte)FixedLength(symbol);
            }

            literalLengths = fixedLengths;
            distanceLengths.Fill(5);
            writer.Write(last ? 3u : 2u, 3);
        }
        else {
            writer.Write(last ? 5u : 4u, 3);
            writer.Write((uint)(literalUsed - 257), 5);
            writer.Write((uint)(distanceUsed - 1), 5);
            writer.Write((uint)(codesUsed - 4), 4);

            for (var i = 0; i < codesUsed; i++) {
                writer.Write(codeLengths[Order[i]], 3);
            }

            Span<ushort> codeCodes = stackalloc ushort[19];
            Codes(codeLengths, codeCodes);

            foreach (var run in runs[..runCount]) {
                var symbol = run & 31;

                writer.Write(codeCodes[symbol], codeLengths[symbol]);

                switch (symbol) {
                    case 16:
                        writer.Write((uint)(run >> 5) - 3, 2);
                        break;

                    case 17:
                        writer.Write((uint)(run >> 5) - 3, 3);
                        break;

                    case 18:
                        writer.Write((uint)(run >> 5) - 11, 7);
                        break;
                }
            }
        }

        Codes(literalLengths, literalCodes);
        Codes(distanceLengths, distanceCodes);

        for (var i = 0; i < symbols.Length; i++) {
            if (distances[i] == 0) {
                writer.Write(literalCodes[symbols[i]], literalLengths[symbols[i]]);
                continue;
            }

            var length = symbols[i];
            var lengthCode = LengthCode(length);
            var distance = distances[i];
            var distanceCode = DistanceCode(distance);

            writer.Write(literalCodes[257 + lengthCode], literalLengths[257 + lengthCode]);
            writer.Write((uint)(length - LengthBase[lengthCode]), LengthExtra[lengthCode]);
            writer.Write(distanceCodes[distanceCode], distanceLengths[distanceCode]);
            writer.Write((uint)(distance - DistanceBase[distanceCode]), DistanceExtra[distanceCode]);
        }

        writer.Write(literalCodes[256], literalLengths[256]);
    }

    private static int FixedLength(int symbol) =>
        symbol switch {
            < 144 => 8,
            < 256 => 9,
            < 280 => 7,
            _ => 8,
        };

    private static int LengthCode(int length) {
        var code = 28;

        while (LengthBase[code] > length) {
            code--;
        }

        return code;
    }

    private static int DistanceCode(int distance) {
        var code = 29;

        while (DistanceBase[code] > distance) {
            code--;
        }

        return code;
    }

    private static int Runs(ReadOnlySpan<byte> lengths, Span<int> runs) {
        var count = 0;

        for (var i = 0; i < lengths.Length;) {
            var value = lengths[i];
            var run = 1;

            while (i + run < lengths.Length && lengths[i + run] == value) {
                run++;
            }

            i += run;

            if (value == 0) {
                while (run >= 11) {
                    var take = Math.Min(run, 138);
                    runs[count++] = take << 5 | 18;
                    run -= take;
                }

                if (run >= 3) {
                    runs[count++] = run << 5 | 17;
                    run = 0;
                }
            }
            else {
                runs[count++] = value;
                run--;

                while (run >= 3) {
                    var take = Math.Min(run, 6);
                    runs[count++] = take << 5 | 16;
                    run -= take;
                }
            }

            while (run-- > 0) {
                runs[count++] = value;
            }
        }

        return count;
    }

    private static void Lengths(Span<int> counts, Span<byte> lengths, int limit) {
        var used = 0;

        for (var i = 0; i < counts.Length; i++) {
            if (counts[i] > 0) {
                used++;
            }
        }

        for (var i = 0; used < 2; i++) {
            if (counts[i] == 0) {
                counts[i] = 1;
                used++;
            }
        }

        Span<int> leaves = stackalloc int[used];
        var n = 0;

        for (var i = 0; i < counts.Length; i++) {
            if (counts[i] > 0) {
                var j = n++;

                while (j > 0 && counts[leaves[j - 1]] > counts[i]) {
                    leaves[j] = leaves[j - 1];
                    j--;
                }

                leaves[j] = i;
            }
        }

        Span<long> weights = stackalloc long[2 * n];
        Span<int> parents = stackalloc int[2 * n];

        for (var i = 0; i < n; i++) {
            weights[i] = counts[leaves[i]];
        }

        var leaf = 0;
        var node = n;
        var made = n;

        for (var step = 0; step < n - 1; step++) {
            var first = leaf < n && (node == made || weights[leaf] <= weights[node]) ? leaf++ : node++;
            var second = leaf < n && (node == made || weights[leaf] <= weights[node]) ? leaf++ : node++;

            weights[made] = weights[first] + weights[second];
            parents[first] = parents[second] = made++;
        }

        Span<int> depths = stackalloc int[2 * n];
        Span<int> perLength = stackalloc int[64];

        depths[made - 1] = 0;
        perLength.Clear();

        for (var i = made - 2; i >= 0; i--) {
            depths[i] = depths[parents[i]] + 1;
        }

        var deepest = 0;

        for (var i = 0; i < n; i++) {
            perLength[depths[i]]++;
            deepest = Math.Max(deepest, depths[i]);
        }

        for (var length = deepest; length > limit; length--) {
            while (perLength[length] > 0) {
                var shorter = length - 2;

                while (perLength[shorter] == 0) {
                    shorter--;
                }

                perLength[length] -= 2;
                perLength[length - 1]++;
                perLength[shorter + 1] += 2;
                perLength[shorter]--;
            }
        }

        lengths.Clear();

        var next = n - 1;

        for (var length = 1; length <= limit; length++) {
            for (var k = 0; k < perLength[length]; k++) {
                lengths[leaves[next--]] = (byte)length;
            }
        }
    }

    private static void Codes(ReadOnlySpan<byte> lengths, Span<ushort> codes) {
        Span<int> counts = stackalloc int[16];
        Span<int> next = stackalloc int[16];

        counts.Clear();

        foreach (var length in lengths) {
            counts[length]++;
        }

        counts[0] = 0;

        for (int length = 1, code = 0; length < 16; length++) {
            code = (code + counts[length - 1]) << 1;
            next[length] = code;
        }

        for (var symbol = 0; symbol < lengths.Length; symbol++) {
            var length = lengths[symbol];

            if (length > 0) {
                codes[symbol] = (ushort)Reverse(next[length]++, length);
            }
        }
    }

    public static int Reverse(int code, int length) {
        var reversed = 0;

        for (var i = 0; i < length; i++) {
            reversed = reversed << 1 | code & 1;
            code >>= 1;
        }

        return reversed;
    }
}

public class Inflater(Stream input) {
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

    private static int Build(ReadOnlySpan<byte> codeLengths, int[] table) {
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
        start = 0;
        end = input.Read(buffer, 0, buffer.Length);

        return end > 0;
    }

    public static Corrupt Invalid(string message) =>
        new(message);

    public static Corrupt Truncated() =>
        new("Requires compressed data that doesn't end early.");
}

public abstract class ReadOnlyStream(Action closing) : Stream {
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        Read(buffer.AsSpan(offset, count));

    protected override void Dispose(bool disposing) {
        if (disposing) {
            closing();
        }

        base.Dispose(disposing);
    }

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) =>
        throw new NotSupportedException();

    public override void SetLength(long value) =>
        throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();
}

public class InflateStream(Stream input, bool zlib) : ReadOnlyStream(input.Dispose) {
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
                var method = Byte();
                var flags = Byte();

                if ((method & 0x0F) != 8 || method >> 4 > 7 || (method << 8 | flags) % 31 != 0) {
                    throw Inflater.Invalid("Requires zlib data, which starts with a deflate header.");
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

        if (zlib && (uint)(Byte() << 24 | Byte() << 16 | Byte() << 8 | Byte()) != adler) {
            throw Inflater.Invalid("Requires zlib data whose Adler-32 matches what it holds.");
        }

        return 0;
    }

    private int Byte() =>
        inflater.ReadByte() is var value and >= 0 ? value : throw Inflater.Truncated();
}

public class GunzipStream(Stream input) : ReadOnlyStream(input.Dispose) {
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
