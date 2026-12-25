\ Error: broken-definition.fth:8:1: error: Unclosed definition of DAILY-TOTAL. [-22]
\ Exit code: 1
TESTING a definition that's missing its semicolon at the end of the file, which is an error where it starts

: HOURLY ( -- n )  4 ;
T{ HOURLY -> 4 }T

: DAILY-TOTAL ( -- n )
    HOURLY 24 *

\ Check: broken-definition.fth:8:1: error: Unclosed definition of DAILY-TOTAL. [-22]
\ Format: broken-definition.fth:8:1: note: Left as written through line 12, since its definition isn't closed. [format]
