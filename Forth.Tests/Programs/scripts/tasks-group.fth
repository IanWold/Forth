S" The mirror is down." EXCEPTION CONSTANT MIRROR-DOWN
: TIDY ( x -- )  DROP ." Cancelled the slow download" CR ;
: SLOW ( -- )  0 ['] TIDY EXECUTE-LATER  BEGIN 10 MS AGAIN ;
: BROKEN ( -- )  10 MS  1 0 / DROP ;
: MIRROR ( -- )  ['] STOP CATCH DROP  MIRROR-DOWN THROW ;
: DOWNLOADS ( -- )  ['] SLOW EXECUTE-TASK DROP  ['] MIRROR EXECUTE-TASK DROP  ['] BROKEN EXECUTE-TASK DROP ;
' DOWNLOADS TASK-GROUP-EXECUTE
.( Not reached) CR
\ Output: Cancelled the slow download
\ Error: tasks-group.fth:7:13: warning: MIRROR failed after an earlier error in its group: MIRROR: THROW: The mirror is down. [task]
\ Error: tasks-group.fth:7:13: error: /: Division by zero. [-10]
\ Error:   at BROKEN (tasks-group.fth:4:29)
\ Error:   at TASK-GROUP-EXECUTE (built in)
\ Error:   in task BROKEN
\ Exit code: 1
