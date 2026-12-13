: GREET ( -- )  ." Hello" ;
: TWICE ( -- )  GREET GREET ;
LOCATE GREET
WHERE GREET
\ Output: locate.fth:1
\ Output: : GREET ( -- )  ." Hello" ;
\ Output: locate.fth:2: : TWICE ( -- )  GREET GREET ;
