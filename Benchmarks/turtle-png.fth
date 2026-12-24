\ Sizes: 1 20

REQUIRE turtle

: SQUARE ( n -- )  4 0 DO  DUP FORWARD  90 RIGHT  LOOP  DROP ;
: FLOWER ( -- )  36 0 DO  100 SQUARE  10 RIGHT  LOOP ;
: SAVED ( -- u )  S" flower.png" R/O OPEN-FILE THROW  DUP FILE-SIZE THROW D>S  SWAP CLOSE-FILE THROW ;
: BENCHMARK ( n -- )
    FLOWER
    0 ?DO  S" flower.png" SAVE-PNG  LOOP
    SAVED 23730 <> ABORT" Wrong picture" ;
