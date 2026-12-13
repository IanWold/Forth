TESTING SPARKLINE

CREATE SALES  3 , 5 , 9 , 4 , 12 , 7 ,
CREATE LEVELS  4 , 4 , 4 ,
CREATE ENDS  0 INVERT 1 RSHIFT DUP , INVERT , 0 ,

T{ SALES 6 SPARKLINE S" ▁▃▆▂█▄" PRINTS -> TRUE }T
T{ LEVELS 3 SPARKLINE S" ▁▁▁" PRINTS -> TRUE }T
T{ SALES 1 SPARKLINE S" ▁" PRINTS -> TRUE }T
T{ SALES 0 SPARKLINE S" " PRINTS -> TRUE }T
T{ ENDS 3 SPARKLINE S" █▁▅" PRINTS -> TRUE }T
T{ ." a" SALES 2 SPARKLINE ." b" S" a▁█b" PRINTS -> TRUE }T
T{ SALES -1 ' SPARKLINE CATCH NIP NIP -> -9 }T

TESTING PLOT

: FIVE ( F: x -- y )  FDROP 5E ;
: NOTHING ( F: x -- y )  FDROP 0E 0E F/ ;
: VANISH ( F: x -- )  FDROP ;
: REFUSE ( F: x -- y )  77 THROW ;
: BELOW ( F: x -- y )  FNEGATE ;

T{ ' FIVE 0E 1E PLOT S\" \n5 ┤⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉\n  │\n" MENTIONS -> TRUE }T
T{ ' FIVE 0E 1E PLOT PRINTED NIP -> 15 4 * 64 + }T
T{ ." x" ' FIVE 0E 1E PLOT PRINTED DROP 5 S\" x\n  │" S= -> TRUE }T
T{ ' BELOW 0E 1E PLOT S\"  0 ┤⠑⠢⢄⡀" MENTIONS -> TRUE }T
T{ ' BELOW 0E 1E PLOT S\" \n-1 ┤" MENTIONS -> TRUE }T
T{ ' BELOW 1E 0E PLOT S\"  0 ┤" MENTIONS -> TRUE }T
T{ ' FLN -1E 1E PLOT S" 0 ┤" MENTIONS -> TRUE }T
T{ ' NOTHING 0E 1E ' PLOT CATCH NIP FDROP FDROP -> -24 }T
T{ ' VANISH 0E 1E ' PLOT CATCH NIP FDROP FDROP -> -45 }T
T{ ' REFUSE 0E 1E ' PLOT CATCH NIP FDROP FDROP -> 77 }T
T{ 0E 1E -1 ' PLOT CATCH NIP FDROP FDROP -> -256 }T

TESTING TURTLE FORWARD BACK LEFT RIGHT PEN-UP PEN-DOWN HOME ERASE-DRAWING SAVE-SVG

ALSO TURTLE

: SVG= ( addr u -- flag )
    S" picturetest.svg" SAVE-SVG  S" picturetest.svg" SLURP-FILE  2DUP 2>R  S=  2R> DROP FREE THROW ;

: DRAWN ( addr u -- flag )
    S" picturetest.svg" SAVE-SVG  S" picturetest.svg" SLURP-FILE  2DUP 2>R  2SWAP SEARCH NIP NIP  2R> DROP FREE THROW ;

T{ ERASE-DRAWING S\" <svg xmlns=\"http://www.w3.org/2000/svg\" width=\"4\" height=\"4\" viewBox=\"-2 -2 4 4\">\n  <rect x=\"-2\" y=\"-2\" width=\"4\" height=\"4\" fill=\"white\"/>\n</svg>\n" SVG= -> TRUE }T
T{ ERASE-DRAWING 50 FORWARD 90 RIGHT 50 FORWARD S\" <svg xmlns=\"http://www.w3.org/2000/svg\" width=\"54\" height=\"54\" viewBox=\"-2 -52 54 54\">\n  <rect x=\"-2\" y=\"-52\" width=\"54\" height=\"54\" fill=\"white\"/>\n  <path d=\"M0 0 L0 -50 L50 -50\" fill=\"none\" stroke=\"black\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>\n</svg>\n" SVG= -> TRUE }T
T{ ERASE-DRAWING 100 FORWARD 50 BACK S\" d=\"M0 0 L0 -100 L0 -50\"" DRAWN -> TRUE }T
T{ ERASE-DRAWING 90 LEFT 10 FORWARD S\" d=\"M0 0 L-10 0\"" DRAWN -> TRUE }T
T{ ERASE-DRAWING 450 RIGHT 10 FORWARD -90 LEFT 10 FORWARD -5 BACK S\" d=\"M0 0 L10 0 L10 10 L10 15\"" DRAWN -> TRUE }T
T{ ERASE-DRAWING 30 RIGHT 100 FORWARD S\" d=\"M0 0 L50 -86.6\"" DRAWN -> TRUE }T
T{ ERASE-DRAWING 10 FORWARD PEN-UP 10 FORWARD PEN-DOWN 10 FORWARD S\" d=\"M0 0 L0 -10 M0 -20 L0 -30\"" DRAWN -> TRUE }T
T{ ERASE-DRAWING 30 FORWARD 90 RIGHT 40 FORWARD HOME 10 FORWARD S\" d=\"M0 0 L0 -30 L40 -30 L0 0 L0 -10\"" DRAWN -> TRUE }T
T{ ERASE-DRAWING 30 FORWARD PEN-UP HOME PEN-DOWN 90 RIGHT 5 FORWARD S\" d=\"M0 0 L0 -30 M0 0 L5 0\"" DRAWN -> TRUE }T
T{ ERASE-DRAWING 0 FORWARD PEN-UP 10 FORWARD S" <path" DRAWN -> FALSE }T
T{ PEN-UP 90 RIGHT 10 FORWARD ERASE-DRAWING 10 FORWARD S\" d=\"M0 0 L0 -10\"" DRAWN -> TRUE }T
T{ S" no/such/folder/picturetest.svg" ' SAVE-SVG CATCH NIP NIP -> -37 }T

TESTING DRAW

: SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;

T{ ERASE-DRAWING DRAW S" " PRINTS -> TRUE }T
T{ ERASE-DRAWING PEN-UP 10 FORWARD DRAW S" " PRINTS -> TRUE }T
T{ ERASE-DRAWING 10 FORWARD DRAW S\" ⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n⡇\n" PRINTS -> TRUE }T
T{ ERASE-DRAWING 90 RIGHT 10 FORWARD DRAW S\" ⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉\n" PRINTS -> TRUE }T
T{ ERASE-DRAWING 10 SQUARE DRAW S\" ⡏⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⠉⢹\n⡇                              ⢸\n" MENTIONS -> TRUE }T
T{ ERASE-DRAWING 10 SQUARE DRAW S\" ⣇⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣀⣸\n" MENTIONS -> TRUE }T
T{ ERASE-DRAWING 1000 SQUARE DRAW PRINTED NIP -> 16 33 * }T
T{ ." x" ERASE-DRAWING 10 FORWARD DRAW PRINTED DROP 3 S\" x\n⡇" S= -> TRUE }T
T{ DRAW DRAW PRINTED NIP -> 32 2 * }T

ERASE-DRAWING
PREVIOUS
