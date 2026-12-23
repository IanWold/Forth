\ Sizes: 1000 1000000
\ Forths: ians-forth gforth-fast pforth

: CHUNK ( i u -- addr )  CELLS ALLOCATE THROW  TUCK ! ;
: CYCLE ( i -- n )
    DUP 4 CHUNK  OVER 16 CHUNK  ROT 64 CHUNK
    DUP @  2 PICK @ +  3 PICK @ +  >R
    FREE THROW  SWAP FREE THROW  FREE THROW  R> ;
: BENCHMARK ( n -- )
    0  OVER 0 ?DO  I CYCLE +  LOOP
    SWAP DUP 1- * 2/ 3 * <> ABORT" Wrong total" ;
