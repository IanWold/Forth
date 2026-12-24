namespace Forth;

internal class Canvas {
    private const int Blank = 0x2800;

    private readonly long[] cells;
    private readonly int columns;
    private readonly int rows;

    public Canvas(int columns, int rows) {
        this.columns = columns;
        this.rows = rows;
        cells = new long[columns * rows];
        cells.AsSpan().Fill(' ');
    }

    public int Width => columns * 2;
    public int Height => rows * 4;
    public int Rows => rows;

    public void Line(int x1, int y1, int x2, int y2) =>
        Line(cells, columns, x1, y1, x2, y2);

    public static void Line(Span<long> cells, int columns, long x1, long y1, long x2, long y2) {
        var width = columns * 2L;
        var height = cells.Length / columns * 4L;
        var across = Math.Abs(x2 - x1);
        var down = -Math.Abs(y2 - y1);
        var stepX = x1 < x2 ? 1 : -1;
        var stepY = y1 < y2 ? 1 : -1;
        var error = across + down;

        while (true) {
            if (x1 >= 0 && x1 < width && y1 >= 0 && y1 < height) {
                ref var cell = ref cells[(int)(y1 / 4 * columns + x1 / 2)];
                var dots = cell is >= Blank and < Blank + 256 ? cell - Blank : 0;

                cell = Blank + (dots | (y1 % 4, x1 % 2) switch {
                    (3, 0) => 0x40,
                    (3, _) => 0x80,
                    (var dot, 0) => 1L << (int)dot,
                    (var dot, _) => 8L << (int)dot,
                });
            }

            if (x1 == x2 && y1 == y2) {
                return;
            }

            var twice = 2 * error;

            if (twice >= down) {
                error += down;
                x1 += stepX;
            }

            if (twice <= across) {
                error += across;
                y1 += stepY;
            }
        }
    }

    public string Row(int row) {
        Span<char> text = stackalloc char[columns];

        for (var column = 0; column < columns; column++) {
            text[column] = (char)cells[row * columns + column];
        }

        return text.TrimEnd().ToString();
    }
}
