\ Sizes: 1 100
\ Forths: ians-forth gforth-fast pforth

: FIB ( n1 -- n2 )  DUP 2 < IF EXIT THEN  DUP 1- RECURSE  SWAP 2 - RECURSE + ;
: BENCHMARK ( n -- )
    0 ?DO  25 FIB 75025 <> ABORT" Wrong Fibonacci number"  LOOP ;
