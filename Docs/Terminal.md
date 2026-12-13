Ian's Forth can color what it prints, draw on any part of the screen, show numbers and words as graphs, and draw pictures with turtle graphics. This guide assumes you've read the [tutorial](Tutorial.md).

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

## Turtle graphics

The `TURTLE` word list has turtle graphics, as in Logo. The turtle carries a pen around a page. `FORWARD` and `BACK` move it, `LEFT` and `RIGHT` turn it, and `PEN-UP` and `PEN-DOWN` lift and lower its pen.

`DRAW` shows the drawing in the terminal, and `SAVE-SVG` saves it as a picture that web browsers can open. This draws a flower out of squares and saves it:

```forth
ALSO TURTLE
: SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
: FLOWER ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;
FLOWER  S" flower.svg" SAVE-SVG
PREVIOUS
```
