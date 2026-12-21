\ Error: broken-runtime.fth:21:12: error: /: Division by zero. [-10]
\ Error:   at AVERAGE (broken-runtime.fth:12:8)
\ Error:   at DAILY-REPORT (broken-runtime.fth:15:5)
\ Exit code: 1
TESTING an error that happens while words run, deep inside them

: TOTAL ( addr n -- sum )
    0 -ROT
    CELLS OVER + SWAP ?DO I @ + 1 CELLS +LOOP ;
: AVERAGE ( addr n -- avg )
    DUP >R TOTAL
    R> / ;
: DAILY-REPORT ( addr n -- )
    ." Average: "
    AVERAGE . ;
CREATE READINGS  3 , 5 , 7 ,
T{ READINGS 3 TOTAL READINGS 3 AVERAGE -> 15 5 }T
T{ READINGS 3 S" Average: 5 " ' DAILY-REPORT PRINTS? -> TRUE }T

READINGS 3 DAILY-REPORT CR
READINGS 0 DAILY-REPORT CR
.( INCORRECT RESULT: ran after the division by zero) CR
