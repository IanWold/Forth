\ Sizes: 1 200

REQUIRE turtle

: SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
: FLOWER ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;
: SAVED ( -- u )  S" flower.svg" R/O OPEN-FILE THROW  DUP FILE-SIZE THROW D>S  SWAP CLOSE-FILE THROW ;
: BENCHMARK ( n -- )
    FLOWER
    0 ?DO  S" flower.svg" SAVE-SVG  LOOP
    SAVED 1851 <> ABORT" Wrong picture" ;
