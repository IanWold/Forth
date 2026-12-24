TASK WORKER  WORKER CONSTRUCT
TASK WATCHER  WATCHER CONSTRUCT
0 CHANNEL VALUE JOBS
: TIDY ( x -- )  DROP ." Watcher tidied up" CR ;
: WORK ( -- )  BEGIN JOBS RECEIVE WHILE . REPEAT DROP ;
: WATCH ( -- )  0 ['] TIDY EXECUTE-LATER DROP  STOP ;
' WORK WORKER START-TASK
' WATCH WATCHER START-TASK
.( Nothing closes the channel) CR
\ Output: Nothing closes the channel
\ Output: Watcher tidied up
\ Error: No task can run: WORKER waits to receive, WATCHER waits for AWAKEN.
\ Exit code: 1
