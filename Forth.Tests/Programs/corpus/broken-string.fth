\ Error: broken-string.fth:9:3: error: FORECAST: Unable to recognize word. [-13]
\ Exit code: 1
TESTING a string that's missing its closing quotation mark

: SUNNY ( -- )  ." Sunny" ;
T{ S" Sunny" ' SUNNY PRINTS? -> TRUE }T

: GREET ( -- )  ." Good morning ;
: FORECAST ( -- )  ." Rain later" ;
: BRIEFING ( -- )  GREET FORECAST ;
.( INCORRECT RESULT: ran after the unclosed string) CR

\ Check: broken-string.fth:9:3: error: FORECAST: Unable to recognize word. [-13]
\ Check: broken-string.fth:10:26: error: FORECAST: Unable to recognize word. [-13]
\ Format: broken-string.fth:8:1: note: Left as written through line 9, since : starts a definition inside another. [format]
