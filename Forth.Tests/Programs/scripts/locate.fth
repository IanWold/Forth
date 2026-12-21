: GREET ( -- )  ." Hello" ;
: TWICE ( -- )  GREET GREET ;
LOCATE GREET
WHERE GREET
LOCATE DUP
LOCATE SQRT
\ Output: locate.fth:1
\ Output: : GREET ( -- )  ." Hello" ;
\ Output: locate.fth:2: : TWICE ( -- )  GREET GREET ;
\ Output: DUP is built in, in the Stack word set.
\ Output: https://ian.wold.guru/Forth/reference-stack.html#DUP
\ Output: SQRT is built in, in the Floating point word set.
\ Output: https://ian.wold.guru/Forth/reference-floating-point.html#SQRT
