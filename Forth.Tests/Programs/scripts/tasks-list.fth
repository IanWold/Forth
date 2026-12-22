1 CHANNEL VALUE ORDERS
TASK COOK  COOK CONSTRUCT
TASK OVEN  OVEN CONSTRUCT
TASK WAITER  WAITER CONSTRUCT
TASK PORTER  PORTER CONSTRUCT
TASK CLEANER  CLEANER CONSTRUCT
TASK SPARE  SPARE CONSTRUCT
: COOKING ( -- )  BEGIN ORDERS RECEIVE WHILE DROP REPEAT DROP ;
: BAKING ( -- )  60000 MS ;
: SERVING ( -- )  STOP ;
: CARRYING ( -- )  1 0 / DROP ;
: CLEANING ( -- )  ;
' COOKING COOK START-TASK
' BAKING OVEN START-TASK
' SERVING WAITER START-TASK
' CARRYING PORTER START-TASK
' CLEANING CLEANER START-TASK
PAUSE PAUSE
.TASKS
PORTER ' JOIN CATCH . CR
OVEN KILL  WAITER AWAKEN  ORDERS CLOSE-CHANNEL  COOK JOIN  WAITER JOIN
.TASKS
\ Output: OPERATOR  running
\ Output: COOK      waiting  waits to receive
\ Output: OVEN      waiting  waits in MS, 60 s left
\ Output: WAITER    waiting  waits for AWAKEN
\ Output: PORTER    failed
\ Output: CLEANER   ended
\ Output: SPARE     made
\ Output: -10
\ Output: OPERATOR  running
\ Output: COOK      ended
\ Output: OVEN      cancelled
\ Output: WAITER    ended
\ Output: PORTER    failed
\ Output: CLEANER   ended
\ Output: SPARE     made
\ Error: tasks-list.fth:18:1: error: /: Division by zero. [-10]
\ Error:   at CARRYING (tasks-list.fth:11:24)
\ Error:   in task PORTER
