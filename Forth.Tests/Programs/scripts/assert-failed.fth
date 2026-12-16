: HALF ( n -- n/2 )
    ASSERT( DUP 2 MOD 0= )  2/ ;
10 HALF .
7 HALF .
\ Output: 5
\ Error: assert-failed.fth:4: HALF: Assertion failed at assert-failed.fth:2.
\ Exit code: 1
