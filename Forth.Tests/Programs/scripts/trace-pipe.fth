4 MEMORY-PIPE VALUE INTO VALUE FROM
: STUCK ( -- )  S" too many bytes" INTO WRITE-FILE THROW ;
' STUCK CATCH .  -261 ERROR$ TYPE CR  -261 ERROR-LOCATION TYPE CR
STUCK
\ Output: -261 No task can run: OPERATOR waits to receive.
\ Output: STUCK (trace-pipe.fth:2:41)
\ Error: trace-pipe.fth:4:1: error: WRITE-FILE: No task can run: OPERATOR waits to receive. [-261]
\ Error:   at STUCK (trace-pipe.fth:2:41)
\ Exit code: 1
