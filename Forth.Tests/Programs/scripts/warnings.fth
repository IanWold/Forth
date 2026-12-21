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
\ Error: warnings.fth:2:1: warning: SQUARE says ( n -- n*n ) but leaves 2 items. [stack-comment]
\ Error: warnings.fth:3:1: warning: CUBE says ( n -- n*n*n ) but leaves 2 items. [stack-comment]
\ Error: warnings.fth:5:29: warning: EVALUATED says ( -- ) but leaves 1 item. [stack-comment]
\ Error: warnings.fth:10:1: warning: HALVES says ( n -- n/2 ) but leaves 2 items. [stack-comment]
\ Error: Warning: TYPED says ( -- ) but leaves 1 item.
