using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Forth;

internal class Picture(int width, int height) {
    private class Mark {
        public double[]? Points { get; init; }
        public string? Text { get; init; }
        public double X { get; init; }
        public double Y { get; init; }
        public double Across { get; init; }
        public double Down { get; init; }
        public double Thickness { get; init; }
        public byte Gray { get; init; }
        public bool Right { get; init; }
    }

    public const int MaxPixels = 1 << 24;

    private readonly List<Mark> marks = [];

    public int Width => width;
    public int Height => height;

    public void Path(double[] points, double thickness, byte gray) =>
        marks.Add(new Mark { Points = points, Thickness = thickness, Gray = gray });

    public void Box(double x, double y, double across, double down, byte gray) =>
        marks.Add(new Mark { X = x, Y = y, Across = across, Down = down, Gray = gray });

    public void Text(double x, double baseline, string text, bool right = false) =>
        marks.Add(new Mark { X = x, Y = baseline, Text = text, Right = right });

    public string ToSvg() {
        var svg = new StringBuilder();

        svg.Append($"""
            <svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">
              <rect width="{width}" height="{height}" fill="white"/>

            """
        );

        foreach (var mark in marks) {
            if (mark.Points is { } points) {
                svg.Append("  <path d=\"");

                for (var i = 0; i < points.Length; i += 2) {
                    svg.Append(i == 0 ? "M" : " L").Append(Number(points[i])).Append(' ').Append(Number(points[i + 1]));
                }

                svg.Append($"\" fill=\"none\" stroke=\"{Color(mark.Gray)}\" stroke-width=\"{Number(mark.Thickness)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>\n");
            }
            else if (mark.Text is { } text) {
                svg.Append($"  <text x=\"{Number(mark.X)}\" y=\"{Number(mark.Y)}\" font-family=\"monospace\" font-size=\"17\"{(mark.Right ? " text-anchor=\"end\"" : "")} xml:space=\"preserve\">");

                foreach (var character in text) {
                    _ = character switch {
                        '&' => svg.Append("&amp;"),
                        '<' => svg.Append("&lt;"),
                        '>' => svg.Append("&gt;"),
                        < ' ' => svg.Append('?'),
                        _ => svg.Append(character),
                    };
                }

                svg.Append("</text>\n");
            }
            else {
                svg.Append($"  <rect x=\"{Number(mark.X)}\" y=\"{Number(mark.Y)}\" width=\"{Number(mark.Across)}\" height=\"{Number(mark.Down)}\" fill=\"{Color(mark.Gray)}\"/>\n");
            }
        }

        svg.Append("</svg>\n");

        return svg.ToString();
    }

    public byte[] ToPng() {
        var pixels = new long[width * height];
        pixels.AsSpan().Fill(255);

        foreach (var mark in marks) {
            if (mark.Points is { } points) {
                for (var i = 0; i + 1 < points.Length; i += 2) {
                    var from = Math.Max(i - 2, 0);

                    Stroke(pixels, width, points[from], points[from + 1], points[i], points[i + 1], mark.Thickness, mark.Gray);
                }
            }
            else if (mark.Text is { } text) {
                var count = 0;

                foreach (var _ in text.EnumerateRunes()) {
                    count++;
                }

                var left = (int)Math.Floor(mark.X) - (mark.Right ? count * Font.Width : 0);
                var top = (int)Math.Floor(mark.Y) - Font.Ascent;

                foreach (var rune in text.EnumerateRunes()) {
                    var glyph = Font.Glyph(rune.Value);

                    for (var row = 0; row < Font.Height; row++) {
                        for (var column = 0; column < Font.Width; column++) {
                            if ((glyph[row] >> (Font.Width - 1 - column) & 1) != 0) {
                                Paint(pixels, width, left + column, top + row, 1, 0);
                            }
                        }
                    }

                    left += Font.Width;
                }
            }
            else {
                var (x1, y1, x2, y2) = (mark.X, mark.Y, mark.X + mark.Across, mark.Y + mark.Down);

                for (var y = Math.Max(0, (int)Math.Floor(y1)); y < Math.Min(height, (int)Math.Ceiling(y2)); y++) {
                    for (var x = Math.Max(0, (int)Math.Floor(x1)); x < Math.Min(width, (int)Math.Ceiling(x2)); x++) {
                        Paint(pixels, width, x, y, (Math.Min(x + 1, x2) - Math.Max(x, x1)) * (Math.Min(y + 1, y2) - Math.Max(y, y1)), mark.Gray);
                    }
                }
            }
        }

        var raw = new byte[(width + 1) * height];

        for (var y = 0; y < height; y++) {
            for (var x = 0; x < width; x++) {
                raw[y * (width + 1) + 1 + x] = (byte)pixels[y * width + x];
            }
        }

        var compressed = Deflate.Zlib(raw);

        Span<byte> header = stackalloc byte[13];

        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);

        header[8] = 8;

        var png = new byte[8 + 12 + header.Length + 12 + compressed.Length + 12];
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

        signature.CopyTo(png);

        var at = Chunk(png, 8, "IHDR"u8, header);
        at = Chunk(png, at, "IDAT"u8, compressed);
        
        Chunk(png, at, "IEND"u8, []);

        return png;
    }

    public static void Stroke(Span<long> pixels, int width, double x1, double y1, double x2, double y2, double thickness, long gray) {
        var height = pixels.Length / width;
        var reach = thickness / 2 + 0.5;
        var (dx, dy) = (x2 - x1, y2 - y1);
        var squared = dx * dx + dy * dy;
        var spread = dy == 0 ? double.PositiveInfinity : reach * (Math.Abs(dx) + Math.Abs(dy)) / Math.Abs(dy) + 1;
        var top = Math.Max(0, Math.Floor(Math.Min(y1, y2) - reach));
        var bottom = Math.Min(height - 1, Math.Ceiling(Math.Max(y1, y2) + reach));

        for (var y = (int)top; y <= bottom; y++) {
            var center = dy == 0 ? x1 : x1 + dx * Math.Clamp((y + 0.5 - y1) / dy, 0, 1);
            var left = (int)Math.Max(Math.Max(0, Math.Floor(Math.Min(x1, x2) - reach)), Math.Floor(center - spread));
            var right = (int)Math.Min(Math.Min(width - 1, Math.Ceiling(Math.Max(x1, x2) + reach)), Math.Ceiling(center + spread));

            for (var x = left; x <= right; x++) {
                var (px, py) = (x + 0.5 - x1, y + 0.5 - y1);
                var along = squared == 0 ? 0 : Math.Clamp((px * dx + py * dy) / squared, 0, 1);
                var distance = Math.Sqrt((px - along * dx) * (px - along * dx) + (py - along * dy) * (py - along * dy));

                Paint(pixels, width, x, y, Math.Clamp(reach - distance, 0, 1), gray);
            }
        }
    }

    private static void Paint(Span<long> pixels, int width, int x, int y, double coverage, long gray) {
        if (x >= 0 && x < width && y >= 0 && y < pixels.Length / width && coverage > 0) {
            ref var pixel = ref pixels[y * width + x];
            pixel = (long)Math.Min(pixel, Math.Round(255 - coverage * (255 - gray)));
        }
    }

    private static int Chunk(byte[] png, int at, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data) {
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(at), data.Length);
        type.CopyTo(png.AsSpan(at + 4));
        data.CopyTo(png.AsSpan(at + 8));
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(at + 8 + data.Length), Checksum.Crc32(png.AsSpan(at + 4, 4 + data.Length)));

        return at + 12 + data.Length;
    }

    private static string Number(double value) =>
        (Math.Round(value, 2) + 0.0).ToString("0.##", CultureInfo.InvariantCulture);

    private static string Color(byte gray) =>
        $"#{gray:x2}{gray:x2}{gray:x2}";
}
