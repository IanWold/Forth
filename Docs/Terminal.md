A program in a terminal can do more than print one line after another. Ian's Forth can color what it prints, draw on any part of the screen, read keys as they're pressed, show numbers and words as graphs and charts, and draw pictures with turtle graphics. This guide assumes you've read [Learning Forth](Tutorial.md).

## Colors

`FG` and `BG` print what follows in a color, `BOLD`, `UNDERLINE` and the other styles change how it looks, and `DEFAULT-COLOR` goes back to plain text:

```forth
: PASSED ( -- )  GREEN FG ." passed" DEFAULT-COLOR ;
: FAILED ( -- )  RED FG BOLD ." FAILED" DEFAULT-COLOR ;
PASSED SPACE FAILED  \ passed FAILED
```

The eight colors, `BLACK`, `RED`, `GREEN`, `YELLOW`, `BLUE`, `MAGENTA`, `CYAN` and `WHITE`, work in any terminal, `BRIGHT` makes them lighter, and `RGB` makes any color at all, though some older terminals can't show it exactly, so the eight are safer for anything that matters. The styles are `BOLD`, `DIM`, `ITALIC`, `UNDERLINE`, `INVERSE`, which swaps the text's color with its background's, `STRIKETHROUGH` and `BLINK`, though not every terminal shows all of them.

Colors only reach a terminal. When the output goes to a file or another program, or the `NO_COLOR` environment variable is set, the text stays plain, so files and `grep` never see the codes that make the colors. A program that ends, or that Ctrl+C stops, leaves the terminal in its own colors again.

## Drawing on the screen

`PAGE` clears the screen, and `AT-XY` moves the cursor to a column and a row, counting from 0 at the top left, so that whatever is printed next goes there:

```forth
: TITLE ( -- )  PAGE  30 10 AT-XY  ." Welcome!" ;
```

`FORM` leaves the number of rows and columns on the screen, so a program can fit what it draws to it. `CURSOR-HIDE` hides the cursor, which stops it flickering over a screen that's being redrawn, and the cursor comes back at `CURSOR-SHOW` or when the program ends. `AT-DELTAXY` moves the cursor from where it is, by so many columns and rows, and `SAVE-CURSOR-POSITION` and `RESTORE-CURSOR-POSITION` remember where it is and go back there, so a count can be printed over itself in place:

```forth
: PROGRESS ( -- )  ." Copied "  SAVE-CURSOR-POSITION  101 0 DO  RESTORE-CURSOR-POSITION  I 3 .R ." %"  20 MS  LOOP  CR ;
```

`ALTERNATE-SCREEN` switches to the terminal's second screen, which editors and games draw on, and `MAIN-SCREEN` switches back, with what was on the screen before still there. The prompt switches back before it prints `ok`, and so does a program when it ends, even when Ctrl+C stops it:

```forth
: GAME ( -- )  ALTERNATE-SCREEN PAGE  ." Playing..."  1000 MS  MAIN-SCREEN ;
```

## Reading keys

`KEY` waits for a key to be pressed and leaves its character, without showing it on the screen, which suits a question with a one-key answer. When the input is a pipe or a file rather than a terminal, `KEY` reads the next character from there, so a program that asks can be tried out with `printf`. Save this as `backups.fth`:

```forth backups.fth
: ANSWER ( -- )  ." Delete the old backups? (y/n) "  KEY 'y' = IF  ." Deleting"  ELSE  ." Keeping them"  THEN  CR ;
ANSWER
```

With nothing left to read, `KEY` throws -39, so a program run with no input says so rather than waiting for ever:

```console
$ printf 'n' | ians-forth backups.fth
Delete the old backups? (y/n) Keeping them
$ ians-forth backups.fth < /dev/null
Delete the old backups? (y/n) backups.fth:2:1: error: key: End of input. [-39]
  at ANSWER (backups.fth:1:54)
```

`KEY?` tells whether a key has been pressed without waiting for one, and `EKEY?` does the same for `EKEY`, so a game goes on moving while nobody presses anything, and a long job can stop at the first key. `EKEY` reads keys that aren't characters too, such as the arrows, Home, End, Page Up, Page Down, Insert, Delete and F1 to F12. It leaves a number for the key, which `EKEY>CHAR` turns into a character if it is one, and `EKEY>FKEY` otherwise, into a number to compare with `K-UP`, `K-HOME`, `K-END`, `K-PRIOR` for Page Up, `K-NEXT` for Page Down, `K-INSERT`, `K-DELETE`, and `K-F1` to `K-F12`. Since `.KEY` takes the number rather than reading it, you can try it on keys without pressing them:

```forth
: .KEY ( x -- )
    EKEY>CHAR IF  ." the character " EMIT  EXIT  THEN
    EKEY>FKEY 0= IF  DROP ." a key with no name"  EXIT  THEN
    CASE
        K-UP OF  ." up"  ENDOF
        K-DOWN OF  ." down"  ENDOF
        K-PRIOR OF  ." Page Up"  ENDOF
        K-NEXT OF  ." Page Down"  ENDOF
        K-F1 OF  ." F1"  ENDOF
        ." another key"
    ENDCASE ;
'a' .KEY CR  K-PRIOR .KEY CR  K-F5 .KEY  \ the character a
\ Page Up
\ another key
: SHOW-KEYS ( -- )  BEGIN  EKEY  DUP 'q' <> WHILE  .KEY CR  REPEAT  DROP ;
```

`SHOW-KEYS` names each key you press until you press q. A key pressed with Shift, Ctrl or Alt has `K-SHIFT-MASK`, `K-CTRL-MASK` or `K-ALT-MASK` in its number as well, so Shift and the up arrow is `K-UP K-SHIFT-MASK OR`. Every character takes one cell, so `XKEY` and `XKEY?`, which other Forths have for characters of more than one byte, are `KEY` and `KEY?` by other names, and `EKEY>XCHAR` is `EKEY>CHAR`. [Implementing the Game Snake](Snake.md) puts these together with the words for drawing on the screen, and reads the arrow keys with `EKEY?` and `EKEY` while the snake moves.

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

The graph is made of braille characters, which have eight dots each, and the numbers on the left are the largest and smallest y. In a terminal it fills the screen, and when the output goes to a file it's 60 characters wide and 16 lines high. `DRAWING-SIZE` leaves that size, with as many columns kept free as you ask for labels, for a drawing of your own.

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

`PLOT-DATA` draws the graph that `PLOT` does for numbers that a program already has, such as readings from a sensor or a column of a CSV file, from the first on the left to the last on the right. It takes floating-point numbers in cells, as `HISTOGRAM` does, so the same ten times show the slow request as it came, fourth:

```forth
TIMES CELL+ TIMES @ PLOT-DATA
\ 31 ┤                   ⢀⢧
\    │                   ⡸⠈⡆
\    │                   ⡇ ⢸
\    │                  ⢸   ⢇
\    │                  ⡇   ⠘⡄
\    │                 ⢰⠁    ⢱
\    │                 ⡎      ⢇
\    │                ⢠⠃      ⠘⡄                          ⡰⢣
\    │                ⡜        ⢣                        ⢀⠜  ⢇
\    │               ⢀⠇        ⠈⡆                      ⡠⠊   ⠈⡆
\    │               ⡸          ⠘⢄                    ⡔⠁     ⠘⡄
\    │               ⡇            ⠑⢄                ⢀⠎        ⠸⡀
\    │      ⡠⡀      ⢸               ⠑⢄           ⢀⡠⠊⠁          ⢱
\    │   ⣀⠔⠉ ⠈⠢⡀    ⡇                 ⠑⠤⢄⣀⡀    ⡠⠒⠁              ⢣
\    │⢀⠤⠊      ⠈⠢⡀ ⢰⠁                     ⠈⠉⠑⠒⠉                 ⠈⢆
\ 11 ┤⠁          ⠈⠢⡎                                             ⠈
```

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

`SAVE-PNG` saves the same drawing as a PNG, for programs that can't open an SVG. A PNG has a fixed number of pixels, so it gets blurry when it's scaled up, which an SVG doesn't. `ERASE-DRAWING` starts a new drawing, with the turtle back in the middle of the page, so one program can save several. `REQUIRE turtle` puts the package's word list in the search order, so `TURTLE`, which puts it first in the search order, is only there for programs written before turtle graphics were a package.
