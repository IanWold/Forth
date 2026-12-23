0 WARNINGS !
S" ../../forth-standard-test-suite/src/ttester.fs" INCLUDED
-1 WARNINGS !

:NONAME CR ERROR1 ; ERROR-XT !

SET-NEAR

: S= ( addr1 u1 addr2 u2 -- flag )  COMPARE 0= ;
: THROWN ( i*x addr u -- j*x n )  ['] EVALUATE CATCH DUP IF NIP NIP THEN ;

CR .( End of tester) CR
