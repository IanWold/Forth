: GREET ( -- )  ." Hello" ;
: TWICE ( -- )  GREET GREET ;
LOCATE GREET
WHERE GREET
LOCATE DUP
LOCATE FSQRT
\ Output: locate.fth:1
\ Output: : GREET ( -- )  ." Hello" ;
\ Output: locate.fth:2: : TWICE ( -- )  GREET GREET ;
\ Output: DUP is built in, in the Stack word set.
\ Output: https://ian.wold.guru/Forth/reference.html#DUP
\ Output: FSQRT is built in, in the Floating point word set.
\ Output: https://ian.wold.guru/Forth/reference.html#FSQRT
