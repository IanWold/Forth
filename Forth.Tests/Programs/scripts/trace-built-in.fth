: SCALE ( n -- n )  [: 0 / ;] EXECUTE ;
: APPLY ( xt -- )  EXECUTE ;
5 ' SCALE APPLY
\ Error: trace-built-in.fth:3:11: error: /: Division by zero. [-10]
\ Error:   at [: in SCALE (trace-built-in.fth:1:26)
\ Error:   at EXECUTE (built in)
\ Error:   at SCALE (trace-built-in.fth:1:31)
\ Error:   at EXECUTE (built in)
\ Error:   at APPLY (trace-built-in.fth:2:20)
\ Exit code: 1
