\ Sizes: 1000 10000000

: AREA ( side -- n )  DUP * ;

3 VALUE TILE

: BENCHMARK ( n -- )
    0 OVER 0 ?DO  TILE AREA +  LOOP
    SWAP 9 * <> ABORT" Wrong total" ;
