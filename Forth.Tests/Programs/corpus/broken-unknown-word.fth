\ Error: broken-unknown-word.fth:12:5: error: CELCIUS: Unable to recognize word. [-13]
\ Exit code: 1
TESTING a word that's misspelled in the middle of a definition

: CELSIUS ( f -- c )  32 - 5 9 */ ;
: FROST? ( f -- flag )
    CELSIUS
    0 <= ;
T{ 212 CELSIUS 23 FROST? -> 100 TRUE }T
: THAW? ( f -- flag )
    DUP 0= IF DROP FALSE EXIT THEN
    CELCIUS
    0 > ;
: REPORT ( f -- )  THAW? IF ." Thawing" THEN ;
.( INCORRECT RESULT: ran after the misspelled word) CR

\ Check: broken-unknown-word.fth:12:5: error: CELCIUS: Unable to recognize word. [-13]
