: GREET ( -- )  ." Hello" ;
: TWICE ( -- )  GREET GREET ;
LOCATE GREET
WHERE GREET
LOCATE DUP
LOCATE FSQRT
\ Output: locate.fth:1
\ Output: : GREET ( -- )  ." Hello" ;
\ Output: locate.fth:2: : TWICE ( -- )  GREET GREET ;
\ Output: dup is built in, in the Stack word set.
\ Output: https://ian.wold.guru/Forth/reference.html#dup
\ Output: fsqrt is built in, in the Floating point word set.
\ Output: https://ian.wold.guru/Forth/reference.html#fsqrt
