using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Forth;

internal static partial class Words {
    private static WordSet PictureWords() => new("Pictures") {
        ["PLOT", """
            ( xt -- ) ( F: r1 r2 -- )

            Draws a graph of the word with the execution token xt, for x from r1 to r2.
            The word takes ( F: x -- y ), so FSIN draws a sine wave:

                ' FSIN  0E  PI 2E F*  PLOT
                \  1 ┤          ⢀⡠⠒⠊⠉⠉⠉⠒⠤⡀
                \    │        ⢀⠔⠁        ⠈⠑⢄
                \    │       ⡔⠁             ⠣⡀
                \    │     ⢠⠊                ⠈⢆
                \    │    ⡰⠁                   ⠱⡀
                \    │  ⢀⠜                      ⠘⢄
                \    │ ⢀⠎                        ⠈⢆
                \    │⢠⠃                           ⢣
                \    │⠁                             ⠱⡀                          ⢀⠎
                \    │                               ⠑⡄                        ⢠⠃
                \    │                                ⠘⢄                      ⡰⠁
                \    │                                 ⠈⢢                   ⢀⠜
                \    │                                   ⠑⡄                ⡠⠊
                \    │                                    ⠈⠢⡀            ⢀⠔⠁
                \    │                                      ⠑⢄⡀        ⢀⠔⠁
                \ -1 ┤                                        ⠈⠒⠤⣀⣀⣀⡠⠤⠊⠁

            The numbers on the left are the largest and smallest y.
            The graph is made of braille characters, which have eight dots each, so it's more detailed than letters would be.
            In a terminal, it fills the screen.
            Otherwise, such as when the output goes to a file, it's 60 characters wide and 16 lines high, so it comes out the same every time.

            A word of your own works too:

                : SQUARED ( F: x -- y )  FDUP F* ;
                : PARABOLA ( -- )  ['] SQUARED  -2E 2E  PLOT ;

            Where the word leaves a number that isn't finite, such as FLN does for 0, the graph has a gap.
            SAVE-CHART saves the graph as a picture.

            It throws exception -24 if the word doesn't leave a finite number for any x from r1 to r2.

            PLOT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PLOT-DATA, SAVE-CHART, SPARKLINE, DRAW, FSIN
            """
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                if (state.Floats.Count < 2) {
                    return Errors.FloatsUnderflow(2);
                }

                if (!state.TryGetWord(state.Stack.Pop(), out var word)) {
                    return Errors.Token();
                }

                var floats = state.Floats;
                var last = floats.Pop();
                var first = floats.Pop();
                var (columns, rows) = PictureSize(state, margin: 12);
                var values = new double[columns * 2];

                for (var index = 0; index < values.Length; index++) {
                    floats.Push(double.Lerp(first, last, index / (values.Length - 1.0)));

                    var result = word.Call(state);

                    if (result is Ok && floats.Count < 1) {
                        result = Errors.FloatsUnderflow(1);
                    }

                    if (result is not Ok) {
                        return result;
                    }

                    values[index] = floats.Pop();
                }

                return Plot(state, values, columns, rows, "Requires a word that leaves a finite number for some x from r1 to r2.");
            }),

        ["PLOT-DATA", """
            ( addr u -- )

            Draws a line graph of the u floating-point numbers in the cells starting at addr, from the first on the left to the last on the right.

                VECTOR VALUE TEMPS
                12E TEMPS FPUSH  15E TEMPS FPUSH  19E TEMPS FPUSH  23E TEMPS FPUSH  21E TEMPS FPUSH  16E TEMPS FPUSH
                TEMPS CELL+ TEMPS @ PLOT-DATA
                \ 23 ┤                                  ⡠⠊⠑⠢⢄⡀
                \    │                                ⡠⠊     ⠈⠑⠢⠤⣀
                \    │                              ⡠⠊            ⠉⠒⠤⣀
                \    │                            ⡠⠊                  ⠱⡀
                \    │                          ⡠⠊                     ⠈⠢⡀
                \    │                        ⡠⠊                         ⠑⢄
                \    │                      ⡠⠊                             ⠱⡀
                \    │                    ⡠⠊                                ⠈⠢⡀
                \    │                 ⢀⠤⠊                                    ⠑⢄
                \    │               ⢀⠔⠁                                        ⠱⡀
                \    │             ⢀⠔⠁                                           ⠈
                \    │           ⣀⠔⠁
                \    │        ⢀⠤⠊
                \    │     ⢀⠤⠊⠁
                \    │  ⢀⡠⠒⠁
                \ 12 ┤⡠⠔⠁

            The graph is the same as PLOT's, with the largest and smallest numbers on the left, and it's the same size: as large as the screen in a terminal, and otherwise 60 characters wide and 16 lines high.
            FPUSH puts floating-point numbers in a vector, as that example does, and a column read from a CSV file works the same way.
            Where a number isn't finite, such as NaN, the line has a gap.
            SAVE-CHART saves the graph as a picture.

            It throws exception -24 if none of the numbers is finite.

            PLOT-DATA isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PLOT, HISTOGRAM, SPARKLINE, FPUSH, SAVE-CHART
            """
        ] =
            Region((state, address, length) => {
                var values = MemoryMarshal.Cast<long, double>(state.Memory.Span(address, length)).ToArray();
                var (columns, rows) = PictureSize(state, margin: 12);

                return Plot(state, values.Length == 1 ? [values[0], values[0]] : values, columns, rows, "Requires at least one finite number.");
            }),

        ["HISTOGRAM", """
            ( addr u1 u2 -- )

            Shares the range of the u1 floating-point numbers in the cells starting at addr into u2 parts of the same width, and draws a bar for each part as long as the count of numbers in it.

                VECTOR VALUE TIMES
                : TIME ( F: r -- )  TIMES FPUSH ;
                12E TIME 15E TIME 11E TIME 31E TIME 18E TIME 14E TIME 13E TIME 16E TIME 22E TIME 12E TIME
                TIMES CELL+ TIMES @ 4 HISTOGRAM
                \ 11 – 16 ██████████████████████████████████████████████████ 6
                \ 16 – 21 ████████████████▋ 2
                \ 21 – 26 ████████▍ 1
                \ 26 – 31 ████████▍ 1

            The parts go from the smallest number to the largest.
            Each one includes the number at its lower end, and the last one includes the largest number too, as NumPy's histogram does.
            Bars are made of blocks that grow in eighths of a character, so small differences show.
            In a terminal the lines are as wide as the screen, and otherwise they're 60 characters wide.
            Numbers that aren't finite, such as NaN, aren't counted.
            SAVE-CHART saves the chart as a picture.

            It throws exception -24 if u2 is 0 or more than 1000, or if none of the numbers is finite.

            HISTOGRAM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BAR-CHART, PLOT-DATA, FPERCENTILE, SAVE-CHART
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var bins = state.Stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                if (bins is < 1 or > 1000) {
                    return Errors.Argument($"Requires from 1 to 1000 parts, not {bins}.");
                }

                var values = MemoryMarshal.Cast<long, double>(state.Memory.Span(address, length));
                var low = double.PositiveInfinity;
                var high = double.NegativeInfinity;

                foreach (var value in values) {
                    if (double.IsFinite(value)) {
                        low = Math.Min(low, value);
                        high = Math.Max(high, value);
                    }
                }

                if (low > high) {
                    return Errors.Argument("Requires at least one finite number.");
                }

                if (low == high) {
                    (low, high) = (low - 0.5, high + 0.5);
                }

                var count = (int)bins;
                var step = (high - low) / count;
                var edges = new double[count + 1];
                var counts = new long[count];

                for (var bin = 0; bin < count; bin++) {
                    edges[bin] = bin * step + low;
                }

                edges[count] = high;

                foreach (var value in values) {
                    if (!double.IsFinite(value)) {
                        continue;
                    }

                    var bin = Math.Min((int)((value - low) / (high - low) * count), count - 1);

                    if (value < edges[bin]) {
                        bin--;
                    }
                    else if (value >= edges[bin + 1] && bin < count - 1) {
                        bin++;
                    }

                    counts[bin]++;
                }

                var digits = step > 0 && double.IsFinite(step) ? Math.Clamp(1 - (int)Math.Floor(Math.Log10(step)), 0, 15) : 0;
                var format = digits == 0 ? "0" : "0." + new string('#', digits);
                var names = new string[count + 1];
                var (startWidth, endWidth) = (0, 0);

                for (var edge = 0; edge <= count; edge++) {
                    names[edge] = (Math.Round(edges[edge], digits, MidpointRounding.AwayFromZero) + 0.0).ToString(format, CultureInfo.InvariantCulture);
                    startWidth = edge < count ? Math.Max(startWidth, names[edge].Length) : startWidth;
                    endWidth = edge > 0 ? Math.Max(endWidth, names[edge].Length) : endWidth;
                }

                var labels = new string[count];
                var amounts = new double[count];
                var numbers = new string[count];

                for (var bin = 0; bin < count; bin++) {
                    labels[bin] = $"{names[bin].PadLeft(startWidth)} – {names[bin + 1].PadLeft(endWidth)}";
                    amounts[bin] = counts[bin];
                    numbers[bin] = counts[bin].ToString(CultureInfo.InvariantCulture);
                }

                Bars(state, labels, amounts, numbers);

                return Result.Ok;
            }),

        ["BAR-CHART", """
            ( table -- )

            Draws a bar for each key in the table, as long as the number stored under it, with the key on the left and the number after the bar.

                TABLE VALUE FRUIT
                12 S" apples" FRUIT TABLE!  3 S" pears" FRUIT TABLE!  7 S" plums" FRUIT TABLE!
                FRUIT BAR-CHART
                \ apples ██████████████████████████████████████████████████ 12
                \ pears  ████████████▌ 3
                \ plums  █████████████████████████████▏ 7

            The bars go in the order of the keys, which EACH-KEY goes through too, so sort the table first to put the longest bar at the top:

                FRUIT ' > SORT-TABLE  FRUIT BAR-CHART
                \ apples ██████████████████████████████████████████████████ 12
                \ plums  █████████████████████████████▏ 7
                \ pears  ████████████▌ 3

            Bars are made of blocks that grow in eighths of a character, so small differences show.
            A number that's 0 or less has no bar.
            In a terminal the lines are as wide as the screen, and otherwise they're 60 characters wide.
            SAVE-CHART saves the chart as a picture.

            BAR-CHART isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SORT-TABLE, HISTOGRAM, TABLE, SAVE-CHART
            """
        ] =
            Take((state, handle) => {
                if (!state.Memory.TryGetHandle<Table>(handle, out var table)) {
                    return NotTable();
                }

                var entries = table.ToArray();
                var labels = new string[entries.Length];
                var amounts = new double[entries.Length];
                var numbers = new string[entries.Length];

                for (var i = 0; i < entries.Length; i++) {
                    labels[i] = entries[i].Key;
                    amounts[i] = entries[i].Value;
                    numbers[i] = entries[i].Value.ToString(CultureInfo.InvariantCulture);
                }

                Bars(state, labels, amounts, numbers);

                return Result.Ok;
            }),

        ["SAVE-CHART", """
            ( addr u -- )

            Saves the last chart that PLOT, PLOT-DATA, HISTOGRAM or BAR-CHART drew in this task in the file named by the string, as a PNG or an SVG picture, whichever the name ends in.

                TABLE VALUE VOTES
                7 S" yes" VOTES TABLE!  3 S" no" VOTES TABLE!
                VOTES BAR-CHART
                \ yes ██████████████████████████████████████████████████████ 7
                \ no  ███████████████████████▏ 3
                S" votes.png" SAVE-CHART
                S" votes.svg" SAVE-CHART

            The picture is the same chart drawn with lines and filled bars instead of characters, so it's sharper, and it can go in a web page or a report.
            Any program that shows pictures can open a PNG, and an SVG can be scaled to any size without getting blurry.
            A line of more numbers than the picture has pixels across keeps the first, last, lowest and highest of them in each column of pixels, so it looks the same and the file stays small.
            The labels in a PNG use a font with the characters of Latin-1, and other characters show as ?.
            If there's no file with that name, it makes one, and otherwise it replaces what was in it.

            It throws exception -24 if this task hasn't drawn a chart, if the name doesn't end in .png or .svg, or if a PNG would have more than 16777216 pixels, and exception -37 if it can't write the file.

            SAVE-CHART isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CHART>SVG, PLOT, PLOT-DATA, HISTOGRAM, BAR-CHART, SAVE-PNG
            """
        ] =
            Text((state, name) => {
                if (state.Job.Chart is not { } chart) {
                    return Errors.Argument("Requires a chart, so draw one first with PLOT, PLOT-DATA, HISTOGRAM or BAR-CHART.");
                }

                if (name.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) {
                    return SavePicture(state, name, Encoding.UTF8.GetBytes(chart.ToSvg()));
                }

                if (!name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) {
                    return Errors.Argument("Requires a file name that ends in .png or .svg.");
                }

                if ((long)chart.Width * chart.Height > Picture.MaxPixels) {
                    return Errors.Argument($"Requires a chart of at most {Picture.MaxPixels} pixels for a PNG, so save it as an SVG instead.");
                }

                return SavePicture(state, name, chart.ToPng());
            }),

        ["CHART>SVG", """
            ( -- addr u )

            Leaves the last chart that PLOT, PLOT-DATA, HISTOGRAM or BAR-CHART drew in this task as the text of an SVG picture, the same picture that SAVE-CHART saves in a file ending in .svg.

                TABLE VALUE VOTES
                7 S" yes" VOTES TABLE!  3 S" no" VOTES TABLE!
                VOTES BAR-CHART
                \ yes ██████████████████████████████████████████████████████ 7
                \ no  ███████████████████████▏ 3
                CHART>SVG 4 MIN TYPE  \ <svg

            The text can go straight into a web page, since a page can hold an SVG picture as it is, or into a file of its own.
            The charts print as they draw, so to make one for a page without printing it, draw it inside >STRING-EXECUTE and give back the text that leaves:

                : DRAW-VOTES ( -- )  VOTES BAR-CHART ;
                ' DRAW-VOTES >STRING-EXECUTE DROP FREE THROW
                CHART>SVG NIP 0> .  \ -1

            The chart belongs to the task that drew it, so tasks that draw at the same time, such as the ones that HTTP-SERVE starts, each get their own.

            It throws exception -24 if this task hasn't drawn a chart, and -59 if the text would be longer than a string can hold.

            CHART>SVG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SAVE-CHART, BAR-CHART, PLOT, >STRING-EXECUTE
            """,
            Lifetime.ShortLived()
        ] =
            new(state => {
                if (state.Job.Chart is not { } chart) {
                    return Errors.Argument("Requires a chart, so draw one first with PLOT, PLOT-DATA, HISTOGRAM or BAR-CHART.");
                }

                if (state.Transient(chart.ToSvg(), out var address, out var length) is Error error) {
                    return error;
                }

                state.Stack.Push(address, length);

                return Result.Ok;
            }),

        ["SPARKLINE", """
            ( addr u -- )

            Prints the u numbers in the cells starting at addr as a row of bars, one for each number, from ▁ for the smallest to █ for the largest.

                CREATE SALES  3 , 5 , 9 , 4 , 12 , 7 ,
                SALES 6 SPARKLINE  \ ▁▃▆▂█▄


            It's a quick way to see how numbers rise and fall, such as temperatures or how long a job takes, in a single line.
            It doesn't start a new line, so a label can go before or after it:

                ." Sales " SALES 6 SPARKLINE ."  this week"  \ Sales ▁▃▆▂█▄ this week


            It works on the items of a vector too, since they're cells:

                VECTOR VALUE TIMES
                40 TIMES PUSH  42 TIMES PUSH  95 TIMES PUSH  41 TIMES PUSH
                TIMES CELL+ TIMES @ SPARKLINE  \ ▁▁█▁


            When all the numbers are the same, all the bars are the lowest one.

            SPARKLINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PLOT-DATA, PLOT, VECTOR, TYPE
            """
        ] =
            Region((state, address, length) => {
                var values = state.Memory.Span(address, length);

                if (values.IsEmpty) {
                    return;
                }

                var low = values[0];
                var high = values[0];

                foreach (var value in values) {
                    low = Math.Min(low, value);
                    high = Math.Max(high, value);
                }

                var span = (Int128)high - low;
                var bars = new char[length];

                for (var index = 0; index < length; index++) {
                    bars[index] = "▁▂▃▄▅▆▇█"[span == 0 ? 0 : (int)((((Int128)values[index] - low) * 14 + span) / (span * 2))];
                }

                state.Output.Write(bars);
            }),

        ["DRAWING-SIZE", """
            ( n -- u1 u2 )

            Leaves the columns u1 and rows u2 of characters that a drawing can fill, keeping n columns free beside it for labels.

                0 DRAWING-SIZE . .  \ 16 60

            In a terminal, it's as large as the screen allows, and otherwise, such as when the output goes to a file, it's 60 columns by 16 rows, so a drawing comes out the same every time.
            In a terminal, u1 is at least 4 and u2 at least 2, however small the screen.
            DRAW and PLOT fit their drawings to it.

            It throws exception -24 if n is negative.

            DRAWING-SIZE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BRAILLE-LINES, FORM
            """
        ] =
            Take((state, margin) => {
                if (margin < 0) {
                    return Errors.Argument("Requires a number of columns that isn't negative.");
                }

                var (columns, rows) = PictureSize(state, (int)Math.Min(margin, int.MaxValue / 2));

                state.Stack.Push(columns, rows);

                return Result.Ok;
            }),

        ["BRAILLE-LINES", """
            ( addr1 u1 addr2 u2 u3 -- ) ( F: r1 r2 r3 r4 -- )

            Draws the u1 lines at addr1 as lines of dots, in the u2 characters at addr2, which are rows of u3 characters each.
            Each line is four floats, the x and y of one end and then of the other, and a point lands on the dot at column (x - r1) × r3 and row (y - r2) × r4, rounded to the nearest.

                CREATE ROWS  20 CHARS ALLOT  ROWS 20 BL FILL
                CREATE ENDS  4 FLOATS ALLOT
                0E ENDS F!  0E ENDS FLOAT+ F!  1E ENDS 2 FLOATS + F!  1E ENDS 3 FLOATS + F!
                ENDS 1 ROWS 20 10  0E 0E 19E 7E BRAILLE-LINES
                ROWS 10 TYPE CR ROWS 10 + 10 TYPE
                \ ⠉⠒⠢⢄⣀
                \      ⠉⠑⠢⠤⣀

            Each character is a braille character, with two columns of four dots, so the u2 characters are 2 × u3 dots across and 4 × u2 / u3 dots down, counting from 0 at the top left.
            A character that isn't a braille character, such as a space, has no dots, so start with spaces, as BL FILL does there.
            The dots of a line join the ones already there, and dots that would fall outside are left out.
            Braille characters show in any terminal and in most fonts, so it's a way to draw in more detail than whole characters allow, as DRAW and PLOT do.

            It throws exception -24 if u3 is 0, or if a dot's column or row is beyond 2147483647 either way, and -9 if the u1 lines aren't all in memory.

            BRAILLE-LINES isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DRAWING-SIZE, STROKE, DRAW, PLOT
            """
        ] =
            new(state => {
                var stack = state.Stack;
                var floats = state.Floats;

                if (stack.Count < 5) {
                    return Errors.Underflow(5);
                }

                if (floats.Count < 4) {
                    return Errors.FloatsUnderflow(4);
                }

                var columns = stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var count = stack.Pop();
                var lines = stack.Pop();
                var (down, across, top, left) = (floats.Pop(), floats.Pop(), floats.Pop(), floats.Pop());

                if ((ulong)count > int.MaxValue / 4 || !state.Memory.Contains(lines, count * 4)) {
                    return Errors.Range();
                }

                if (columns <= 0) {
                    return Errors.Argument("Requires at least 1 character a row.");
                }

                var rows = columns > length ? 0 : length / columns;
                var cells = state.Memory.Span(address, (int)(rows * columns));
                var points = MemoryMarshal.Cast<long, double>(state.Memory.Span(lines, (int)count * 4));

                for (var index = 0; index < points.Length; index += 4) {
                    var (x1, y1, x2, y2) = (Math.Round((points[index] - left) * across), Math.Round((points[index + 1] - top) * down), Math.Round((points[index + 2] - left) * across), Math.Round((points[index + 3] - top) * down));

                    if (!(Math.Max(Math.Max(Math.Abs(x1), Math.Abs(y1)), Math.Max(Math.Abs(x2), Math.Abs(y2))) <= int.MaxValue)) {
                        return Errors.Argument("Requires dots from -2147483647 to 2147483647.");
                    }

                    if (rows > 0 && !(x1 < 0 && x2 < 0 || y1 < 0 && y2 < 0 || x1 >= columns * 2 && x2 >= columns * 2 || y1 >= rows * 4 && y2 >= rows * 4)) {
                        Canvas.Line(cells, (int)columns, (long)x1, (long)y1, (long)x2, (long)y2);
                    }
                }

                return Result.Ok;
            }),

        ["STROKE", """
            ( u1 addr u2 u3 -- ) ( F: r1 r2 r3 r4 r5 -- )

            Draws a line r5 pixels wide, from the point at x r1 and y r2 to the one at x r3 and y r4, in the gray u1, on the picture in the u2 cells at addr, which are rows of u3 pixels each.

                CREATE PICTURE  64 CELLS ALLOT  PICTURE 64 255 FILL
                : .ROW ( u -- )  8 * PICTURE +  8 0 DO  DUP I + @ .  LOOP DROP ;
                0 PICTURE 64 8  1E 4E 7E 4E 2E STROKE
                3 .ROW  \ 53 0 0 0 0 0 0 53

            Each cell is one pixel's gray, from 0 for black to 255 for white, and x and y count pixels from 0 at the top left, so the middle of the first pixel is at 0.5E 0.5E.
            The line has round ends, and its edges are smoothed, so a pixel that it only partly covers is drawn partly gray, which makes lines look smooth rather than jagged.
            A line only darkens pixels, so where lines cross, the darker one shows, and parts that fall outside the picture are left out.
            Fill the cells with 255 first for a white picture, as that example does.

            It throws exception -24 if u1 is more than 255, or u3 is 0.

            STROKE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BRAILLE-LINES, SAVE-PNG
            """
        ] =
            new(state => {
                var stack = state.Stack;

                if (stack.Count < 4) {
                    return Errors.Underflow(4);
                }

                if (state.Floats.Count < 5) {
                    return Errors.FloatsUnderflow(5);
                }

                var width = stack.Pop();

                if (!TryPopRegion(state, out var address, out var length)) {
                    return Errors.Range();
                }

                var gray = stack.Pop();
                var floats = state.Floats;
                var (thickness, y2, x2, y1, x1) = (floats.Pop(), floats.Pop(), floats.Pop(), floats.Pop(), floats.Pop());

                if ((ulong)gray > 255) {
                    return Errors.Argument("Requires a gray from 0 to 255.");
                }

                if (width <= 0) {
                    return Errors.Argument("Requires at least 1 pixel a row.");
                }

                if (length >= width) {
                    Picture.Stroke(state.Memory.Span(address, (int)(length / width * width)), (int)width, x1, y1, x2, y2, thickness, gray);
                }

                return Result.Ok;
            }),
    };

    private static Result Plot(State state, ReadOnlySpan<double> values, int columns, int rows, string empty) {
        static string Label(double value) {
            var rounded = double.Parse(value.ToString("G3", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) + 0.0;

            return rounded is 0 || Math.Abs(rounded) is >= 1e-4 and < 1e6
                ? rounded.ToString(CultureInfo.InvariantCulture)
                : rounded.ToString("0.##E+0", CultureInfo.InvariantCulture);
        }

        var low = double.PositiveInfinity;
        var high = double.NegativeInfinity;

        foreach (var value in values) {
            if (double.IsFinite(value)) {
                low = Math.Min(low, value);
                high = Math.Max(high, value);
            }
        }

        if (low > high) {
            return Errors.Argument(empty);
        }

        var canvas = new Canvas(columns, rows);
        var middle = canvas.Height / 2;
        var step = (canvas.Width - 1) / Math.Max(values.Length - 1.0, 1);
        var (previousX, previousY) = (-1, 0);

        for (var index = 0; index < values.Length; index++) {
            if (!double.IsFinite(values[index])) {
                previousX = -1;
                continue;
            }

            var x = (int)Math.Round(index * step);
            var y = high == low ? middle : (int)Math.Round((high / 2 - values[index] / 2) / (high / 2 - low / 2) * (canvas.Height - 1));

            canvas.Line(previousX < 0 ? x : previousX, previousX < 0 ? y : previousY, x, y);
            (previousX, previousY) = (x, y);
        }

        var top = Label(high);
        var bottom = Label(low);
        var (topRow, bottomRow) = high == low ? (middle / 4, middle / 4) : (0, canvas.Rows - 1);
        var width = Math.Max(top.Length, bottom.Length);

        state.Output.EndLine();

        for (var row = 0; row < canvas.Rows; row++) {
            var label = row == topRow ? top : row == bottomRow ? bottom : "";

            state.Output.WriteLine($"{label.PadLeft(width)} {(label is "" ? '│' : '┤')}{canvas.Row(row)}");
        }

        var picture = new Picture(640, 320);
        var axis = 26.5 + width * Font.Width;
        var (left, right, upper, lower, level) = (axis + 10, 624.0, 23.5, 296.5, 159.5);
        var (topY, bottomY) = high == low ? (level, level) : (upper, lower);

        picture.Path([axis, upper, axis, lower], 1, 0x88);
        picture.Path([axis - 5, topY, axis, topY], 1, 0x88);
        picture.Text(axis - 10.5, topY + 6.5, top, right: true);

        if (high != low) {
            picture.Path([axis - 5, bottomY, axis, bottomY], 1, 0x88);
            picture.Text(axis - 10.5, bottomY + 6.5, bottom, right: true);
        }

        var spacing = Math.Max(values.Length - 1, 1);
        var points = new double[Math.Min(values.Length, 4 * 640) * 2];
        var count = 0;
        var column = -1;
        var (first, lowest, highest, last) = (0, 0, 0, 0);

        for (var index = 0; index <= values.Length; index++) {
            var finite = index < values.Length && double.IsFinite(values[index]);

            if (finite && (int)X(index) == column) {
                lowest = values[index] < values[lowest] ? index : lowest;
                highest = values[index] > values[highest] ? index : highest;
                last = index;
                continue;
            }

            if (column >= 0) {
                var added = -1;

                foreach (var kept in (ReadOnlySpan<int>)[first, Math.Min(lowest, highest), Math.Max(lowest, highest), last]) {
                    if (kept != added) {
                        points[count++] = X(kept);
                        points[count++] = high == low ? level : upper + (high / 2 - values[kept] / 2) / (high / 2 - low / 2) * (lower - upper);
                        added = kept;
                    }
                }
            }

            if (finite) {
                (first, lowest, highest, last, column) = (index, index, index, index, (int)X(index));
            }
            else {
                if (count > 0) {
                    picture.Path(points[..count], 2, 0);
                }

                (count, column) = (0, -1);
            }
        }

        state.Job.Chart = picture;

        return Result.Ok;

        double X(int index) =>
            left + index * (right - left) / spacing;
    }

    private static void Bars(State state, string[] labels, double[] amounts, string[] numbers) {
        var labelWidth = 0;
        var numberWidth = 0;
        var most = 0.0;

        for (var i = 0; i < labels.Length; i++) {
            labelWidth = Math.Max(labelWidth, Output.Columns(labels[i]));
            numberWidth = Math.Max(numberWidth, numbers[i].Length);
            most = Math.Max(most, amounts[i]);
        }

        var barWidth = Math.Max(PictureSize(state, margin: 0).Columns - labelWidth - numberWidth - 2, 10);

        if (labels.Length > 0) {
            state.Output.EndLine();
        }

        for (var i = 0; i < labels.Length; i++) {
            var eighths = amounts[i] > 0 ? Math.Max(1, (int)Math.Round(amounts[i] / most * barWidth * 8)) : 0;
            var bar = new string('█', eighths / 8) + (eighths % 8 == 0 ? "" : "▏▎▍▌▋▊▉"[eighths % 8 - 1].ToString());

            state.Output.WriteLine($"{labels[i]}{new string(' ', labelWidth - Output.Columns(labels[i]))} {bar} {numbers[i]}");
        }

        var barLeft = 26 + labelWidth * Font.Width;
        var picture = new Picture(barLeft + 408 + numberWidth * Font.Width + 16, 32 + 28 * labels.Length);

        for (var i = 0; i < labels.Length; i++) {
            var top = 16 + 28 * i;
            var length = amounts[i] > 0 ? Math.Max(1, Math.Round(amounts[i] / most * 400)) : 0;

            if (length > 0) {
                picture.Box(barLeft, top + 4, length, 20, 0x44);
            }

            picture.Text(16, top + 21, labels[i]);
            picture.Text(barLeft + length + 8, top + 21, numbers[i]);
        }

        state.Job.Chart = picture;
    }

    private static Result SavePicture(State state, string name, ReadOnlySpan<byte> bytes) {
        if (state.Inspecting) {
            return Errors.Inspecting();
        }

        try {
            File.WriteAllBytes(name, bytes);

            return Result.Ok;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
            return new Error(Errors.FileError, $"Unable to write {name}: {exception.Message}");
        }
    }

    private static (int Columns, int Rows) PictureSize(State state, int margin) =>
        state.Output.IsConsole && Console.WindowWidth is > 0 and var width && Console.WindowHeight is > 0 and var height
            ? (Math.Max(width - 1 - margin - state.Output.Margin.Length, 4), Math.Max(height - 2, 2))
            : (60, 16);
}
