\ Sizes: 1 100
\ Forths: ians-forth gforth-fast pforth

64 CONSTANT WIDTH
64 CONSTANT HEIGHT
50 CONSTANT LIMIT
FVARIABLE REAL
FVARIABLE IMAGINARY

: >REAL ( x -- )  S>F WIDTH S>F F/ 2.5E0 F* -2E0 F+ REAL F! ;
: >IMAGINARY ( y -- )  S>F HEIGHT S>F F/ 2.5E0 F* -1.25E0 F+ IMAGINARY F! ;
: NEXT-Z ( -- ) ( F: zr zi -- zr' zi' )
    FOVER FOVER F* 2E0 F* IMAGINARY F@ F+
    FROT FDUP F*  FROT FDUP F*  F-  REAL F@ F+  FSWAP ;
: ESCAPED? ( -- flag ) ( F: zr zi -- zr zi )
    FOVER FDUP F*  FOVER FDUP F*  F+  4E0 FSWAP F< ;
: INSIDE? ( -- flag )
    0E0 0E0 TRUE  LIMIT 0 DO  NEXT-Z ESCAPED? IF  DROP FALSE LEAVE  THEN  LOOP  FDROP FDROP ;
: ROW ( n1 -- n2 )  WIDTH 0 DO  I >REAL  INSIDE? IF 1+ THEN  LOOP ;
: POINTS ( -- n )  0  HEIGHT 0 DO  I >IMAGINARY ROW  LOOP ;
: BENCHMARK ( n -- )
    0 ?DO  POINTS 1048 <> ABORT" Wrong count of points"  LOOP ;
