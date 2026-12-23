\ Sizes: 1 500
\ Forths: ians-forth gforth-fast pforth

8190 CONSTANT #FLAGS
CREATE FLAGS #FLAGS CHARS ALLOT

: FLAG ( i -- addr )  CHARS FLAGS + ;
: CLEAR-FLAGS ( -- )  FLAGS #FLAGS CHARS 1 FILL ;
: STRIKE ( step i -- )  BEGIN DUP #FLAGS < WHILE  0 OVER FLAG C!  OVER +  REPEAT 2DROP ;
: PRIME ( i -- )  DUP 2* 3 +  TUCK + STRIKE ;
: PRIMES ( -- n )
    CLEAR-FLAGS  0  #FLAGS 0 DO  I FLAG C@ IF  I PRIME 1+  THEN  LOOP ;
: BENCHMARK ( n -- )
    0 ?DO  PRIMES 1899 <> ABORT" Wrong count of primes"  LOOP ;
