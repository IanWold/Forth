TASK SENSOR  SENSOR CONSTRUCT
: READ-SENSOR ( -- )  1 0 / DROP ;
' READ-SENSOR SENSOR START-TASK  PAUSE
.( Leaving with status 0 anyway) CR
0 (BYE)
\ Output: Leaving with status 0 anyway
\ Error: tasks-status.fth:3:34: error: /: Division by zero. [-10]
\ Error:   at READ-SENSOR (tasks-status.fth:2:27)
\ Error:   in task SENSOR
