INCLUDE traced/shapes.fth
: PERIMETER ( n -- n )  SIDES 2* ;
5 PERIMETER .
\ Error: trace-nested.fth:3:3: error: /: Division by zero. [-10]
\ Error:   at RATIO (traced/shapes.fth:1:23)
\ Error:   at SIDES (traced/shapes.fth:2:21)
\ Error:   at PERIMETER (trace-nested.fth:2:25)
\ Exit code: 1
