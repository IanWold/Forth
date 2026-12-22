TASK LEAVER  LEAVER CONSTRUCT
TASK SLEEPER  SLEEPER CONSTRUCT
: LEAVE-SOON ( -- )  3 0 DO PAUSE LOOP  ." Leaving" CR  BYE ;
: SLEEP ( -- )  STOP ." INCORRECT RESULT: ran after BYE in a task" CR ;
' LEAVE-SOON LEAVER START-TASK
' SLEEP SLEEPER START-TASK
.( The file ends here) CR
\ Output: The file ends here
\ Output: Leaving
