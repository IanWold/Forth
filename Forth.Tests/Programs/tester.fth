0 WARNINGS !
S" ../../forth-standard-test-suite/src/ttester.fs" INCLUDED
-1 WARNINGS !

:NONAME CR ERROR1 ; ERROR-XT !

SET-NEAR

: S= COMPARE 0= ;
: THROWN ['] EVALUATE CATCH DUP IF NIP NIP THEN ;

CR .( End of tester) CR
