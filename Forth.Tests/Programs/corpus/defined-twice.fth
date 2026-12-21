\ Error: defined-twice.fth:48:1: warning: . replaces a built-in word. [redefined]
\ Error: defined-twice.fth:49:1: warning: EMIT replaces a built-in word. [redefined]
TESTING a definition that uses the one it replaces

: AVERAGE ( n1 n2 -- n3 )  + 2/ ;
: DAILY ( n1 n2 -- n3 )  AVERAGE ;
: AVERAGE ( n1 n2 -- n3 )  1+ AVERAGE ;
T{ 3 4 DAILY 3 4 AVERAGE -> 3 4 }T

TESTING a name defined twice on one line

T{ : STEP ( -- n )  1 ; STEP : STEP ( -- n )  2 ; STEP -> 1 2 }T

TESTING names that differ only in case

: rain ( -- mm )  3 ;
: Rain ( -- mm )  rain 1+ ;
: RAIN ( -- mm )  Rain 1+ ;
T{ rain Rain RAIN -> 5 5 5 }T
: classify ( mm -- n )
    dup 0= if drop 0 else
        10 < if 1 else 2 then
    then ;
: Classify ( mm -- n )  CLASSIFY 1+ ;
t{ 0 classify 4 Classify 12 CLASSIFY -> 1 2 3 }t

TESTING RECURSE beside a call to an older definition

: COUNTDOWN ( n -- )  DROP ;
: COUNTDOWN ( n -- 0 )  DUP 0> IF 1- RECURSE THEN ;
: COUNTDOWN ( n -- 0 )  DUP 0< IF NEGATE THEN COUNTDOWN ;
T{ 5 COUNTDOWN -7 COUNTDOWN -> 0 0 }T

TESTING a marker that brings back what a later definition hid

: GREETING ( -- addr u )  S" Good morning" ;
: MORNING ( -- addr u )  GREETING ;
MARKER EVENING
: GREETING ( -- addr u )  S" Good evening" ;
T{ GREETING S" Good evening" COMPARE MORNING S" Good morning" COMPARE -> 0 0 }T
EVENING
T{ GREETING S" Good morning" COMPARE -> 0 }T
T{ [DEFINED] EVENING -> FALSE }T

TESTING built-in words defined again

MARKER BUILT-INS
: . ( n -- )  ." [" N>S TYPE ." ]" ;
: EMIT ( char -- )  DUP 97 123 WITHIN IF 32 - THEN EMIT ;
: SHOW ( n -- )  . ;
T{ 5 S" [5]" ' SHOW PRINTS? -> TRUE }T
T{ 104 S" H" ' EMIT PRINTS? -> TRUE }T
BUILT-INS
T{ 5 S" 5 " ' . PRINTS? -> TRUE }T
T{ 104 S" h" ' EMIT PRINTS? -> TRUE }T

TESTING values, constants and variables defined twice

5 VALUE LIMIT
: OLD-LIMIT ( -- n )  LIMIT ;
10 VALUE LIMIT
20 TO LIMIT
T{ OLD-LIMIT LIMIT -> 5 20 }T
1 CONSTANT VERSION
VARIABLE VERSION
3 VERSION !
T{ VERSION @ -> 3 }T

TESTING synonyms and deferred words after their targets change

: STATUS ( -- addr u )  S" dry" ;
SYNONYM WEATHER STATUS
DEFER FORECAST
' STATUS IS FORECAST
: STATUS ( -- addr u )  S" wet" ;
T{ WEATHER S" dry" COMPARE FORECAST S" dry" COMPARE STATUS S" wet" COMPARE -> 0 0 0 }T
' STATUS IS FORECAST
T{ FORECAST S" wet" COMPARE -> 0 }T

TESTING a word list that has its own copy of a name

: UNIT ( -- addr u )  S" mm" ;
WORDLIST CONSTANT INCHES
GET-CURRENT  INCHES SET-CURRENT
: UNIT ( -- addr u )  S" in" ;
SET-CURRENT
: UNIT ( -- addr u )  S" cm" ;
T{ UNIT S" cm" COMPARE -> 0 }T
GET-ORDER INCHES SWAP 1+ SET-ORDER
T{ UNIT S" in" COMPARE -> 0 }T
PREVIOUS
T{ UNIT S" cm" COMPARE -> 0 }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of defined twice corpus) CR

\ Check: defined-twice.fth:48:1: warning: . replaces a built-in word. [redefined]
\ Check: defined-twice.fth:49:1: warning: EMIT replaces a built-in word. [redefined]
