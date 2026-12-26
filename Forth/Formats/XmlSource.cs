using System.Text;

namespace Forth;

internal class XmlSource(Fid file, State state) {
    private const int Chunk = 8192;

    private readonly long[] codes = new long[Chunk];
    private char[] buffer = new char[4 * Chunk];
    private int length;
    private int lines;
    private int columns;
    private long settled;
    private bool ended;

    public int Start { get; set; }

    public long Offset => settled + Start;

    public int Lines => lines;

    public int Columns => columns;

    public ReadOnlySpan<char> Text => buffer.AsSpan(0, length);

    public bool More() {
        if (ended) {
            return false;
        }

        if (state.Interrupted && state.Scheduler.Check() is Error error) {
            throw new Interruption(error);
        }

        if (length - Start >= Memory.Limit) {
            var (line, column) = XmlTokenizer.Where(Text[..Start], lines, columns);

            throw new InsufficientMemoryException($"Requires XML with at most {Memory.Limit} characters in each tag and between any two tags, but the part at line {line}, column {column} has more.");
        }

        if (buffer.Length - length < 2 * Chunk) {
            Array.Resize(ref buffer, Math.Max(buffer.Length * 2, length + 2 * Chunk));
        }

        var count = file.Read(codes);

        if (count == 0) {
            ended = true;

            return false;
        }

        foreach (var code in codes.AsSpan(0, count)) {
            if ((ulong)code < 0xD800) {
                buffer[length++] = (char)code;
            }
            else {
                var rune = code <= 0x10FFFF && Rune.IsValid((int)code)
                    ? new Rune((int)code)
                    : Rune.ReplacementChar;
                length += rune.EncodeToUtf16(buffer.AsSpan(length));
            }
        }

        return true;
    }

    public int Settle(int position) {
        if (position < Chunk && position < length) {
            return position;
        }

        var gone = buffer.AsSpan(0, position);
        var newline = gone.LastIndexOf('\n');

        if (newline < 0) {
            columns += XmlTokenizer.Width(gone);
        }
        else {
            lines += gone.Count('\n');
            columns = XmlTokenizer.Width(gone[(newline + 1)..]);
        }

        buffer.AsSpan(position, length - position).CopyTo(buffer);
        length -= position;
        settled += position;

        return 0;
    }
}
