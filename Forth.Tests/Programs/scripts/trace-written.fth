VECTOR VALUE TIMES
: MIDDLE ( -- ) ( F: -- r )  TIMES CELL+ TIMES @ FMEDIAN ;
: REPORT ( -- )  MIDDLE F. ;
REPORT
\ Error: trace-written.fth:4:1: error: FMEDIAN: Requires at least 1 number. [-24]
\ Error:   at MIDDLE (trace-written.fth:2:50)
\ Error:   at REPORT (trace-written.fth:3:18)
\ Exit code: 1
