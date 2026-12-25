\ Sizes: 1 20000

CREATE READINGS  3 , 5 , 9 , 4 , 12 , 7 , 8 , 15 , 11 , 6 , 2 , 10 , 13 , 9 , 14 , 4 , 7 , 12 , 5 , 8 , 16 , 3 , 9 , 11 ,
: BENCHMARK ( n -- )
    0 ?DO  READINGS 24 ['] SPARKLINE >STRING-EXECUTE  DUP 24 <> ABORT" Wrong sparkline"  DROP FREE THROW  LOOP ;
