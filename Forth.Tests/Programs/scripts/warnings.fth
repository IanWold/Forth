\ Command line: ians-forth warnings.fth -e ": TYPED ( -- )  1 ; BYE"
: SQUARE ( n -- n*n )  DUP DUP * ;
: CUBE ( n -- n*n*n )
    DUP DUP SQUARE * ;
S" : EVALUATED ( -- )  1 ;" EVALUATE
0 WARNINGS !
: QUIET ( -- )  1 ;
-1 WARNINGS !
: HALF ( n -- n/2 )  ASSERT( DUP 2 MOD 0= )  2/ ;
: HALVES ( n -- n/2 )  ASSERT( DUP 0> DUP )  2/ ;
5 SQUARE . .
\ Output: 25 5
\ Error: warnings.fth:2: Warning: SQUARE says ( n -- n*n ) but leaves 2 items.
\ Error: warnings.fth:3: Warning: CUBE says ( n -- n*n*n ) but leaves 2 items.
\ Error: warnings.fth:5: Warning: EVALUATED says ( -- ) but leaves 1 item.
\ Error: warnings.fth:10: Warning: HALVES says ( n -- n/2 ) but leaves 2 items.
\ Error: Warning: TYPED says ( -- ) but leaves 1 item.
