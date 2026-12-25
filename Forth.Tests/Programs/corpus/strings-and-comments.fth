#!/usr/bin/env ians-forth : NOT-A-DEFINITION ( -- ) ;
TESTING : NOT-A-DEFINITION-EITHER ( -- ) ;

\ : COMMENTED ( -- n )  1 ;
( : IN-PARENS 2 ; S" [IF] \ )
( : ACROSS-LINES 3 ;
  [THEN] S" ." .(
  ends here ) : AFTER-PARENS ( -- n )  4 ;
( an open ( doesn't nest ) : AFTER-OPEN ( -- n )  5 ;
( a \ doesn't hide the close ) : AFTER-BACKSLASH ( -- n )  6 ;
T{ [DEFINED] NOT-A-DEFINITION [DEFINED] NOT-A-DEFINITION-EITHER -> FALSE FALSE }T
T{ [DEFINED] COMMENTED [DEFINED] IN-PARENS [DEFINED] ACROSS-LINES -> FALSE FALSE FALSE }T
T{ AFTER-PARENS AFTER-OPEN AFTER-BACKSLASH -> 4 5 6 }T

TESTING strings that hold code

: SAY ( -- )  ." Rain: 3 mm ( light ) \ not a comment ; : NOT-A-WORD [ ]" ;
S" : FROM-A-STRING ( -- n )  7 ;" EVALUATE
: NEVER-EVALUATED ( -- addr u )  S" : NOR-THIS ( -- n )  8 ;" ;
T{ S" Rain: 3 mm ( light ) \ not a comment ; : NOT-A-WORD [ ]" ' SAY PRINTS? -> TRUE }T
T{ FROM-A-STRING [DEFINED] NOR-THIS -> 7 FALSE }T
T{ NEVER-EVALUATED NIP -> 24 }T

TESTING backslashes and quotation marks in strings

T{ S" C:\" NIP -> 3 }T
T{ S\" C:\\" NIP -> 3 }T
T{ S\" a \"wet\" day" NIP -> 11 }T
T{ S\" \x28\x29\x22\x5C" S" ()" COMPARE -> 1 }T
T{ S" " NIP -> 0 }T
T{ C" (" COUNT NIP -> 1 }T
T{ S" \n" NIP S\" \n" NIP -> 2 1 }T

TESTING characters that start and end strings and comments

: QUOTE-CHAR ( -- char )  [CHAR] " ;
: OPEN-CHAR ( -- char )  [CHAR] (
    ;
: CLOSE-CHAR ( -- char )  [CHAR] ) ;
: SLASH-CHAR ( -- char )  [CHAR] \ ;
T{ QUOTE-CHAR OPEN-CHAR CLOSE-CHAR SLASH-CHAR -> 34 40 41 92 }T
T{ CHAR ; CHAR : CHAR " -> 59 58 34 }T
T{ '"' '(' ')' '\' -> 34 40 41 92 }T

TESTING words of the program's own that read strings and comments

: S' ( "ccc<'>" -- addr u )  [CHAR] ' PARSE POSTPONE SLITERAL ; IMMEDIATE
: REM ( "ccc<eol>" -- )  SOURCE NIP >IN ! ; IMMEDIATE
: /* ( "ccc*/" -- )
    BEGIN
        PARSE-NAME DUP 0= IF 2DROP REFILL 0= ELSE S" */" COMPARE 0= THEN
    UNTIL ; IMMEDIATE
: MOTTO ( -- addr u )  S' Say "dry" ; then : stop' ;
REM : AFTER-REM ( -- n )  1 ;
/* : IN-A-BLOCK ( -- n )  2 ;
   S" never ( closed
   0 [IF] \ */ : AFTER-BLOCK ( -- n )  9 ;
T{ MOTTO S\" Say \"dry\" ; then : stop" COMPARE -> 0 }T
T{ [DEFINED] AFTER-REM [DEFINED] IN-A-BLOCK AFTER-BLOCK -> FALSE FALSE 9 }T
T{ 6 3 2 */ -> 9 }T

TESTING lines that a word reads as data

: ERRORS: ( "lines" -- n )
    0
    BEGIN
        REFILL 0= IF EXIT THEN
        SOURCE S" ;END" COMPARE
    WHILE
        SOURCE S" ERROR" SEARCH NIP NIP IF 1+ THEN
    REPEAT
    SOURCE NIP >IN ! ;
ERRORS:
2026-12-19 06:00 INFO station north-ridge : started ;
2026-12-19 06:05 ERROR sensor wind ( no reading \ retrying
2026-12-19 06:10 WARN battery 11.9 V S" low
2026-12-19 06:15 ERROR sensor rain [IF] stuck at 0 mm
;END
VALUE ERROR-COUNT
T{ ERROR-COUNT -> 2 }T

TESTING comments inside skipped code

VARIABLE BRANCH
0 [IF]
    1 BRANCH !
[THEN]
0 [IF]
    \ Skipping looks only at words, so it stops at this [ELSE]
    2 BRANCH !
[THEN]
T{ BRANCH @ -> 2 }T
0 [IF] ( [THEN] 3 BRANCH ! \ )
T{ BRANCH @ -> 3 }T

TESTING words whose names end in a parenthesis

: HALF ( n -- n/2 )  ASSERT( DUP 2 MOD 0= )  2/ ;
: CHECKED ( n -- n )  ASSERT( DUP 0< 0= ) ASSERT( DUP 100 > 0= ) ;
T{ 10 HALF 50 CHECKED -> 5 50 }T
T{ 7 ' HALF CATCH NIP -> -279 }T

TESTING help that holds code

: DEW-POINT ( c rh -- c' )  100 SWAP - 5 / - ;
\G Estimates the dew point : from ( temperature ) and "humidity" ;
\G     20 60 DEW-POINT .  \ 12
T{ 20 60 DEW-POINT -> 12 }T
T{ S" HELP DEW-POINT" S\" DEW-POINT ( c rh -- c' )\n\nEstimates the dew point : from ( temperature ) and \"humidity\" ;\n    20 60 DEW-POINT .  \\ 12\n\nIts stack comment agrees with its code.\n" ' EVALUATE PRINTS? -> TRUE }T

TESTING strings whose code runs later

S" Rain: {{ N>S TYPE }} mm{{ DUP 10 > IF }} ; heavy{{ THEN DROP }}" TEMPLATE CONSTANT RAIN-REPORT
T{ 12 12 S" Rain: 12 mm ; heavy" RAIN-REPORT PRINTS? -> TRUE }T
T{ 3 3 S" Rain: 3 mm" RAIN-REPORT PRINTS? -> TRUE }T
T{ S" 2026-12-19;ERROR;wind" S" ^\d{4}-\d\d-\d\d;(ERROR|WARN);\w+$" MATCH? -> TRUE }T
T{ S\" {\"note\": \": NOT-CODE ;\", \"mm\": [3, 0]}" NIP -> 38 }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of strings and comments corpus) CR

\ Check: strings-and-comments.fth:21:4: note: FROM-A-STRING: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:74:1: note: 2026-12-19: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:74:12: note: 06:00: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:74:18: note: INFO: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:74:23: note: station: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:74:31: note: north-ridge: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:75:1: note: 2026-12-19: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:75:12: note: 06:05: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:75:18: note: ERROR: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:75:24: note: sensor: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:75:31: note: wind: Unable to recognize word. [-13]
\ Check: strings-and-comments.fth:94:4: note: BRANCH: Unable to recognize word. [-13]
\ Format: strings-and-comments.fth:6:1: note: Left as written through line 8, since it's a ( comment over several lines. [format]
\ Format: strings-and-comments.fth:38:1: warning: Indented 4 spaces, not 0. [format]
\ Format: strings-and-comments.fth:53:1: note: Left as written, since it uses S', which reads the text after it. [format]
\ Format: strings-and-comments.fth:54:1: note: Left as written, since it uses REM, which reads the text after it. [format]
\ Format: strings-and-comments.fth:55:1: note: Left as written through line 57, since /* reads it as text, up to */. [format]
\ Format: strings-and-comments.fth:73:1: note: Left as written through line 140, since ERRORS:, on line 73, reads the lines after it. [format]
