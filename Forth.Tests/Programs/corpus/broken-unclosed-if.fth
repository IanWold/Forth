\ Error: broken-unclosed-if.fth:8:22: error: [IF]: Unclosed [IF]. [-58]
\ Exit code: 1
TESTING an [IF] that's never closed, which skips the rest of the file and is an error where it opened

: CALIBRATE ( n -- n' )  2 - ;
T{ 21 CALIBRATE -> 19 }T

[DEFINED] CALIBRATED [IF]
    : CALIBRATED ( n -- n' )  CALIBRATE ;
.( INCORRECT RESULT: ran after an [IF] that was false) CR
T{ 1 -> 2 }T

\ Check: broken-unclosed-if.fth:8:22: error: [IF]: Unclosed [IF]. [-58]
