namespace Forth;

internal static partial class Words {
    private static WordSet TerminalWords() => new("Terminal") {
        ["FG", """
            ( color -- )

            Prints what follows in the color, until DEFAULT-COLOR or another FG.

                RED FG ." Stopped" DEFAULT-COLOR  \ Stopped

            The color can be one of the eight from BLACK to WHITE, a lighter one from BRIGHT, any number from 0 to 255 from the terminal's palette of 256 colors, or any color at all from RGB:

                255 165 0 RGB FG ." Orange" DEFAULT-COLOR  \ Orange

            Colors and styles only reach a terminal.
            When the output goes to a file or another program, or the NO_COLOR environment variable is set, FG does nothing, so the text stays plain, as it does in these examples.
            The prompt goes back to the terminal's own colors before it prints ok, and so does a program when it ends, so a forgotten DEFAULT-COLOR doesn't color what comes after.

            It throws exception -24 if the number isn't a color.

            FG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BG, RGB, BRIGHT, BOLD, DEFAULT-COLOR
            """
        ] =
            Paint(background: false),

        ["BG", """
            ( color -- )

            Prints what follows on a background of the color, until DEFAULT-COLOR or another BG.

                YELLOW BG BLACK FG ." Note" DEFAULT-COLOR  \ Note

            It takes the same colors as FG, and like FG, it does nothing when the output isn't a terminal or the NO_COLOR environment variable is set.

            It throws exception -24 if the number isn't a color.

            BG isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, RGB, BRIGHT, INVERSE, DEFAULT-COLOR
            """
        ] =
            Paint(background: true),

        ["BLACK", """
            ( -- color )

            Leaves the color black, for FG and BG.

                WHITE FG BLACK BG ." Night" DEFAULT-COLOR  \ Night

            The eight colors are the numbers 0 to 7, and BLACK is 0.
            The terminal decides exactly how each one looks, and BLACK BRIGHT is usually gray.

            BLACK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: WHITE, FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(0),

        ["RED", """
            ( -- color )

            Leaves the color red, for FG and BG.

                RED FG ." Stopped" DEFAULT-COLOR  \ Stopped

            The eight colors are the numbers 0 to 7, and RED is 1.
            The terminal decides exactly how each one looks, and BRIGHT gives a lighter one.

            RED isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(1),

        ["GREEN", """
            ( -- color )

            Leaves the color green, for FG and BG.

                GREEN FG ." Passed" DEFAULT-COLOR  \ Passed

            The eight colors are the numbers 0 to 7, and GREEN is 2.
            The terminal decides exactly how each one looks, and BRIGHT gives a lighter one.

            GREEN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(2),

        ["YELLOW", """
            ( -- color )

            Leaves the color yellow, for FG and BG.

                YELLOW FG ." Careful" DEFAULT-COLOR  \ Careful

            The eight colors are the numbers 0 to 7, and YELLOW is 3.
            The terminal decides exactly how each one looks, and many show YELLOW as brown or orange until BRIGHT makes it lighter.

            YELLOW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(3),

        ["BLUE", """
            ( -- color )

            Leaves the color blue, for FG and BG.

                WHITE FG BLUE BG ." Sky" DEFAULT-COLOR  \ Sky

            The eight colors are the numbers 0 to 7, and BLUE is 4.
            The terminal decides exactly how each one looks, and BRIGHT gives a lighter one.

            BLUE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(4),

        ["MAGENTA", """
            ( -- color )

            Leaves the color magenta, a purplish pink, for FG and BG.

                MAGENTA FG ." Plum" DEFAULT-COLOR  \ Plum

            The eight colors are the numbers 0 to 7, and MAGENTA is 5.
            The terminal decides exactly how each one looks, and BRIGHT gives a lighter one.

            MAGENTA isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(5),

        ["CYAN", """
            ( -- color )

            Leaves the color cyan, a greenish blue, for FG and BG.

                CYAN FG ." Water" DEFAULT-COLOR  \ Water

            The eight colors are the numbers 0 to 7, and CYAN is 6.
            The terminal decides exactly how each one looks, and BRIGHT gives a lighter one.

            CYAN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(6),

        ["WHITE", """
            ( -- color )

            Leaves the color white, for FG and BG.

                BLACK FG WHITE BG ." Snow" DEFAULT-COLOR  \ Snow

            The eight colors are the numbers 0 to 7, and WHITE is 7.
            The terminal decides exactly how each one looks, and many show WHITE as light gray until BRIGHT makes it white.

            WHITE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BLACK, FG, BG, BRIGHT, RGB
            """
        ] =
            Constant(7),

        ["BRIGHT", """
            ( color1 -- color2 )

            Leaves a lighter version of one of the eight colors from BLACK to WHITE, which most terminals show more vividly.

                RED BRIGHT FG ." Alarm" DEFAULT-COLOR  \ Alarm

            The lighter colors are the numbers 8 to 15, so BRIGHT adds 8, and a color that's already bright stays as it is:

                RED BRIGHT .  RED BRIGHT BRIGHT .  \ 9 9

            It throws exception -24 for any other number, such as a color from RGB.

            BRIGHT isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, RGB, BLACK, WHITE
            """
        ] =
            new(state => {
                if (state.Stack.Count < 1) {
                    return Errors.Underflow(1);
                }

                var color = state.Stack.Pop();

                if (color is < 0 or > 15) {
                    return Errors.Argument($"Requires one of the colors from BLACK to WHITE, not {color}.");
                }

                state.Stack.Push(color | 8);

                return Result.Ok;
            }),

        ["RGB", """
            ( u1 u2 u3 -- color )

            Leaves the color with red u1, green u2 and blue u3, each from 0 to 255, for FG and BG.

                255 165 0 RGB FG ." Orange" DEFAULT-COLOR  \ Orange
                0 0 0 RGB BG  255 255 255 RGB FG ." Ink" DEFAULT-COLOR  \ Ink

            Most terminals show the exact color, though some older ones can't, so the eight colors from BLACK to WHITE are safer for anything that matters.

            It throws exception -24 if a number isn't from 0 to 255.

            RGB isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: FG, BG, BRIGHT
            """
        ] =
            new(state => {
                if (state.Stack.Count < 3) {
                    return Errors.Underflow(3);
                }

                var blue = state.Stack.Pop();
                var green = state.Stack.Pop();
                var red = state.Stack.Pop();

                foreach (var part in (ReadOnlySpan<long>)[red, green, blue]) {
                    if (part is < 0 or > 255) {
                        return Errors.Argument($"Requires red, green and blue from 0 to 255, not {part}.");
                    }
                }

                state.Stack.Push(TrueColor | red << 16 | green << 8 | blue);

                return Result.Ok;
            }),

        ["BOLD", """
            ( -- )

            Prints what follows in bold, until DEFAULT-COLOR.

                BOLD ." Important" DEFAULT-COLOR  \ Important

            Styles add up, so BOLD UNDERLINE gives bold underlined text, and they work along with FG and BG.
            Like the colors, styles only reach a terminal, and do nothing when the NO_COLOR environment variable is set.

            BOLD isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DIM, ITALIC, UNDERLINE, INVERSE, FG, DEFAULT-COLOR
            """
        ] =
            Style("1"),

        ["DIM", """
            ( -- )

            Prints what follows fainter than usual, until DEFAULT-COLOR.

                ." Saved " DIM ." (2 files)" DEFAULT-COLOR  \ Saved (2 files)

            It's handy for details that matter less than the text around them.
            Like the colors, it only reaches a terminal, and does nothing when the NO_COLOR environment variable is set.

            DIM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BOLD, ITALIC, FG, DEFAULT-COLOR
            """
        ] =
            Style("2"),

        ["ITALIC", """
            ( -- )

            Prints what follows in italics, until DEFAULT-COLOR.

                ITALIC ." Moby-Dick" DEFAULT-COLOR  \ Moby-Dick

            Some terminals can't show italics, and show the text plainly or in another color instead.
            Like the colors, it only reaches a terminal, and does nothing when the NO_COLOR environment variable is set.

            ITALIC isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BOLD, UNDERLINE, DEFAULT-COLOR
            """
        ] =
            Style("3"),

        ["UNDERLINE", """
            ( -- )

            Underlines what follows, until DEFAULT-COLOR.

                UNDERLINE ." Chapter 1" DEFAULT-COLOR  \ Chapter 1

            Like the colors, it only reaches a terminal, and does nothing when the NO_COLOR environment variable is set.

            UNDERLINE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BOLD, ITALIC, STRIKETHROUGH, DEFAULT-COLOR
            """
        ] =
            Style("4"),

        ["INVERSE", """
            ( -- )

            Swaps the colors of the text and its background for what follows, until DEFAULT-COLOR.

                INVERSE ." Selected" DEFAULT-COLOR  \ Selected

            It's a way to highlight text that works whatever colors the terminal uses.
            Like the colors, it only reaches a terminal, and does nothing when the NO_COLOR environment variable is set.

            INVERSE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BG, FG, BOLD, DEFAULT-COLOR
            """
        ] =
            Style("7"),

        ["STRIKETHROUGH", """
            ( -- )

            Draws a line through what follows, until DEFAULT-COLOR.

                STRIKETHROUGH ." Milk" DEFAULT-COLOR ."  Eggs"  \ Milk Eggs

            Some terminals can't show it, and show the text plainly instead.
            Like the colors, it only reaches a terminal, and does nothing when the NO_COLOR environment variable is set.

            STRIKETHROUGH isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: UNDERLINE, DIM, DEFAULT-COLOR
            """
        ] =
            Style("9"),

        ["BLINK", """
            ( -- )

            Makes what follows blink, until DEFAULT-COLOR.

                RED FG BLINK ." Alert" DEFAULT-COLOR  \ Alert

            Many terminals don't blink, or let people turn it off, so don't rely on it alone to draw attention.
            Like the colors, it only reaches a terminal, and does nothing when the NO_COLOR environment variable is set.

            BLINK isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: BOLD, INVERSE, DEFAULT-COLOR
            """
        ] =
            Style("5"),

        ["DEFAULT-COLOR", """
            ( -- )

            Goes back to the terminal's own colors and ends every style, so what follows is printed plainly.

                GREEN FG BOLD ." Done" DEFAULT-COLOR ."  for now"  \ Done for now

            The prompt does this before it prints ok, and so does a program when it ends, even when Ctrl+C stops it, so a forgotten DEFAULT-COLOR doesn't color what comes after.
            RESET-STYLE does the same.

            DEFAULT-COLOR isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RESET-STYLE, FG, BG, BOLD
            """
        ] =
            Style("0"),

        ["RESET-STYLE", """
            ( -- )

            Does the same as DEFAULT-COLOR: goes back to the terminal's own colors and ends every style.

                BOLD ." Title" RESET-STYLE ."  and text"  \ Title and text

            RESET-STYLE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: DEFAULT-COLOR, BOLD, FG
            """
        ] =
            Style("0"),

        ["FORM", """
            ( -- u1 u2 )

            Leaves the number of rows u1 and columns u2 the terminal shows.

                FORM NIP 0> .  \ -1

            It's handy for fitting output to the screen:

                : RULE ( -- )  FORM NIP 0 DO [CHAR] - EMIT LOOP CR ;

            When the output isn't a terminal, it leaves the numbers in the LINES and COLUMNS environment variables, or 24 rows and 80 columns without them.

            FORM isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: AT-XY, PAGE
            """
        ] =
            new(state => {
                static long Measure(string name, long fallback) =>
                    long.TryParse(Environment.GetEnvironmentVariable(name), out var size) && size > 0 ? size : fallback;

                var console = state.Output.IsConsole;

                state.Stack.Push(
                    console && Console.WindowHeight is > 0 and var rows ? rows : Measure("LINES", 24),
                    console && Console.WindowWidth is > 0 and var columns ? columns : Measure("COLUMNS", 80)
                );

                return Result.Ok;
            }),

        ["CURSOR-HIDE", """
            ( -- )

            Hides the cursor, which stops it flickering over a screen that a program redraws, such as a game or a progress bar.

                CURSOR-HIDE ." Working..." CURSOR-SHOW  \ Working...

            CURSOR-SHOW shows it again.
            The prompt shows it before it prints ok, and so does a program when it ends, even when Ctrl+C stops it.
            It does nothing when the output isn't a terminal.

            CURSOR-HIDE isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CURSOR-SHOW, AT-XY, PAGE
            """
        ] =
            Write(state => state.Output.ShowCursor(false)),

        ["CURSOR-SHOW", """
            ( -- )

            Shows the cursor again after CURSOR-HIDE.

                CURSOR-HIDE ." Working..." CURSOR-SHOW  \ Working...

            It does nothing when the output isn't a terminal.

            CURSOR-SHOW isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: CURSOR-HIDE
            """
        ] =
            Write(state => state.Output.ShowCursor(true)),

        ["ALTERNATE-SCREEN", """
            ( -- )

            Switches the terminal to its second screen, which starts empty, so a full-screen program such as an editor or a game can draw on it without losing what was on the screen before.

                ALTERNATE-SCREEN PAGE ." Playing..." MAIN-SCREEN  \ Playing...

            The cursor stays where it was, so PAGE is the way to start at the top.
            MAIN-SCREEN switches back, and the screen is as it was before, with the program's own drawing gone.
            The prompt switches back before it prints ok, and so does a program when it ends, even when Ctrl+C stops it.
            It does nothing when the output isn't a terminal.

            ALTERNATE-SCREEN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: MAIN-SCREEN, PAGE, CURSOR-HIDE, FORM
            """
        ] =
            Write(state => state.Output.ShowAlternate(true)),

        ["MAIN-SCREEN", """
            ( -- )

            Switches the terminal back to its main screen after ALTERNATE-SCREEN, which shows what was there before.

                ALTERNATE-SCREEN PAGE ." Playing..." MAIN-SCREEN  \ Playing...

            It does nothing when the output isn't a terminal.

            MAIN-SCREEN isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: ALTERNATE-SCREEN
            """
        ] =
            Write(state => state.Output.ShowAlternate(false)),

        ["PAGE", """
            ( -- )

            Clears the screen, and moves to the top left corner.

                : START ( -- )  PAGE ." Welcome!" ;

            See also: AT-XY, CR
            """
        ] =
            Write(state => state.Output.Clear()),

        ["AT-XY", """
            ( n1 n2 -- )

            Moves to column n1 and row n2 on the screen, so that the next thing that's printed goes there.
            The top left corner is column 0 and row 0.

                : TITLE ( -- )  PAGE 10 2 AT-XY ." Welcome!" ;

            It throws exception -24 if either number is negative or far too big for a screen.

            See also: PAGE, CR
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var row = state.Stack.Pop();
                var column = state.Stack.Pop();

                if (column is < 0 or > short.MaxValue || row is < 0 or > short.MaxValue) {
                    return Errors.Argument("Requires a position on the screen.");
                }

                state.Output.MoveTo((int)column, (int)row);

                return Result.Ok;
            }),

        ["AT-DELTAXY", """
            ( n1 n2 -- )

            Moves the cursor n1 columns to the right and n2 rows down from where it is, or left and up for negative numbers, so that the next thing that's printed goes there.

                : UP ( -- )  0 -1 AT-DELTAXY ;
                : BACK ( n -- )  NEGATE 0 AT-DELTAXY ;

            The cursor stops at the edges of the screen.
            It does nothing when the output isn't a terminal.

            It throws exception -24 if either number is far too big for a screen.

            AT-DELTAXY isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: AT-XY, SAVE-CURSOR-POSITION, FORM
            """
        ] =
            new(state => {
                if (state.Stack.Count < 2) {
                    return Errors.Underflow(2);
                }

                var rows = state.Stack.Pop();
                var columns = state.Stack.Pop();

                if (columns is < -short.MaxValue or > short.MaxValue || rows is < -short.MaxValue or > short.MaxValue) {
                    return Errors.Argument("Requires a distance on the screen.");
                }

                if (columns != 0 || rows != 0) {
                    var across = columns switch {
                        > 0 => $"\e[{columns}C",
                        < 0 => $"\e[{-columns}D",
                        _ => "",
                    };
                    var down = rows switch {
                        > 0 => $"\e[{rows}B",
                        < 0 => $"\e[{-rows}A",
                        _ => "",
                    };

                    state.Output.Control(across + down, moves: true);
                }

                return Result.Ok;
            }),

        ["SAVE-CURSOR-POSITION", """
            ( -- )

            Remembers where the cursor is, so that RESTORE-CURSOR-POSITION can go back there.

                : CORNER ( addr u -- )  SAVE-CURSOR-POSITION  0 0 AT-XY TYPE  RESTORE-CURSOR-POSITION ;

            It's handy for updating one place on the screen, such as a status line, and then carrying on where the output was.
            The terminal remembers one position, so another SAVE-CURSOR-POSITION replaces it.
            It does nothing when the output isn't a terminal.

            SAVE-CURSOR-POSITION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: RESTORE-CURSOR-POSITION, AT-XY, AT-DELTAXY
            """
        ] =
            Write(state => state.Output.Control("\e7")),

        ["RESTORE-CURSOR-POSITION", """
            ( -- )

            Moves the cursor back to where SAVE-CURSOR-POSITION remembered it.

                : CORNER ( addr u -- )  SAVE-CURSOR-POSITION  0 0 AT-XY TYPE  RESTORE-CURSOR-POSITION ;

            It does nothing when the output isn't a terminal.

            RESTORE-CURSOR-POSITION isn't part of the Forth 2012 standard, so other Forths may not have it.

            See also: SAVE-CURSOR-POSITION, AT-XY, AT-DELTAXY
            """
        ] =
            Write(state => state.Output.Control("\e8", moves: true)),
    };

    private const long TrueColor = 1 << 24;

    private static Word Paint(bool background) => new(state => {
        if (state.Stack.Count < 1) {
            return Errors.Underflow(1);
        }

        var color = state.Stack.Pop();
        var layer = background ? 10 : 0;
        var codes = color switch {
            >= 0 and < 8 => $"{30 + layer + color}",
            >= 8 and < 16 => $"{90 + layer + color - 8}",
            >= 16 and < 256 => $"{38 + layer};5;{color}",
            >= TrueColor and < TrueColor << 1 => $"{38 + layer};2;{color >> 16 & 255};{color >> 8 & 255};{color & 255}",
            _ => null,
        };

        if (codes is null) {
            return Errors.Argument($"Requires a color, such as RED or one from RGB, not {color}.");
        }

        state.Output.Style(codes);

        return Result.Ok;
    });

    private static Word Style(string codes) => new(state => {
        state.Output.Style(codes);

        return Result.Ok;
    });
}
