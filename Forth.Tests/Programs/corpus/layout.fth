TESTING a file laid out against the conventions

: DRY? ( mm -- flag ) 0= ;
: CLASSIFY ( mm -- n )
  DUP DRY? IF  DROP 0  ELSE
  10 < IF 1 ELSE 2 THEN
  THEN ;
T{ 0 CLASSIFY -> 0 }T
T{ 30 CLASSIFY     ->     2 }T


: RAINFALL ( -- addr u )
	S" 12  mm" ;
T{ RAINFALL NIP -> 6 }T   

: GAUGE ( mm -- flag )
\ Anything over 50 mm overflows the gauge.
        50 > ;
T{ 60 GAUGE -> TRUE }T

[DEFINED] GAUGE [IF]
T{ 10 GAUGE -> FALSE }T
[THEN]

: WINDY? ( kmh gust -- flag )
    MAX
        40 > ;
T{ 30 45 WINDY? -> TRUE }T
: STATION ( "name" -- )  CREATE ;
STATION NORTH-RIDGE
: NORTH ( -- addr )
      NORTH-RIDGE ;
T{ NORTH NORTH-RIDGE = -> TRUE }T
: SPREAD ( n1 n2 -- n3 ) ( the larger first ) - ;
T{ 30 12 SPREAD -> 18 }T
VARIABLE METRIC
METRIC @ [IF]
    T{ 10 GAUGE -> FALSE }T
[ELSE]
T{ 60 GAUGE -> TRUE }T
[THEN]
\ Check: layout.fth:32:7: note: NORTH-RIDGE: Unable to recognize word. [-13]
\ Check: layout.fth:33:10: note: NORTH-RIDGE: Unable to recognize word. [-13]
\ Format: layout.fth:3:22: warning: 1 space after the stack comment, not 2. [format]
\ Format: layout.fth:5:1: warning: Indented 2 spaces, not 4. [format]
\ Format: layout.fth:6:1: warning: Indented 2 spaces, not 8. [format]
\ Format: layout.fth:7:1: warning: Indented 2 spaces, not 4. [format]
\ Format: layout.fth:9:15: warning: 5 spaces between words, not 2. [format]
\ Format: layout.fth:11:1: warning: More than one blank line in a row. [format]
\ Format: layout.fth:13:1: warning: Indented with a tab, not 4 spaces. [format]
\ Format: layout.fth:14:24: warning: Spaces at the end of the line. [format]
\ Format: layout.fth:17:1: warning: Indented 0 spaces, not 4. [format]
\ Format: layout.fth:18:1: warning: Indented 8 spaces, not 4. [format]
\ Format: layout.fth:22:1: warning: Indented 0 spaces, not 4. [format]
\ Format: layout.fth:30:1: note: Left as written, since it uses STATION, which reads the text after it. [format]
\ Format: layout.fth:32:1: warning: Indented 6 spaces, not 4. [format]
\ Format: layout.fth:34:46: warning: 1 space after the stack comment, not 2. [format]
\ Format: layout.fth:40:1: warning: Indented 0 spaces, not 4. [format]
