TESTING an immediate word that ends a definition

: ;; ( -- )  POSTPONE ; ; IMMEDIATE
: DRY? ( mm -- flag )  0= ;;
: WET? ( mm -- flag )  0> ;; : SOAKED? ( mm -- flag )  25 > ;;
T{ 0 DRY? 5 DRY? -> TRUE FALSE }T
T{ 5 WET? 30 SOAKED? -> TRUE TRUE }T

TESTING immediate words that open and close control structures

: UNLESS ( -- )  POSTPONE 0= POSTPONE IF ; IMMEDIATE
: ENDIF ( -- )  POSTPONE THEN ; IMMEDIATE
: WHILE-WET ( -- )  POSTPONE DUP POSTPONE 0> POSTPONE WHILE ; IMMEDIATE
: TIMES ( -- )  0 POSTPONE LITERAL POSTPONE ?DO ; IMMEDIATE
: END-TIMES ( -- )  POSTPONE LOOP ; IMMEDIATE
: FROST ( c -- n )
    0 > UNLESS
        1
    ELSE
        0
    ENDIF ;
: DRAIN ( mm -- 0 steps )
    0 SWAP
    BEGIN WHILE-WET
        1- SWAP 1+ SWAP
    REPEAT SWAP ;
: TALLY ( n -- n )  0 SWAP TIMES 1+ END-TIMES ;
T{ -3 FROST 4 FROST -> 1 0 }T
T{ 3 DRAIN -> 0 3 }T
T{ 5 TALLY 0 TALLY -> 5 0 }T

TESTING immediate words that read the next name

: TWICE ( "name" -- )  ' DUP COMPILE, COMPILE, ; IMMEDIATE
: NAMED ( "name" -- )  PARSE-NAME POSTPONE SLITERAL ; IMMEDIATE
: QUADRUPLE ( n -- 4n )  TWICE 2* ;
: STATION ( -- addr u )  NAMED north-ridge ;
: NOT-A-WORD ( -- addr u )  NAMED ; ;
T{ 3 QUADRUPLE -> 12 }T
T{ STATION S" north-ridge" COMPARE -> 0 }T
T{ NOT-A-WORD S" ;" COMPARE -> 0 }T

TESTING words that run while a definition is compiled

: [WIND] ( -- n )  3 ; IMMEDIATE
: GUST ( -- n )  [WIND] LITERAL 2* ;
: SECONDS/DAY ( -- n )  [ 24 60 * 60 * ] LITERAL ;
: CALM ( -- n )  [ 0 ] LITERAL ;
T{ GUST SECONDS/DAY CALM -> 6 86400 0 }T

TESTING a word that does different things in a definition and outside one

: ANSWER ( -- n )  STATE @ IF 42 POSTPONE LITERAL ELSE 42 THEN ; IMMEDIATE
: ASKED ( -- n )  ANSWER ;
T{ ANSWER ASKED -> 42 42 }T

TESTING POSTPONE and [COMPILE] on immediate and ordinary words

: ALSO-IF ( -- )  [COMPILE] IF ; IMMEDIATE
: ALSO-THEN ( -- )  POSTPONE THEN ; IMMEDIATE
: COMPILE-DUP ( -- )  POSTPONE DUP ; IMMEDIATE
: POSITIVE ( n -- n flag )  COMPILE-DUP 0> ;
: SIGNAL ( n -- n' )  DUP 0< ALSO-IF NEGATE ALSO-THEN ;
T{ 5 POSITIVE -> 5 TRUE }T
T{ -4 SIGNAL 4 SIGNAL -> 4 4 }T

TESTING conditional compilation

[DEFINED] FROST [IF]
    : FROST-CHECK ( -- flag )  TRUE ;
[ELSE]
    : FROST-CHECK ( -- flag )  FALSE ;
    THIS-WORD-IS-NEVER-READ
[THEN]
[UNDEFINED] FROST [IF] THIS-WORD-ISNT-EITHER [ELSE] : SKIPPED-ELSE ( -- n )  7 ; [THEN]
0 [IF]
    1 [IF] : INNER ( -- )  [THEN]
    UNCLOSED-DEFINITION-IN-A-SKIPPED-BRANCH (
[ELSE]
    : CHOSEN ( -- n )  8 ;
[THEN]
T{ FROST-CHECK SKIPPED-ELSE CHOSEN -> TRUE 7 8 }T
T{ [DEFINED] INNER -> FALSE }T

T{ DEPTH FDEPTH -> 0 0 }T

CR .( End of immediate words corpus) CR
\ Format: immediate-words.fth:4:1: note: Left as written through line 5, since it uses ;;, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:16:1: note: Left as written through line 21, since it uses UNLESS, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:22:1: note: Left as written through line 26, since it uses WHILE-WET, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:27:1: note: Left as written, since it uses TIMES, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:36:1: note: Left as written, since it uses TWICE, which reads the text after it. [format]
\ Format: immediate-words.fth:37:1: note: Left as written through line 38, since it uses NAMED, which reads the text after it. [format]
\ Format: immediate-words.fth:46:1: note: Left as written, since it uses [WIND], an immediate word of the program's own. [format]
\ Format: immediate-words.fth:54:1: note: Left as written, since it uses ANSWER, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:62:1: note: Left as written, since it uses COMPILE-DUP, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:63:1: note: Left as written, since it uses ALSO-IF, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:72:1: note: Left as written through line 73, since the [ELSE] on line 71 skips it. [format]
\ Format: immediate-words.fth:77:1: note: Left as written through line 78, since the [IF] on line 76 skips it. [format]
