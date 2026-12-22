\ Command line: ians-forth --debug break-task.fth
1 CHANNEL VALUE ORDERS
TASK COOK  COOK CONSTRUCT
TASK OVEN  OVEN CONSTRUCT
: PREPARE ( n -- )  BREAK: 2 * . ;
: COOKING ( -- )  BEGIN ORDERS RECEIVE WHILE PREPARE REPEAT DROP ;
: BAKING ( -- )  60000 MS ;
' BAKING OVEN START-TASK
' COOKING COOK START-TASK
3 ORDERS SEND
4 ORDERS SEND
ORDERS CLOSE-CHANNEL
COOK JOIN
OVEN KILL
.( Done) CR
\ Input: .TASKS
\ Input: 
\ Input: c
\ Input: DROP 10
\ Input: c
\ Output: Stopped at BREAK: in PREPARE (break-task.fth:5:21), in task COOK. Other tasks wait until you carry on.
\ Output: Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
\ Output: <1> 3 | 2 * . ;
\ Output: OPERATOR  waiting  waits to send
\ Output: COOK      running
\ Output: OVEN      waiting  waits in MS, 60 s left
\ Output: <1> 3 | 2 * . ;
\ Output: <2> 3 2 | * . ;
\ Output: 6
\ Output: Stopped at BREAK: in PREPARE (break-task.fth:5:21), in task COOK. Other tasks wait until you carry on.
\ Output: Enter: next, I: into, O: out, C: continue, Q: quit, or type words to run them
\ Output: <1> 4 | 2 * . ;
\ Output: <1> 10 | 2 * . ;
\ Output: 20 Done
