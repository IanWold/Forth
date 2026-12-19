\ Error: broken-definition.fth: Unclosed definition of DAILY-TOTAL.
\ Exit code: 1
TESTING a definition that's missing its semicolon at the end of the file

: HOURLY ( -- n )  4 ;
T{ HOURLY -> 4 }T

: DAILY-TOTAL ( -- n )
    HOURLY 24 *
