TESTING IMMEDIATE with nothing defined, and after :NONAME

T{ ' IMMEDIATE CATCH -> -260 }T
: SPLASH ( -- n )  7 ;
T{ :NONAME ( -- n )  8 ; DROP ' IMMEDIATE CATCH -> -260 }T
T{ C" SPLASH" FIND NIP -> -1 }T

TESTING IMMEDIATE on a word defined after :NONAME

:NONAME ( -- n )  9 ; DROP
: DRIZZLE ( -- n )  2 ; IMMEDIATE
T{ C" DRIZZLE" FIND NIP -> 1 }T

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
\ Format: immediate-words.fth:17:1: note: Left as written through line 18, since it uses ;;, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:29:1: note: Left as written through line 34, since it uses UNLESS, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:35:1: note: Left as written through line 39, since it uses WHILE-WET, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:40:1: note: Left as written, since it uses TIMES, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:49:1: note: Left as written, since it uses TWICE, which reads the text after it. [format]
\ Format: immediate-words.fth:50:1: note: Left as written through line 51, since it uses NAMED, which reads the text after it. [format]
\ Format: immediate-words.fth:59:1: note: Left as written, since it uses [WIND], an immediate word of the program's own. [format]
\ Format: immediate-words.fth:67:1: note: Left as written, since it uses ANSWER, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:75:1: note: Left as written, since it uses COMPILE-DUP, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:76:1: note: Left as written, since it uses ALSO-IF, an immediate word of the program's own. [format]
\ Format: immediate-words.fth:85:1: note: Left as written through line 86, since the [else] on line 84 skips it. [format]
\ Format: immediate-words.fth:90:1: note: Left as written through line 91, since the [if] on line 89 skips it. [format]
