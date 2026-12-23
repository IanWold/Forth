namespace Forth;

internal class Canvas(int columns, int rows) {
    private readonly int[] cells = new int[columns * rows];

    public int Width => columns * 2;
    public int Height => rows * 4;
    public int Rows => rows;

    public void Dot(int x, int y) {
        if (x >= 0 && x < Width && y >= 0 && y < Height) {
            cells[y / 4 * columns + x / 2] |= (y % 4, x % 2) switch {
                (3, 0) => 0x40,
                (3, _) => 0x80,
                (var dot, 0) => 1 << dot,
                (var dot, _) => 8 << dot,
            };
        }
    }

    public void Line(int x1, int y1, int x2, int y2) {
        var across = Math.Abs(x2 - x1);
        var down = -Math.Abs(y2 - y1);
        var stepX = x1 < x2 ? 1 : -1;
        var stepY = y1 < y2 ? 1 : -1;
        var error = across + down;

        while (true) {
            Dot(x1, y1);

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
            text[column] = cells[row * columns + column] is var dots and not 0 ? (char)(0x2800 + dots) : ' ';
        }

        return text.TrimEnd().ToString();
    }
}
