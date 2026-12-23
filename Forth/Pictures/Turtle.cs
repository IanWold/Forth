namespace Forth;

internal class Turtle {
    public List<(double X1, double Y1, double X2, double Y2)> Lines { get; } = [];
    public double X { get; private set; }
    public double Y { get; private set; }
    public long Heading { get; private set; }
    public bool PenDown { get; set; } = true;

    public void Move(double distance) {
        var (sin, cos) = Math.SinCos(Heading * Math.PI / 180);

        GoTo(X + distance * Math.Round(sin, 15), Y + distance * Math.Round(cos, 15));
    }

    public void Turn(long degrees) =>
        Heading = ((Heading + degrees % 360) % 360 + 360) % 360;

    public void Home() {
        GoTo(0, 0);
        Heading = 0;
    }

    public void Erase() {
        Lines.Clear();
        X = Y = 0;
        Heading = 0;
        PenDown = true;
    }

    public (double Left, double Bottom, double Right, double Top) Bounds() {
        if (Lines.Count == 0) {
            return (0, 0, 0, 0);
        }

        var (left, bottom, right, top) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);

        foreach (var (x1, y1, x2, y2) in Lines) {
            left = Math.Min(left, Math.Min(x1, x2));
            bottom = Math.Min(bottom, Math.Min(y1, y2));
            right = Math.Max(right, Math.Max(x1, x2));
            top = Math.Max(top, Math.Max(y1, y2));
        }

        return (left, bottom, right, top);
    }

    private void GoTo(double x, double y) {
        if (PenDown && (x != X || y != Y)) {
            Lines.Add((X, Y, x, y));
        }

        X = x;
        Y = y;
    }
}
