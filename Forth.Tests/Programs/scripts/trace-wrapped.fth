: SHARE ( total people -- each )  / ;
: SCOPED ( -- )  [: 100 0 SHARE DROP ;] SCOPE-EXECUTE ;
: HURRIED ( -- )  1000 ['] SCOPED TIMEOUT-EXECUTE ;
' HURRIED CATCH  DUP ERROR$ TYPE CR  ERROR-LOCATION TYPE CR
HURRIED
\ Output: Division by zero.
\ Output: SHARE (trace-wrapped.fth:1:35)
\ Error: trace-wrapped.fth:5:1: error: /: Division by zero. [-10]
\ Error:   at SHARE (trace-wrapped.fth:1:35)
\ Error:   at [: in SCOPED (trace-wrapped.fth:2:27)
\ Error:   at SCOPE-EXECUTE (built in)
\ Error:   at SCOPED (trace-wrapped.fth:2:41)
\ Error:   at TIMEOUT-EXECUTE (built in)
\ Error:   at HURRIED (trace-wrapped.fth:3:35)
\ Exit code: 1
