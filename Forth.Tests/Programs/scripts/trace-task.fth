TASK SENSOR  SENSOR CONSTRUCT
: READING ( -- n )  100 0 / ;
: SAMPLE ( -- )  READING DROP ;
' SAMPLE SENSOR START-TASK  PAUSE
.( Carried on) CR
\ Output: Carried on
\ Error: trace-task.fth:4:29: error: /: Division by zero. [-10]
\ Error:   at READING (trace-task.fth:2:27)
\ Error:   at SAMPLE (trace-task.fth:3:18)
\ Error:   in task SENSOR
\ Exit code: 1
