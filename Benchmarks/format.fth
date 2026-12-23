\ Sizes: 1000 1000000

: ROW ( n -- addr u )  S" Apples" ROT DUP S>F 4E0 F/  S" %-8s%6d%9.2f" FORMAT ;
: BENCHMARK ( n -- )
    0 OVER 0 ?DO  I ROW NIP +  LOOP
    SWAP 23 * <> ABORT" Wrong length" ;
