using System.Globalization;
using System.Text;

namespace Forth;

public static partial class Words {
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

            It throws exception -24 if the word doesn't leave a finite number for any x from r1 to r2.

            PLOT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SPARKLINE, DRAW, FSIN
            """
        ] =
            new(state => {
                static string Label(double value) {
                    var rounded = double.Parse(value.ToString("G3", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) + 0.0;

                    return rounded is 0 || Math.Abs(rounded) is >= 1e-4 and < 1e6
                        ? rounded.ToString(CultureInfo.InvariantCulture)
                        : rounded.ToString("0.##E+0", CultureInfo.InvariantCulture);
                }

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
                var canvas = new Canvas(columns, rows);
                var values = new double[canvas.Width];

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

                var low = double.PositiveInfinity;
                var high = double.NegativeInfinity;

                foreach (var value in values) {
                    if (double.IsFinite(value)) {
                        low = Math.Min(low, value);
                        high = Math.Max(high, value);
                    }
                }

                if (low > high) {
                    return Errors.Argument("Requires a word that leaves a finite number for some x from r1 to r2.");
                }

                var middle = canvas.Height / 2;
                int? previous = null;

                for (var index = 0; index < values.Length; index++) {
                    if (!double.IsFinite(values[index])) {
                        previous = null;
                        continue;
                    }

                    var row = high == low ? middle : (int)Math.Round((high / 2 - values[index] / 2) / (high / 2 - low / 2) * (canvas.Height - 1));

                    canvas.Line(previous is null ? index : index - 1, previous ?? row, index, row);
                    previous = row;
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

                return Result.Ok;
            }),

        ["SPARKLINE", """
            ( addr n -- )

            Prints the n numbers in the cells starting at addr as a row of bars, one for each number, from ▁ for the smallest to █ for the largest.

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

            See also: PLOT, VECTOR, TYPE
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
            DRAW shows the drawing, and SAVE-SVG saves it as a picture:

                : SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
                : SQUARES ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;

            PREVIOUS takes the TURTLE word list out of the search order again.
            HELP explains the words in it even when it isn't in the search order.

            It throws exception -50 if the search order is empty.

            TURTLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FORWARD, RIGHT, DRAW, SAVE-SVG, ALSO, PREVIOUS
            """
        ] =
            new(state => Replace(state, state.WordLists.First(list => list.Name == "TURTLE"))),

        ["FORWARD", """
            ( n -- )

            Moves the turtle n steps the way it's facing, and draws a line along the way if its pen is down.

                100 FORWARD  90 RIGHT  50 FORWARD

            The turtle starts in the middle of the page, facing up, with its pen down.
            Steps are whole numbers, as in Logo.
            DRAW fits the drawing to the screen whatever its size, and SAVE-SVG makes each step a pixel.
            A negative n moves the turtle backward.

            FORWARD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BACK, RIGHT, LEFT, PEN-UP, DRAW, TURTLE
            """
        ] =
            Take((state, distance) => state.Turtle.Move(distance)),

        ["BACK", """
            ( n -- )

            Moves the turtle n steps backward, without turning it around, and draws a line along the way if its pen is down.

                100 FORWARD  50 BACK

            BACK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FORWARD, HOME, TURTLE
            """
        ] =
            Take((state, distance) => state.Turtle.Move(-(double)distance)),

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
            Take((state, degrees) => state.Turtle.Turn(-(degrees % 360))),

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
            Take((state, degrees) => state.Turtle.Turn(degrees)),

        ["PEN-UP", """
            ( -- )

            Lifts the turtle's pen, so it moves without drawing until PEN-DOWN.

                : GAP ( n -- )  PEN-UP FORWARD PEN-DOWN ;
                : DASHES ( -- )  5 0 DO  10 FORWARD  5 GAP  LOOP ;

            PEN-UP isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PEN-DOWN, FORWARD, TURTLE
            """
        ] =
            Write(state => state.Turtle.PenDown = false),

        ["PEN-DOWN", """
            ( -- )

            Puts the turtle's pen down after PEN-UP, so it draws as it moves again.

                : GAP ( n -- )  PEN-UP FORWARD PEN-DOWN ;

            The pen starts down.

            PEN-DOWN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: PEN-UP, FORWARD, TURTLE
            """
        ] =
            Write(state => state.Turtle.PenDown = true),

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
            Write(state => state.Turtle.Home()),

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

            See also: SAVE-SVG, ERASE-DRAWING, FORWARD, PLOT, TURTLE
            """
        ] =
            new(state => {
                var turtle = state.Turtle;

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

            See also: DRAW, ERASE-DRAWING, TURTLE
            """
        ] =
            Region((state, address, length) => {
                static string Number(double value) =>
                    (Math.Round(value, 2) + 0.0).ToString("0.##", CultureInfo.InvariantCulture);

                var name = ReadText(state, address, length).ToString();
                var turtle = state.Turtle;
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

                try {
                    File.WriteAllText(name, svg.ToString());

                    return Result.Ok;
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) {
                    return new Error(Errors.FileError, $"Unable to write {name}: {exception.Message}");
                }
            }),

        ["ERASE-DRAWING", """
            ( -- )

            Erases the turtle's drawing, and puts the turtle back in the middle of the page, facing up, with its pen down, ready to start a new one.

                100 FORWARD  ERASE-DRAWING  DRAW

            ERASE-DRAWING isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: HOME, DRAW, TURTLE
            """
        ] =
            Write(state => state.Turtle.Erase()),
    };

    private static (int Columns, int Rows) PictureSize(State state, int margin) =>
        state.Output.IsConsole && Console.WindowWidth is > 0 and var width && Console.WindowHeight is > 0 and var height
            ? (Math.Max(width - 1 - margin - state.Output.Margin.Length, 4), Math.Max(height - 2, 2))
            : (60, 16);
}
