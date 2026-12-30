\ A callback that MARKER gives back while a C function is still calling it throws -305 at the C function's next call, and its slot isn't used again
S" ../clibrary.fth" INCLUDED
VARIABLE TICKS
VARIABLE PROGRESS
: OTHER ( -- n )  ." Other" CR  1 ;
: STEPPING ( -- )  10000 1 PROGRESS @ CT-RUN-STEPS DROP ;
: SPARES ( n -- )  0 DO  S" :NONAME ( -- n )  0 ; CT-PROGRESS DROP" EVALUATE  LOOP ;
: TICKED ( -- )  BEGIN  1 MS  TICKS @  UNTIL ;
TASK STEPPER  STEPPER CONSTRUCT
MARKER FORGET-TICK
: TICK ( -- n )  1 TICKS +!  0 ;
' TICK CT-PROGRESS PROGRESS !
' STEPPING STEPPER START-TASK
TICKED
FORGET-TICK
STEPPER ' JOIN CATCH . CR
CT-STEPS-DONE 10000 < . CR
15 SPARES
' OTHER ' CT-PROGRESS CATCH . DROP CR
\ Output: -305
\ Output: -1
\ Output: -296
