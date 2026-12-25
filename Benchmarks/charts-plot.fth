\ Sizes: 1 2000

: BENCHMARK ( n -- )
    0 ?DO  ['] FSIN 0E 6E ['] PLOT >STRING-EXECUTE  DUP 702 <> ABORT" Wrong graph"  DROP FREE THROW  LOOP ;
