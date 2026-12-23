\ Sizes: 1000 1000000

C-LIBRARY benchmark
C-FUNCTION C-ABS labs n -- n
END-C-LIBRARY

: BENCHMARK ( n -- )
    0 OVER 0 ?DO  I NEGATE C-ABS +  LOOP
    SWAP DUP 1- * 2/ <> ABORT" Wrong total" ;
