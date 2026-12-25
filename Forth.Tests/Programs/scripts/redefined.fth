: WORDS ( -- )  ." My words" CR ;
: WORDS ( -- )  ." Still my words" CR ;
: GREET ( -- )  ." Hello" CR ;
: GREET ( -- )  ." Hi" CR ;
CREATE TABLE  3 ,
20 CONSTANT LIMIT
0 WARNINGS !
: EMIT ( char -- )  DROP ;
-2 WARNINGS !
: GREET ( -- )  ." Hey" CR ;
S" : GREET ( -- )  ;" EVALUATE
-1 WARNINGS !
VOCABULARY MINE  ALSO MINE DEFINITIONS
: DUP ( n -- n n )  DUP ;
PREVIOUS DEFINITIONS
: ORDER ( -- )  ;
: DEFINITIONS ( -- )  ;
WORDS
\ Output: Still my words
\ Error: redefined.fth:1:1: warning: WORDS replaces a built-in word. [redefined]
\ Error: redefined.fth:2:1: warning: WORDS replaces the definition at redefined.fth:1. [redefined]
\ Error: redefined.fth:5:1: warning: TABLE replaces a built-in word. [redefined]
\ Error: redefined.fth:10:1: warning: GREET replaces the definition at redefined.fth:4. [redefined]
\ Error: redefined.fth:11:23: warning: GREET replaces the definition at redefined.fth:10. [redefined]
\ Error: redefined.fth:16:1: warning: ORDER replaces a built-in word. [redefined]
\ Error: redefined.fth:17:1: warning: DEFINITIONS replaces a built-in word. [redefined]
