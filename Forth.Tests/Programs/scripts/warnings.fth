\ Command line: ians-forth warnings.fth -e ": TYPED ( -- )  1 ; BYE"
: SQUARE ( n -- n*n )  DUP DUP * ;
: CUBE ( n -- n*n*n )
    DUP DUP SQUARE * ;
S" : EVALUATED ( -- )  1 ;" EVALUATE
0 WARNINGS !
: QUIET ( -- )  1 ;
-1 WARNINGS !
5 SQUARE . .
\ Output: 25 5
\ Error: warnings.fth:2: Warning: SQUARE says ( n -- n*n ) but leaves 2 items.
\ Error: warnings.fth:3: Warning: CUBE says ( n -- n*n*n ) but leaves 2 items.
\ Error: warnings.fth:5: Warning: EVALUATED says ( -- ) but leaves 1 item.
\ Error: Warning: TYPED says ( -- ) but leaves 1 item.
