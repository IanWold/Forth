namespace Forth;

internal class JsonWriter {
    public long Length { get; private set; }
    public Stack<char> Open { get; } = new();
    public long Last { get; private set; }
    public long Significant { get; private set; }

    private bool quoted;
    private bool escaped;

    public bool Ended => Open.Count == 0 && Significant != 0 && Last != '\n' && !quoted;

    public void Drain(bool ended) {
        Length = 0;

        if (ended) {
            Last = '\n';
        }
    }

    public void Scan(ReadOnlySpan<long> cells) {
        foreach (var cell in cells) {
            if (quoted) {
                if (escaped) {
                    escaped = false;
                }
                else if (cell == '\\') {
                    escaped = true;
                }
                else if (cell == '"') {
                    quoted = false;
                }
            }
            else if (cell == '"') {
                quoted = true;
            }
            else if (cell is '{' or '[') {
                Open.Push((char)cell);
            }
            else if (cell is '}' or ']' && Open.Count > 0) {
                Open.Pop();
            }

            Last = cell;

            if (cell is not (' ' or '\t' or '\n' or '\r')) {
                Significant = cell;
            }
        }

        Length += cells.Length;
    }
}
