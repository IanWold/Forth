: COUNTDOWN ( n -- )  DUP 0= IF 1 SWAP / THEN 1- RECURSE ;
3 COUNTDOWN
\ Error: trace-recursion.fth:2:3: error: /: Division by zero. [-10]
\ Error:   at COUNTDOWN (trace-recursion.fth:1:40)
\ Error:   at COUNTDOWN (trace-recursion.fth:1:50), 3 times
\ Exit code: 1
