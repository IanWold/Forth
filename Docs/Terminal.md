Ian's Forth can color what it prints, draw on any part of the screen, show numbers and words as graphs and charts, and draw pictures with turtle graphics. This guide assumes you've read the [tutorial](Tutorial.md).

## Colors

`FG` and `BG` print what follows in a color, `BOLD`, `UNDERLINE` and the other styles change how it looks, and `DEFAULT-COLOR` goes back to plain text:

```forth
: PASSED ( -- )  GREEN FG ." passed" DEFAULT-COLOR ;
: FAILED ( -- )  RED FG BOLD ." FAILED" DEFAULT-COLOR ;
PASSED SPACE FAILED  \ passed FAILED
```

The eight colors from `BLACK` to `WHITE` work in any terminal, `BRIGHT` makes them lighter, and `RGB` makes any color at all.

Colors only reach a terminal. When the output goes to a file or another program, or the `NO_COLOR` environment variable is set, the text stays plain, so files and `grep` never see the codes that make the colors. A program that ends, or that Ctrl+C stops, leaves the terminal in its own colors again.

## Drawing on the screen

`PAGE` clears the screen, and `AT-XY` moves the cursor to a column and a row, counting from 0 at the top left, so that whatever is printed next goes there:

```forth
: TITLE ( -- )  PAGE  30 10 AT-XY  ." Welcome!" ;
```

`FORM` leaves the number of rows and columns on the screen, so a program can fit what it draws to it. `CURSOR-HIDE` hides the cursor, which stops it flickering over a screen that's being redrawn, and the cursor comes back when the program ends.

`ALTERNATE-SCREEN` switches to the terminal's second screen, which editors and games draw on, and `MAIN-SCREEN` switches back, with what was on the screen before still there. The prompt switches back before it prints `ok`, and so does a program when it ends, even when Ctrl+C stops it:

```forth
: GAME ( -- )  ALTERNATE-SCREEN PAGE  ." Playing..."  1000 MS  MAIN-SCREEN ;
```

To read keys as they're pressed, `EKEY?` tells whether one has been pressed without waiting for it, and `EKEY` reads it, arrow keys included. [Implementing the Game Snake](Snake.md) puts all of these together.

## Graphs

`SPARKLINE` prints numbers in cells as a row of bars, which shows at a glance how they rise and fall:

```forth
CREATE TEMPS  12 , 15 , 19 , 23 , 21 , 16 ,
." Temperatures " TEMPS 6 SPARKLINE  \ Temperatures ▁▃▅█▇▄
```

`PLOT` draws a graph of a word that takes a floating-point number and leaves another, for x from one number to another. This one is a wave that dies away:

```forth
: DAMPED ( F: x -- y )  FDUP FSIN  FSWAP -5E F/ FEXP F* ;
' DAMPED 0E 20E PLOT
\  0.745 ┤   ⡰⠉⢆
\        │  ⢰⠁ ⠘⡄
\        │  ⡎   ⢣
\        │ ⢀⠇   ⠸⡀
\        │ ⢸     ⡇
\        │ ⡎     ⢸
\        │ ⡇     ⠈⡆
\        │⢰⠁      ⢣            ⢀⠔⠢⢄
\        │⢸       ⠸⡀          ⡰⠁   ⠱⡀
\        │⡎        ⡇         ⡰⠁     ⠈⢆           ⣀⠤⠤⠤⠤⣀
\        │⠃        ⢱        ⢰⠁       ⠈⠢⡀      ⡠⠔⠉      ⠉⠑⠢⠤⢄⣀⣀⣀⠤⠤⠔⠒⠒⠉⠉
\        │         ⠈⡆      ⢀⠇          ⠑⠤⣀⣀⣀⠤⠊
\        │          ⢱      ⡜
\        │          ⠈⡆    ⡰⠁
\        │           ⠱⡀  ⢠⠃
\ -0.397 ┤            ⠱⣀⡠⠃
```

The graph is made of braille characters, which have eight dots each, and the numbers on the left are the largest and smallest y. In a terminal it fills the screen, and when the output goes to a file it's 60 characters wide and 16 lines high.

`PLOT-DATA` draws the same graph of numbers that a program already has, such as readings from a sensor or a column of a CSV file, from the first on the left to the last on the right. It takes floating-point numbers in cells, which `FPUSH` adds to a vector.

`HISTOGRAM` shows how numbers are spread out. It shares their range into parts of the same width, and draws a bar for each part as long as the count of numbers in it. These are how many milliseconds a web server took to answer ten requests, in four parts:

```forth
VECTOR VALUE TIMES
: TIME ( F: r -- )  TIMES FPUSH ;
12E TIME 15E TIME 11E TIME 31E TIME 18E TIME 14E TIME 13E TIME 16E TIME 22E TIME 12E TIME
TIMES CELL+ TIMES @ 4 HISTOGRAM
\ 11 – 16 ██████████████████████████████████████████████████ 6
\ 16 – 21 ████████████████▋ 2
\ 21 – 26 ████████▍ 1
\ 26 – 31 ████████▍ 1
```

The bars grow in eighths of a character, so small differences show. `BAR-CHART` draws the same kind of bars for the numbers in a table, with each key on the left, and [Collections](Collections.md#summing-up) charts a CSV file with it.

`SAVE-CHART` saves the last chart drawn as a picture, drawn with lines and filled bars instead of characters, so it's sharper and can go in a web page or a report. It saves a PNG or an SVG, whichever the file's name ends in:

```forth
S" times.png" SAVE-CHART
```

## Turtle graphics

Turtle graphics, as in Logo, are in the `turtle` package, which comes with Ian's Forth, so `REQUIRE turtle` loads them in any program without fetching anything first. The turtle carries a pen around a page. `FORWARD` and `BACK` move it, `LEFT` and `RIGHT` turn it, and `PEN-UP` and `PEN-DOWN` lift and lower its pen.

`DRAW` shows the drawing in the terminal, and `SAVE-SVG` saves it as a picture that web browsers can open. This draws a flower out of squares and saves it:

```forth
REQUIRE turtle
: SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
: FLOWER ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;
FLOWER  S" flower.svg" SAVE-SVG
```

`SAVE-PNG` saves the same drawing as a PNG, for programs that can't open an SVG. A PNG has a fixed number of pixels, so it gets blurry when it's scaled up, which an SVG doesn't.
