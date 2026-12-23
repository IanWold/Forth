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

            Saves the last chart that PLOT, PLOT-DATA, HISTOGRAM or BAR-CHART drew in the file named by the string, as a PNG or an SVG picture, whichever the name ends in.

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

            It throws exception -24 if no chart has been drawn, if the name doesn't end in .png or .svg, or if a PNG would have more than 16777216 pixels, and exception -37 if it can't write the file.

            SAVE-CHART isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PLOT, PLOT-DATA, HISTOGRAM, BAR-CHART, SAVE-PNG
            """
        ] =
            Text((state, name) => {
                if (state.Graphics.Chart is not { } chart) {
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
    };

    private static WordSet TurtleWords() => new("Turtle graphics", "TURTLE") {
        ["TURTLE", """
            ( -- )

            Replaces the first word list in the search order with the TURTLE word list, which holds the words for turtle graphics.
            Use it after ALSO, so the words in FORTH can still be found:

                ALSO TURTLE ORDER
                \ Search order: TURTLE FORTH
                \ Compilation: FORTH

            The turtle carries a pen around a page.
            FORWARD and BACK move it, LEFT and RIGHT turn it, and it draws a line wherever it goes while its pen is down.
            DRAW shows the drawing, and SAVE-SVG and SAVE-PNG save it as a picture:

                : SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
                : SQUARES ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;

            PREVIOUS takes the TURTLE word list out of the search order again.
            HELP explains the words in it even when it isn't in the search order.

            It throws exception -50 if the search order is empty.

            TURTLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FORWARD, RIGHT, DRAW, SAVE-SVG, SAVE-PNG, ALSO, PREVIOUS
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "TURTLE"))),

        ["FORWARD", """
            ( n -- )

            Moves the turtle n steps the way it's facing, and draws a line along the way if its pen is down.

                100 FORWARD  90 RIGHT  50 FORWARD

            The turtle starts in the middle of the page, facing up, with its pen down.
            Steps are whole numbers, as in Logo.
            DRAW fits the drawing to the screen whatever its size, and SAVE-SVG and SAVE-PNG make each step a pixel.
            A negative n moves the turtle backward.

            FORWARD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BACK, RIGHT, LEFT, PEN-UP, DRAW, TURTLE
            """
        ] =
            Take((state, distance) => state.Graphics.Turtle.Move(distance)),

        ["BACK", """
            ( n -- )

            Moves the turtle n steps backward, without turning it around, and draws a line along the way if its pen is down.

                100 FORWARD  50 BACK

            BACK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FORWARD, HOME, TURTLE
            """
        ] =
            Take((state, distance) => state.Graphics.Turtle.Move(-(double)distance)),

        ["LEFT", """
            ( n -- )

            Turns the turtle n degrees to the left, which is counterclockwise.

                : TRIANGLE ( n -- )  3 0 DO  DUP FORWARD  120 LEFT  LOOP  DROP ;

            90 LEFT makes a quarter turn and 360 LEFT a whole one.
            Degrees are whole numbers, as in Logo, and a negative n turns the turtle right.

            LEFT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RIGHT, FORWARD, HOME, TURTLE
            """
        ] =
            Take((state, degrees) => state.Graphics.Turtle.Turn(-(degrees % 360))),

        ["RIGHT", """
            ( n -- )

            Turns the turtle n degrees to the right, which is clockwise.

                : SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;

            90 RIGHT makes a quarter turn and 360 RIGHT a whole one.
            Degrees are whole numbers, as in Logo, and a negative n turns the turtle left.

            RIGHT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: LEFT, FORWARD, HOME, TURTLE
            """
        ] =
            Take((state, degrees) => state.Graphics.Turtle.Turn(degrees)),

        ["PEN-UP", """
            ( -- )

            Lifts the turtle's pen, so it moves without drawing until PEN-DOWN.

                : GAP ( n -- )  PEN-UP FORWARD PEN-DOWN ;
                : DASHES ( -- )  5 0 DO  10 FORWARD  5 GAP  LOOP ;

            PEN-UP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PEN-DOWN, FORWARD, TURTLE
            """
        ] =
            Write(state => state.Graphics.Turtle.PenDown = false),

        ["PEN-DOWN", """
            ( -- )

            Puts the turtle's pen down after PEN-UP, so it draws as it moves again.

                : GAP ( n -- )  PEN-UP FORWARD PEN-DOWN ;

            The pen starts down.

            PEN-DOWN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PEN-UP, FORWARD, TURTLE
            """
        ] =
            Write(state => state.Graphics.Turtle.PenDown = true),

        ["HOME", """
            ( -- )

            Moves the turtle back to the middle of the page, facing up, where it started.

                100 FORWARD  90 RIGHT  100 FORWARD  HOME

            As in Logo, it draws a line on the way if the pen is down, so that example draws a triangle.
            Lift the pen first to go back without drawing:

                PEN-UP HOME PEN-DOWN

            HOME isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ERASE-DRAWING, PEN-UP, TURTLE
            """
        ] =
            Write(state => state.Graphics.Turtle.Home()),

        ["DRAW", """
            ( -- )

            Shows the turtle's drawing.
            This draws a star:

                : STAR ( n -- )  18 RIGHT  5 0 DO  DUP FORWARD  144 RIGHT  LOOP  DROP ;
                100 STAR DRAW
                \                 ⡜⡄
                \                ⢰⠁⢱
                \                ⡇  ⢇
                \               ⡸   ⠘⡄
                \              ⢠⠃    ⢱
                \              ⡎      ⢇
                \ ⠙⠫⡉⠉⠉⠉⠉⠉⠉⠉⠉⠉⡹⠉⠉⠉⠉⠉⠉⠉⠙⡍⠉⠉⠉⠉⠉⠉⠉⠉⠉⡩⠛⠁
                \   ⠈⠑⠤⡀     ⢠⠃        ⢱      ⣀⠔⠉
                \      ⠈⠒⢄   ⡜          ⢇  ⢀⠤⠊
                \         ⠉⠢⢴⠁          ⢘⡤⠒⠁
                \          ⢀⠇⠑⠢⣀      ⡠⠔⠁⢱
                \          ⡜    ⠑⠤⡀⢀⠔⠊    ⢇
                \         ⢰⠁    ⢀⠤⠊⠓⢄⡀    ⠘⡄
                \         ⡇   ⡠⠒⠁    ⠈⠢⢄   ⢱
                \        ⡸ ⣀⠔⠉          ⠉⠢⣀ ⢇
                \       ⢠⠧⠊                ⠑⠼⡄

            The drawing is made of braille characters, which have eight dots each, so it's more detailed than letters would be.
            It's scaled to fit: in a terminal, as large as the screen allows, and otherwise in 60 characters by 16 lines, so it comes out the same every time.
            DRAW leaves the drawing as it is, so the turtle can carry on and DRAW can show it again.
            It prints nothing if nothing has been drawn.

            DRAW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SAVE-SVG, SAVE-PNG, ERASE-DRAWING, FORWARD, PLOT, TURTLE
            """
        ] =
            new(state => {
                var turtle = state.Graphics.Turtle;

                if (turtle.Lines.Count == 0) {
                    return Result.Ok;
                }

                var (left, bottom, right, top) = turtle.Bounds();
                var (columns, rows) = PictureSize(state, margin: 0);
                var scale = Math.Min(
                    right > left ? (columns * 2 - 1) / (right - left) : double.PositiveInfinity,
                    top > bottom ? (rows * 4 - 1) / (top - bottom) : double.PositiveInfinity
                );
                var canvas = new Canvas(((int)Math.Round((right - left) * scale) + 2) / 2, ((int)Math.Round((top - bottom) * scale) + 4) / 4);

                foreach (var (x1, y1, x2, y2) in turtle.Lines) {
                    canvas.Line(
                        (int)Math.Round((x1 - left) * scale),
                        (int)Math.Round((top - y1) * scale),
                        (int)Math.Round((x2 - left) * scale),
                        (int)Math.Round((top - y2) * scale)
                    );
                }

                state.Output.EndLine();

                for (var row = 0; row < canvas.Rows; row++) {
                    state.Output.WriteLine(canvas.Row(row));
                }

                return Result.Ok;
            }),

        ["SAVE-SVG", """
            ( addr u -- )

            Saves the turtle's drawing in the file named by the string, as an SVG picture, which web browsers and drawing programs can open.

                50 FORWARD  90 RIGHT  50 FORWARD
                S" corner.svg" SAVE-SVG
                S" corner.svg" SLURP-FILE  2DUP TYPE  DROP FREE THROW
                \ <svg xmlns="http://www.w3.org/2000/svg" width="54" height="54" viewBox="-2 -52 54 54">
                \   <rect x="-2" y="-52" width="54" height="54" fill="white"/>
                \   <path d="M0 0 L0 -50 L50 -50" fill="none" stroke="black" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>
                \ </svg>

            Each step is a pixel, and the lines are black and 2 pixels wide on a white background.
            The picture is as large as the drawing, so it can be scaled to any size without getting blurry.
            If there's no file with that name, it makes one, and otherwise it replaces what was in it.

            It throws exception -37 if it can't write the file.

            SAVE-SVG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SAVE-PNG, DRAW, ERASE-DRAWING, TURTLE
            """
        ] =
            Region((state, address, length) => {
                static string Number(double value) =>
                    (Math.Round(value, 2) + 0.0).ToString("0.##", CultureInfo.InvariantCulture);

                var name = ReadText(state, address, length).ToString();
                var turtle = state.Graphics.Turtle;
                var (left, bottom, right, top) = turtle.Bounds();
                var (x, y, width, height) = (Number(left - 2), Number(-top - 2), Number(right - left + 4), Number(top - bottom + 4));
                var svg = new StringBuilder();

                svg.Append($"""
                    <svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="{x} {y} {width} {height}">
                      <rect x="{x}" y="{y}" width="{width}" height="{height}" fill="white"/>

                    """
                );

                if (turtle.Lines.Count > 0) {
                    var path = new StringBuilder();
                    (double, double)? end = null;

                    foreach (var (x1, y1, x2, y2) in turtle.Lines) {
                        if (end != (x1, y1)) {
                            path.Append($"M{Number(x1)} {Number(-y1)} ");
                        }

                        path.Append($"L{Number(x2)} {Number(-y2)} ");
                        end = (x2, y2);
                    }

                    svg.Append($"""
                          <path d="{path.ToString().TrimEnd()}" fill="none" stroke="black" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>

                        """
                    );
                }

                svg.Append("</svg>\n");

                return SavePicture(state, name, Encoding.UTF8.GetBytes(svg.ToString()));
            }),

        ["SAVE-PNG", """
            ( addr u -- )

            Saves the turtle's drawing in the file named by the string, as a PNG picture, which any program that shows pictures can open.

                50 FORWARD  90 RIGHT  50 FORWARD
                S" corner.png" SAVE-PNG

            It draws what SAVE-SVG does: each step is a pixel, and the lines are black and 2 pixels wide on a white background, with a margin of 2 pixels.
            A PNG has a fixed number of pixels, so it gets blurry when it's scaled up, which an SVG doesn't.
            If there's no file with that name, it makes one, and otherwise it replaces what was in it.

            It throws exception -24 if the picture would have more than 16777216 pixels, and exception -37 if it can't write the file.

            SAVE-PNG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SAVE-SVG, SAVE-CHART, DRAW, TURTLE
            """
        ] =
            Text((state, name) => {
                var turtle = state.Graphics.Turtle;
                var (left, bottom, right, top) = turtle.Bounds();

                if ((right - left + 4) * (top - bottom + 4) > Picture.MaxPixels) {
                    return Errors.Argument($"Requires a drawing of at most {Picture.MaxPixels} pixels, so save it with SAVE-SVG instead.");
                }

                var picture = new Picture((int)Math.Ceiling(right - left + 4), (int)Math.Ceiling(top - bottom + 4));

                foreach (var (x1, y1, x2, y2) in turtle.Lines) {
                    picture.Path([x1 - left + 2, top - y1 + 2, x2 - left + 2, top - y2 + 2], 2, 0);
                }

                return SavePicture(state, name, picture.ToPng());
            }),

        ["ERASE-DRAWING", """
            ( -- )

            Erases the turtle's drawing, and puts the turtle back in the middle of the page, facing up, with its pen down, ready to start a new one.

                100 FORWARD  ERASE-DRAWING  DRAW

            ERASE-DRAWING isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HOME, DRAW, TURTLE
            """
        ] =
            Write(state => state.Graphics.Turtle.Erase()),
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

        state.Graphics.Chart = picture;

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

        state.Graphics.Chart = picture;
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
