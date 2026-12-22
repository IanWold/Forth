\ Command line: ians-forth --debug debug-task.fth
0 CHANNEL VALUE READINGS
TASK SENSOR  SENSOR CONSTRUCT
TASK LOGGER  LOGGER CONSTRUCT
: SCALE ( n -- n )  100 SWAP / ;
: SAMPLE ( -- )  BEGIN READINGS RECEIVE WHILE SCALE . REPEAT DROP ;
: KEEP ( -- )  60000 MS ;
' SAMPLE SENSOR START-TASK
' KEEP LOGGER START-TASK
PAUSE
20 READINGS SEND
0 READINGS SEND
.( Carried on) CR
READINGS CLOSE-CHANNEL
LOGGER KILL
\ Input: .S
\ Input: .TASKS
\ Input: exit
\ Output: 5
\ Output: Stopped where task SENSOR failed, with its stacks as they were. Other tasks wait while you're here, and leaving lets the task fail.
\ Output: <0>  ok
\ Output: OPERATOR  waiting  waits to send
\ Output: SENSOR    running
\ Output: LOGGER    waiting  waits in MS, 60 s left
\ Output:  ok
\ Output: Carried on
\ Error: debug-task.fth:12:12: error: /: Division by zero. [-10]
\ Error:   at SCALE (debug-task.fth:5:30)
\ Error:   at SAMPLE (debug-task.fth:6:47)
\ Error:   in task SENSOR
\ Exit code: 1
