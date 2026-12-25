INCLUDE ../tester.fth

TESTING WHAT AN ERROR CLEARS

1 2 3 4E NONSENSE                   \ Error: NONSENSE: Unable to recognize word.
T{ DEPTH FDEPTH -> 0 0 }T

5 >R NONSENSE                       \ Error: NONSENSE: Unable to recognize word.
R>                                  \ Error: R>: Requires 1 value on the return stack.

: UNFINISHED 1 2 NONSENSE ;         \ Error: NONSENSE: Unable to recognize word.
T{ STATE @ -> 0 }T
T{ [DEFINED] UNFINISHED -> FALSE }T

: FAILS {: A B :} 1 0 DO A 0 / LOOP ;
1 2 FAILS                           \ Error: FAILS: /: Division by zero.
: USES-LOCALS {: A B :} 2 0 DO A I + B I + LOOP ;
T{ 10 20 USES-LOCALS -> 10 20 11 21 }T

TESTING WHAT AN ERROR KEEPS

VARIABLE KEPT 7 KEPT ! NONSENSE 8 KEPT !        \ Error: NONSENSE: Unable to recognize word.
T{ KEPT @ -> 7 }T

HEX NONSENSE                        \ Error: NONSENSE: Unable to recognize word.
T{ BASE @ DECIMAL -> 16 }T

: KEPT-WORD 5 ; NONSENSE            \ Error: NONSENSE: Unable to recognize word.
T{ KEPT-WORD -> 5 }T

TESTING WHAT AN ERROR PUTS BACK

1 CELLS +USER UNIT  UNIT CATCH-RESTORES
1 CELLS +USER SPEED
1 UNIT !
2 UNIT ! 2 SPEED ! NONSENSE         \ Error: NONSENSE: Unable to recognize word.
T{ UNIT @ SPEED @ -> 1 2 }T

: SETS-THEN-FAILS 3 UNIT ! 1 0 / ;
SETS-THEN-FAILS                     \ Error: SETS-THEN-FAILS: /: Division by zero.
T{ UNIT @ -> 1 }T

4 UNIT ! ABORT
T{ UNIT @ -> 1 }T

5 UNIT ! QUIT
T{ UNIT @ -> 1 }T

1 CELLS +USER GUST
7 GUST ! GUST CATCH-RESTORES 8 GUST ! NONSENSE      \ Error: NONSENSE: Unable to recognize word.
T{ GUST @ -> 8 }T
9 GUST ! NONSENSE                   \ Error: NONSENSE: Unable to recognize word.
T{ GUST @ -> 8 }T

TESTING WHAT QUIT CLEARS AND KEEPS

1 2 3E QUIT NONSENSE
CONSTANT SECOND CONSTANT FIRST FCONSTANT FLOAT
T{ FIRST SECOND FLOAT -> 1 2 3E }T

: QUITS 5 >R QUIT ;
QUITS
R>                                  \ Error: R>: Requires 1 value on the return stack.

: UNFINISHED [ QUIT
T{ STATE @ -> 0 }T

7 -56 THROW
CONSTANT SEVENTH
T{ SEVENTH -> 7 }T

TESTING WHAT ABORT CLEARS AND KEEPS

1 2 3E ABORT NONSENSE
T{ DEPTH FDEPTH -> 0 0 }T

: ABORTS 1 2 ABORT ;
ABORTS
T{ DEPTH -> 0 }T

1 -1 THROW
T{ DEPTH -> 0 }T

TESTING WHAT CATCH REMEMBERS

: DIVIDES 1 0 / ;
: IGNORES ['] DIVIDES CATCH DROP ;

IGNORES
-10 THROW                           \ Error: Division by zero.

TESTING THE INPUT SOURCE AFTER AN ERROR

S" 1 0 /" EVALUATE                  \ Error: EVALUATE: /: Division by zero.
INCLUDE included/broken.fth         \ Error: included/broken.fth:2:5: error: /: Division by zero. [-10]
T{ SOURCE-ID BLK @ -> 0 0 }T

CR .( End of recovery tests) CR
