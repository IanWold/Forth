\ Turtle graphics: a turtle carries a pen around a page and draws wherever it goes, as in Logo.
\ Exports: TURTLE FORWARD BACK LEFT RIGHT PEN-UP PEN-DOWN HOME ERASE-DRAWING DRAW SAVE-SVG SAVE-PNG

GET-CURRENT
PACKAGE TURTLE-PARTS
SWAP CONSTANT OWN

FVARIABLE AT-X
FVARIABLE AT-Y
VARIABLE HEADING
VARIABLE PEN
TRUE PEN !

VARIABLE ROOM
VARIABLE #LINES
64 ROOM !
ROOM @ 4 * FLOATS ALLOCATE THROW VALUE LINES

: LINE ( u -- addr )  4 * FLOATS LINES + ;

FVARIABLE LEFT-EDGE
FVARIABLE BOTTOM-EDGE
FVARIABLE RIGHT-EDGE
FVARIABLE TOP-EDGE

: START ( F: r1 r2 -- )  FDUP BOTTOM-EDGE F!  TOP-EDGE F!  FDUP LEFT-EDGE F!  RIGHT-EDGE F! ;

0E 0E START

: STRETCH ( F: r1 r2 -- )
    FDUP BOTTOM-EDGE F@ FMIN BOTTOM-EDGE F!  TOP-EDGE F@ FMAX TOP-EDGE F!
    FDUP LEFT-EDGE F@ FMIN LEFT-EDGE F!  RIGHT-EDGE F@ FMAX RIGHT-EDGE F! ;

: GROW ( -- )
    ROOM @ 2* DUP 4 * FLOATS  LINES SWAP RESIZE THROW TO LINES  ROOM ! ;

: ADD ( F: r1 r2 -- r1 r2 )
    #LINES @ ROOM @ = IF  GROW  THEN
    AT-X F@ AT-Y F@  #LINES @ IF  STRETCH  ELSE  START  THEN
    FOVER FOVER STRETCH
    #LINES @ LINE
    AT-X F@ DUP F!  AT-Y F@ DUP FLOAT+ F!
    FOVER DUP 2 FLOATS + F!  FDUP 3 FLOATS + F!
    1 #LINES +! ;

: GO ( F: r1 r2 -- )
    PEN @ IF
        FOVER AT-X F@ F<>  FDUP AT-Y F@ F<>  OR IF  ADD  THEN
    THEN
    AT-Y F! AT-X F! ;

CREATE DIGITS  400 CHARS ALLOT
CREATE WRITTEN  420 CHARS ALLOT
VARIABLE WRITING

: PUT ( addr u -- )  WRITING @ SWAP DUP WRITING +! MOVE ;
: PUT-CHAR ( char -- )  WRITING @ C!  1 WRITING +! ;

: PUT-NUMBER ( n -- )
    DUP 0< IF  [CHAR] - PUT-CHAR  NEGATE  THEN
    DUP 10 < IF  [CHAR] 0 + PUT-CHAR EXIT  THEN
    10 /MOD RECURSE  [CHAR] 0 + PUT-CHAR ;

: NOTHING ( F: r1 -- r2 )  F0< IF  0E FNEGATE  ELSE  0E  THEN ;

: DECIMALS ( u -- ) ( F: r1 -- r2 )
    FDUP F0= IF  DROP EXIT  THEN
    FDUP DIGITS 17 REPRESENT 2DROP OVER +
    DUP 0< IF  2DROP NOTHING EXIT  THEN
    DUP 0= IF
        DROP  DIGITS C@ [CHAR] 5 < IF  DROP NOTHING EXIT  THEN
        [CHAR] 1 DIGITS C!  1 SWAP NEGATE 1+
    ELSE
        NIP  FDUP DIGITS OVER REPRESENT 2DROP
    THEN
    WRITTEN WRITING !  F0< IF  [CHAR] - PUT-CHAR  THEN
    S" 0." PUT  SWAP DIGITS SWAP PUT  [CHAR] E PUT-CHAR  PUT-NUMBER
    WRITTEN WRITING @ OVER - >FLOAT DROP ;

CREATE SINES  720 FLOATS ALLOT
CREATE KNOWN  360 CELLS ALLOT
KNOWN 360 CELLS ERASE

: ANGLE ( u -- addr )
    DUP 2* FLOATS SINES +  OVER CELLS KNOWN + @ IF  NIP EXIT  THEN
    OVER S>F PI F* 180E F/ FSINCOS  15 DECIMALS DUP FLOAT+ F!  15 DECIMALS DUP F!
    TRUE ROT CELLS KNOWN + ! ;

: STEPS ( F: r -- )
    HEADING @ ANGLE  FDUP DUP F@ F*  FSWAP FLOAT+ F@ F*
    FSWAP AT-X F@ F+  FSWAP AT-Y F@ F+  GO ;

: TURN ( n -- )  360 MOD HEADING @ + 360 MOD 360 + 360 MOD HEADING ! ;

: ACROSS ( F: -- r )  RIGHT-EDGE F@ LEFT-EDGE F@ F- ;
: DOWN ( F: -- r )  TOP-EDGE F@ BOTTOM-EDGE F@ F- ;
: FROM-LEFT ( F: r1 -- r2 )  LEFT-EDGE F@ F- ;
: FROM-TOP ( F: r1 -- r2 )  TOP-EDGE F@ FSWAP F- ;

FVARIABLE SCALE
VARIABLE WIDE
VARIABLE HIGH

: AREA ( -- u )  WIDE @ HIGH @ * ;

: FIT ( u1 u2 -- )
    4 * 1- S>F  DOWN F0> IF  DOWN F/  ELSE  FDROP 1E 0E F/  THEN
    2* 1- S>F  ACROSS F0> IF  ACROSS F/  ELSE  FDROP 1E 0E F/  THEN
    FMIN SCALE F! ;

: SKETCH ( addr -- )
    DUP AREA BL FILL
    LINES #LINES @  2 PICK AREA WIDE @  LEFT-EDGE F@ TOP-EDGE F@ SCALE F@ FDUP FNEGATE BRAILLE-LINES
    FRESH-LINE  HIGH @ 0 ?DO  DUP I WIDE @ * + WIDE @ -TRAILING TYPE CR  LOOP DROP ;

: PLACE ( addr -- ) ( F: -- r1 r2 )  DUP F@ FROM-LEFT 2E F+  FLOAT+ F@ FROM-TOP 2E F+ ;

: PAINT ( addr -- )
    DUP AREA 255 FILL
    #LINES @ 0 ?DO
        0 OVER AREA WIDE @  I LINE DUP PLACE  2 FLOATS + PLACE  2E STROKE
    LOOP DROP ;

: SCANLINES ( addr1 addr2 -- )
    HIGH @ 0 ?DO
        0 OVER C!  OVER I WIDE @ * +  OVER 1+  WIDE @ MOVE  WIDE @ 1+ +
    LOOP 2DROP ;

: FRAME ( addr1 u -- addr2 )
    {: at u :}  u at 4 BE!  at 4 + u 4 + CRC32  at 8 + u + 4 BE!  at 12 + u + ;

: PNG ( addr1 u1 x addr2 -- )
    {: deflated length checksum png :}
    S\" \x89PNG\r\n\x1a\n" png SWAP MOVE
    S" IHDR" png 12 + SWAP MOVE
    WIDE @ png 16 + 4 BE!  HIGH @ png 20 + 4 BE!  8 png 24 + C!  png 25 + 4 ERASE
    png 8 + 13 FRAME
    S" IDAT" 2 PICK 4 + SWAP MOVE
    $78 OVER 8 + C!  $9C OVER 9 + C!  deflated OVER 10 + length MOVE  checksum OVER 10 + length + 4 BE!
    length 6 + FRAME
    S" IEND" 2 PICK 4 + SWAP MOVE  0 FRAME DROP ;

VARIABLE OUT

: WRITE ( addr1 u1 addr2 u2 -- )
    2SWAP OUT @ WRITE-FILE  OUT @ CLOSE-FILE  OR IF  -37 -ROT S" Unable to write %s." FORMAT THROW$  THEN  2DROP ;

: PACK ( addr1 u1 addr2 u2 x addr3 -- )
    2 PICK 63 + OVER >R >R  PNG  R> R> SWAP 2SWAP WRITE ;

: ENCODE ( addr1 u1 addr2 addr3 -- )
    TUCK SCANLINES
    AREA HIGH @ + 2DUP ADLER32 >R DEFLATE R>
    OVER 63 + ['] PACK ALLOCATE-EXECUTE ;

: SAVE ( addr1 u1 addr2 -- )
    DUP PAINT  AREA HIGH @ + ['] ENCODE ALLOCATE-EXECUTE ;

: DIGIT ( n -- char )  DUP 0 15 WITHIN IF  DIGITS + C@  ELSE  DROP [CHAR] 0  THEN ;

: CENTS ( F: r -- r ) ( -- n true | false )
    FDUP 100E F*  FDUP FABS 1E15 F< IF
        FDUP FDUP FLOOR F- 0.5E F- FABS  FOVER FABS 2.3E-16 F* F> IF  FROUND F>S TRUE EXIT  THEN
    THEN
    FDROP FALSE ;

: FRACTION ( u1 -- u2 u3 )
    DUP 100 MOD 0= IF  100 / 0 EXIT  THEN
    DUP 10 MOD 0= IF  10 / 1 EXIT  THEN
    2 ;

: NUMBER ( F: r -- ) ( -- addr u )
    2 DECIMALS  FDUP F0= IF  FDROP S" 0" EXIT  THEN
    DIGITS 15 REPRESENT DROP  WRITTEN WRITING !  IF  [CHAR] - PUT-CHAR  THEN
    DUP 0> IF
        DIGITS OVER 15 MIN PUT  DUP 15 - 0 MAX 0 ?DO  [CHAR] 0 PUT-CHAR  LOOP
    ELSE
        [CHAR] 0 PUT-CHAR
    THEN
    DUP DIGIT SWAP 1+ DIGIT
    DUP [CHAR] 0 = IF
        DROP  DUP [CHAR] 0 <> IF  [CHAR] . PUT-CHAR PUT-CHAR  ELSE  DROP  THEN
    ELSE
        [CHAR] . PUT-CHAR  SWAP PUT-CHAR PUT-CHAR
    THEN
    WRITTEN WRITING @ OVER - ;

VARIABLE END

: JOINED? ( addr -- flag )
    {: at :}  at F@ at 2 FLOATS - F@ F=  at FLOAT+ F@ at 1 FLOATS - F@ F=  AND ;

: APPEND ( addr u -- )  END @ SWAP DUP END +! MOVE ;

: APPEND-NUMBER ( F: r -- )
    CENTS IF
        FDROP  DUP >R ABS FRACTION SWAP 0 ROT
        <# ?DUP IF  0 DO # LOOP [CHAR] . HOLD  THEN  #S R> SIGN #>  APPEND EXIT
    THEN
    NUMBER APPEND ;

: SVG ( addr -- addr u )
    BASE @ >R DECIMAL  DUP END !
    S\" <svg xmlns=\"http://www.w3.org/2000/svg\" width=\"" APPEND ACROSS 4E F+ APPEND-NUMBER
    S\" \" height=\"" APPEND DOWN 4E F+ APPEND-NUMBER
    S\" \" viewBox=\"" APPEND LEFT-EDGE F@ 2E F- APPEND-NUMBER  S"  " APPEND TOP-EDGE F@ FNEGATE 2E F- APPEND-NUMBER
    S"  " APPEND ACROSS 4E F+ APPEND-NUMBER  S"  " APPEND DOWN 4E F+ APPEND-NUMBER
    S\" \">\n  <rect x=\"" APPEND LEFT-EDGE F@ 2E F- APPEND-NUMBER
    S\" \" y=\"" APPEND TOP-EDGE F@ FNEGATE 2E F- APPEND-NUMBER
    S\" \" width=\"" APPEND ACROSS 4E F+ APPEND-NUMBER
    S\" \" height=\"" APPEND DOWN 4E F+ APPEND-NUMBER
    S\" \" fill=\"white\"/>\n" APPEND
    #LINES @ IF
        S\"   <path d=\"" APPEND
        #LINES @ 0 ?DO
            I LINE
            I 0= IF  TRUE  ELSE  DUP JOINED? 0=  THEN IF
                S" M" APPEND  DUP F@ APPEND-NUMBER  S"  " APPEND  DUP FLOAT+ F@ FNEGATE APPEND-NUMBER  S"  " APPEND
            THEN
            S" L" APPEND  DUP 2 FLOATS + F@ APPEND-NUMBER  S"  " APPEND  3 FLOATS + F@ FNEGATE APPEND-NUMBER  S"  " APPEND
        LOOP
        -1 END +!
        S\" \" fill=\"none\" stroke=\"black\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>\n" APPEND
    THEN
    S\" </svg>\n" APPEND
    END @ OVER -  R> BASE ! ;


PUBLIC

: TURTLE ( -- )  GET-ORDER DUP 0= IF  -50 THROW  THEN  NIP OWN SWAP SET-ORDER ;
\G Replaces the first word list in the search order with the turtle package's, which holds the words for turtle graphics.
\G REQUIRE turtle already puts that word list in the search order, just after FORTH, so a program doesn't need TURTLE, but one written before turtle graphics were a package still works once it has the REQUIRE:
\G
\G     REQUIRE turtle
\G     ALSO TURTLE  100 FORWARD  PREVIOUS
\G
\G After ONLY, REQUIRE turtle puts the word list back.
\G
\G The turtle carries a pen around a page.
\G FORWARD and BACK move it, LEFT and RIGHT turn it, and it draws a line wherever it goes while its pen is down.
\G DRAW shows the drawing, and SAVE-SVG and SAVE-PNG save it as a picture:
\G
\G     : SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
\G     : SQUARES ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;
\G
\G It throws exception -50 if the search order is empty.
\G
\G TURTLE isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: FORWARD, RIGHT, DRAW, SAVE-SVG, SAVE-PNG, REQUIRE, ALSO, PREVIOUS

: FORWARD ( n -- )  S>F STEPS ;
\G Moves the turtle n steps the way it's facing, and draws a line along the way if its pen is down.
\G
\G     100 FORWARD  90 RIGHT  50 FORWARD
\G
\G The turtle starts in the middle of the page, facing up, with its pen down.
\G Steps are whole numbers, as in Logo.
\G DRAW fits the drawing to the screen whatever its size, and SAVE-SVG and SAVE-PNG make each step a pixel.
\G A negative n moves the turtle backward.
\G
\G FORWARD isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: BACK, RIGHT, LEFT, PEN-UP, DRAW, TURTLE

: BACK ( n -- )  S>F FNEGATE STEPS ;
\G Moves the turtle n steps backward, without turning it around, and draws a line along the way if its pen is down.
\G
\G     100 FORWARD  50 BACK
\G
\G BACK isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: FORWARD, HOME, TURTLE

: LEFT ( n -- )  360 MOD NEGATE TURN ;
\G Turns the turtle n degrees to the left, which is counterclockwise.
\G
\G     : TRIANGLE ( n -- )  3 0 DO  DUP FORWARD  120 LEFT  LOOP  DROP ;
\G
\G 90 LEFT makes a quarter turn and 360 LEFT a whole one.
\G Degrees are whole numbers, as in Logo, and a negative n turns the turtle right.
\G
\G LEFT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: RIGHT, FORWARD, HOME, TURTLE

: RIGHT ( n -- )  TURN ;
\G Turns the turtle n degrees to the right, which is clockwise.
\G
\G     : SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
\G
\G 90 RIGHT makes a quarter turn and 360 RIGHT a whole one.
\G Degrees are whole numbers, as in Logo, and a negative n turns the turtle left.
\G
\G RIGHT isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: LEFT, FORWARD, HOME, TURTLE

: PEN-UP ( -- )  FALSE PEN ! ;
\G Lifts the turtle's pen, so it moves without drawing until PEN-DOWN.
\G
\G     : GAP ( n -- )  PEN-UP FORWARD PEN-DOWN ;
\G     : DASHES ( -- )  5 0 DO  10 FORWARD  5 GAP  LOOP ;
\G
\G PEN-UP isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: PEN-DOWN, FORWARD, TURTLE

: PEN-DOWN ( -- )  TRUE PEN ! ;
\G Puts the turtle's pen down after PEN-UP, so it draws as it moves again.
\G
\G     : GAP ( n -- )  PEN-UP FORWARD PEN-DOWN ;
\G
\G The pen starts down.
\G
\G PEN-DOWN isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: PEN-UP, FORWARD, TURTLE

: HOME ( -- )  0E 0E GO  0 HEADING ! ;
\G Moves the turtle back to the middle of the page, facing up, where it started.
\G
\G     100 FORWARD  90 RIGHT  100 FORWARD  HOME
\G
\G As in Logo, it draws a line on the way if the pen is down, so that example draws a triangle.
\G Lift the pen first to go back without drawing:
\G
\G     PEN-UP HOME PEN-DOWN
\G
\G HOME isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: ERASE-DRAWING, PEN-UP, TURTLE

: ERASE-DRAWING ( -- )  0 #LINES !  0E 0E START  0E AT-X F!  0E AT-Y F!  0 HEADING !  TRUE PEN ! ;
\G Erases the turtle's drawing, and puts the turtle back in the middle of the page, facing up, with its pen down, ready to start a new one.
\G
\G     100 FORWARD  ERASE-DRAWING  DRAW
\G
\G ERASE-DRAWING isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: HOME, DRAW, TURTLE

: DRAW ( -- )
    #LINES @ 0= IF  EXIT  THEN
    0 DRAWING-SIZE FIT
    ACROSS SCALE F@ F* FROUND F>S 2 + 2/ WIDE !
    DOWN SCALE F@ F* FROUND F>S 4 + 4 / HIGH !
    AREA ['] SKETCH ALLOCATE-EXECUTE ;
\G Shows the turtle's drawing.
\G This draws a star:
\G
\G     : STAR ( n -- )  18 RIGHT  5 0 DO  DUP FORWARD  144 RIGHT  LOOP  DROP ;
\G     100 STAR DRAW
\G     \                 ⡜⡄
\G     \                ⢰⠁⢱
\G     \                ⡇  ⢇
\G     \               ⡸   ⠘⡄
\G     \              ⢠⠃    ⢱
\G     \              ⡎      ⢇
\G     \ ⠙⠫⡉⠉⠉⠉⠉⠉⠉⠉⠉⠉⡹⠉⠉⠉⠉⠉⠉⠉⠙⡍⠉⠉⠉⠉⠉⠉⠉⠉⠉⡩⠛⠁
\G     \   ⠈⠑⠤⡀     ⢠⠃        ⢱      ⣀⠔⠉
\G     \      ⠈⠒⢄   ⡜          ⢇  ⢀⠤⠊
\G     \         ⠉⠢⢴⠁          ⢘⡤⠒⠁
\G     \          ⢀⠇⠑⠢⣀      ⡠⠔⠁⢱
\G     \          ⡜    ⠑⠤⡀⢀⠔⠊    ⢇
\G     \         ⢰⠁    ⢀⠤⠊⠓⢄⡀    ⠘⡄
\G     \         ⡇   ⡠⠒⠁    ⠈⠢⢄   ⢱
\G     \        ⡸ ⣀⠔⠉          ⠉⠢⣀ ⢇
\G     \       ⢠⠧⠊                ⠑⠼⡄
\G
\G The drawing is made of braille characters, which have eight dots each, so it's more detailed than letters would be.
\G It's scaled to fit: in a terminal, as large as the screen allows, and otherwise in 60 characters by 16 lines, so it comes out the same every time.
\G DRAW leaves the drawing as it is, so the turtle can carry on and DRAW can show it again.
\G It prints nothing if nothing has been drawn.
\G
\G DRAW isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: SAVE-SVG, SAVE-PNG, ERASE-DRAWING, FORWARD, PLOT, TURTLE

: SAVE-SVG ( addr u -- )
    DUP #LINES @ 128 * 1024 + +  ALLOCATE THROW  {: name length buffer :}
    name buffer length MOVE
    buffer length + SVG  buffer length  ['] SPIT-FILE CATCH
    buffer FREE DROP  ?DUP IF  >R 2DROP 2DROP R> THROW  THEN ;
\G Saves the turtle's drawing in the file named by the string, as an SVG picture, which web browsers and drawing programs can open.
\G
\G     50 FORWARD  90 RIGHT  50 FORWARD
\G     S" corner.svg" SAVE-SVG
\G     S" corner.svg" SLURP-FILE  2DUP TYPE  DROP FREE THROW
\G     \ <svg xmlns="http://www.w3.org/2000/svg" width="54" height="54" viewBox="-2 -52 54 54">
\G     \   <rect x="-2" y="-52" width="54" height="54" fill="white"/>
\G     \   <path d="M0 0 L0 -50 L50 -50" fill="none" stroke="black" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>
\G     \ </svg>
\G
\G Each step is a pixel, and the lines are black and 2 pixels wide on a white background.
\G The picture is as large as the drawing, so it can be scaled to any size without getting blurry.
\G If there's no file with that name, it makes one, and otherwise it replaces what was in it.
\G
\G It throws exception -37 if it can't write the file.
\G
\G SAVE-SVG isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: SAVE-PNG, DRAW, ERASE-DRAWING, TURTLE

: SAVE-PNG ( addr u -- )
    ACROSS 4E F+ DOWN 4E F+ F* 16777216E F> IF
        -24 S" Requires a drawing of at most 16777216 pixels, so save it with SAVE-SVG instead." THROW$
    THEN
    ACROSS 4E F+ FNEGATE FLOOR FNEGATE F>S WIDE !
    DOWN 4E F+ FNEGATE FLOOR FNEGATE F>S HIGH !
    2DUP W/O BIN CREATE-FILE IF  DROP -37 -ROT S" Unable to write %s." FORMAT THROW$  THEN  OUT !
    AREA ['] SAVE ['] ALLOCATE-EXECUTE CATCH
    ?DUP IF  >R 2DROP 2DROP OUT @ CLOSE-FILE DROP R> THROW  THEN ;
\G Saves the turtle's drawing in the file named by the string, as a PNG picture, which any program that shows pictures can open.
\G
\G     50 FORWARD  90 RIGHT  50 FORWARD
\G     S" corner.png" SAVE-PNG
\G
\G It draws what SAVE-SVG does: each step is a pixel, and the lines are black and 2 pixels wide on a white background, with a margin of 2 pixels.
\G A PNG has a fixed number of pixels, so it gets blurry when it's scaled up, which an SVG doesn't.
\G If there's no file with that name, it makes one, and otherwise it replaces what was in it.
\G
\G It throws exception -24 if the picture would have more than 16777216 pixels, and exception -37 if it can't write the file.
\G
\G SAVE-PNG isn't part of the Forth 2012 standard, so other Forths may not have it.
\G
\G See also: SAVE-SVG, SAVE-CHART, DRAW, TURTLE

END-PACKAGE
