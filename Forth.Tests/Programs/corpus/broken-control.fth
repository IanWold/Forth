\ Error: broken-control.fth:11:5: error: ;: Unclosed ELSE. [-22]
\ Exit code: 1
TESTING an IF that's missing its THEN

: DRY? ( mm -- flag )  0= ;
T{ 0 DRY? -> TRUE }T

: CLASSIFY ( mm -- n )
    DUP DRY? IF DROP 0 ELSE
        10 < IF 1 ELSE 2 THEN
    ;
: LABEL ( mm -- addr u )  CLASSIFY 2 = IF S" heavy" ELSE S" light" THEN ;
.( INCORRECT RESULT: ran after the unclosed IF) CR

\ Check: broken-control.fth:11:5: error: ;: Unclosed ELSE. [-22]
\ Format: broken-control.fth:8:1: note: Left as written through line 11, since its control structures don't match. [format]
