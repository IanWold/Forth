INCLUDE ../tester.fth

TESTING BREAK:

: AVERAGE ( sum count -- n )  BREAK: / ;
: TALLY ( n -- n )  0 SWAP 0 ?DO BREAK: I + LOOP ;
: SCALED ( n -- n )  [: BREAK: 10 * ;] EXECUTE ;
: MEASURE ( n "name" -- )  CREATE , DOES> ( -- n )  BREAK: @ ;

T{ 10 2 AVERAGE

-> 5 }T

T{ 10 2 AVERAGE
c
-> 5 }T

T{ 10 2 AVERAGE
DROP 5
c
-> 2 }T

T{ 10 2 AVERAGE
DEPTH
c
-> 10 1 }T

T{ 10 2 AVERAGE
2DROP NO-SUCH-WORD                  \ Error: NO-SUCH-WORD: Unable to recognize word.
c
-> 5 }T

T{ 10 2 AVERAGE
q
-> 10 2 }T

T{ 3 TALLY
c
100 +
c
c
-> 103 }T

T{ 3 TALLY
c
c
c
-> 3 }T

T{ 4 SCALED
c
-> 40 }T

42 MEASURE ANSWER
T{ ANSWER
c
-> 42 }T

TASK HELPER  HELPER CONSTRUCT
VARIABLE RESULT
: HELP-OUT ( -- )  7 BREAK: 6 * RESULT ! ;
' HELP-OUT HELPER START-TASK
HELPER JOIN
T{ DEPTH -> 1 }T
T{ HELPER TASK-STATE -> TASK-RUNNING }T
T{ OPERATOR TASK-STATE -> TASK-WAITING }T
DROP 8
c
T{ RESULT @ -> 48 }T

T{ S" BREAK:" ' EVALUATE CATCH NIP NIP -> -14 }T

CR .( End of BREAK: tests) CR
