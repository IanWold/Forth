INCLUDE ../tester.fth

TESTING DBG

: SQUARE ( n -- n*n )  DUP * ;
: SUM-SQUARES ( n1 n2 -- n3 )  SQUARE SWAP SQUARE + ;
: ADD ( n1 n2 -- n3 )  {: a b :} a b + ;
: ADD-TWICE ( n -- n )  {: x :} x x ADD x ADD ;
: COUNT-UP ( n -- )  0 ?DO I LOOP ;
: FAILS ( -- n )  1 0 / ;

T{ 3 4 DBG SUM-SQUARES
c
-> 25 }T

T{ 3 4 DBG SUM-SQUARES




-> 25 }T

T{ 3 4 DBG SUM-SQUARES
i
o
C
-> 25 }T

T{ 3 4 DBG SUM-SQUARES
o
-> 25 }T

T{ 3 4 DBG SUM-SQUARES

q
-> 3 16 }T

T{ 3 4 DBG SUM-SQUARES
DROP 5
c
-> 34 }T

T{ 3 4 DBG SUM-SQUARES
2DROP NO-SUCH-WORD                  \ Error: NO-SUCH-WORD: Unable to recognize word.
c
-> 25 }T

1 CELLS +USER STEPS  STEPS CATCH-RESTORES

T{ 3 4 DBG SUM-SQUARES
6 STEPS !
7 STEPS ! NO-SUCH-WORD              \ Error: NO-SUCH-WORD: Unable to recognize word.
c
STEPS @ -> 25 6 }T

T{ 3 4 DBG SUM-SQUARES
: TRIPLE ( n -- n*3 )  3 * ;
TRIPLE
c
-> 153 }T

T{ 5 DBG ADD-TWICE
i
i
i
i
i
i
i
i
i
i
i
i
i
i
-> 15 }T

T{ 3 DBG COUNT-UP


i

i
c
-> 0 1 2 }T

T{ 2 DBG COUNT-UP


100
c
-> 100 0 1 }T

T{ 3 4 DBG SUM-SQUARES
QUIT
-> 3 4 }T

DBG FAILS                           \ Error: DBG: FAILS: /: Division by zero.
c
T{ DEPTH -> 0 }T

: DIGITS ( -- )  -24 S" Requires digits." THROW$ ;
: NO-SPEED ( -- )  -24 S" Requires a speed." THROW$ ;
: QUIETLY ( -- )  ['] DIGITS CATCH DROP ;
: CHECK-SPEED ( -- )  QUIETLY  -24 S" Requires a positive speed." THROW$ ;
: SETTLE ( -- )  ['] NO-SPEED CATCH ?DUP IF  QUIETLY  S" Unable to settle." THROW$  THEN ;

DBG CHECK-SPEED                     \ Error: DBG: CHECK-SPEED: Requires a positive speed.
i
c
DBG SETTLE                          \ Error: DBG: SETTLE: Unable to settle: NO-SPEED: Requires a speed.




i
c
T{ DEPTH -> 0 }T

CR .( End of debugger tests) CR

7 DBG SQUARE
