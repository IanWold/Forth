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
ioc
-> 25 }T

T{ 3 4 DBG SUM-SQUARES
o
-> 25 }T

T{ 3 4 DBG SUM-SQUARES
 q
-> 3 16 }T

T{ 3 4 DBG SUM-SQUARES
xyz?!c
-> 25 }T

T{ 5 DBG ADD-TWICE
iiiiiiiiiiiiii
-> 15 }T

T{ 3 DBG COUNT-UP
  i ic
-> 0 1 2 }T

DBG FAILS                           \ Error: DBG: FAILS: /: Division by zero.
c
T{ DEPTH -> 0 }T

CR .( End of debugger tests) CR

7 DBG SQUARE
