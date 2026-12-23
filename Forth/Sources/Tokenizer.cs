using System.Runtime.CompilerServices;

namespace Forth;

internal class Tokenizer(Memory memory) {
    private const int Index = State.In;

    private string text = "";
    private int[]? starts;
    private int[]? runes;
    private int offset;
    private long stored;
    private int start;
    private int end;

    public string Line => text;
    public int Length => starts is null ? text.Length : starts.Length - 1;
    public int Start => start;
    public int End => end;
    public long RuneStart => ToRune(start);
    public long RuneLength => ToRune(end) - ToRune(start);

    private int Offset {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get {
            var position = memory.Cells[Index];
            return position == stored ? offset : Seek(position);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set {
            offset = value;
            memory.Cells[Index] = stored = runes is null ? value : runes[value];
        }
    }

    public static bool IsPlain(ReadOnlySpan<char> text) =>
        !text.ContainsAnyInRange('\uD800', '\uDFFF');

    public void Reset(Source source, long position = 0) {
        memory.Cells[State.Blk] = source.Block;
        Reset(source.Text, source.Plain, position);
    }

    public void Reset(string line, bool plain, long position = 0) {
        text = line;

        if (plain) {
            starts = runes = null;
        }
        else {
            Map(line);
        }

        memory.Cells[Index] = stored = position;
        offset = position == 0 ? 0 : Seek(position);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<char> Next() {
        var offset = Offset;
        var span = text.AsSpan(offset);

        var first = 0;
        while (first < span.Length && span[first] <= ' ') {
            first++;
        }

        var last = first;
        while (last < span.Length && span[last] > ' ') {
            last++;
        }

        start = offset + first;
        end = offset + last;
        Offset = offset + Math.Min(last + 1, span.Length);

        return span[first..last];
    }

    public ReadOnlySpan<char> Next(char delimiter) {
        var offset = Offset;
        while (offset < text.Length && text[offset] == delimiter) {
            offset++;
        }

        Offset = offset;
        return ReadUntil(delimiter, out _);
    }

    public ReadOnlySpan<char> ReadUntil(char delimiter, char escape, out bool found) {
        var offset = Offset;
        var rest = text.AsSpan(offset);
        start = offset;

        for (var i = 0; i < rest.Length; i++) {
            if (rest[i] == escape) {
                i++;
            }
            else if (rest[i] == delimiter) {
                found = true;
                end = offset + i;
                Offset = offset + i + 1;
                return rest[..i];
            }
        }

        found = false;
        end = text.Length;
        Offset = text.Length;

        return rest;
    }

    public ReadOnlySpan<char> ReadUntil(char delimiter, out bool found) {
        var offset = Offset;
        var rest = text.AsSpan(offset);
        var count = rest.IndexOf(delimiter);
        found = count >= 0;
        start = offset;

        if (found) {
            end = offset + count;
            Offset = offset + count + 1;
            return rest[..count];
        }

        end = text.Length;
        Offset = text.Length;

        return rest;
    }

    public void SkipLine() =>
        Offset = text.Length;

    private void Map(string line) {
        var runeStarts = new List<int>(line.Length + 1);
        runes = new int[line.Length + 1];

        for (var i = 0; i < line.Length;) {
            var width = char.IsSurrogatePair(line, i) ? 2 : 1;
            runes[i] = runes[i + width - 1] = runeStarts.Count;
            runeStarts.Add(i);
            i += width;
        }

        runes[line.Length] = runeStarts.Count;

        runeStarts.Add(line.Length);

        starts = [.. runeStarts];
    }

    private int ToRune(int value) =>
        runes is null ? value : runes[value];

    private int Seek(long position) {
        if ((ulong)position > (ulong)Length) {
            position = position < 0 ? 0 : Length;
        }

        offset = starts is null ? (int)position : starts[position];
        stored = memory.Cells[Index];
        
        return offset;
    }
}
