TASK SENSOR  SENSOR CONSTRUCT
: READ-SENSOR ( -- )  10 MS  1 0 / DROP ;
' READ-SENSOR SENSOR START-TASK
.( Carried on) CR
\ Output: Carried on
\ Error: SENSOR: READ-SENSOR: /: Division by zero.
\ Error:   at READ-SENSOR (tasks-unjoined.fth:2:34)
\ Exit code: 1
