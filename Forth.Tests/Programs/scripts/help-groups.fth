: SCALE ( n1 -- n2 ) ( F: r1 -- r2 )  2* FDUP F+ ;
\G Doubles a reading and its float.
: OFFSET ( F: r1 -- r2 ) ( n -- )  DROP 1E F+ ;
\G Drops a count and adds one to a reading.
0 WARNINGS !
: SPREAD ( n1 -- n2 ) ( F: r1 -- r2 r3 )  2* FDUP F+ ;
\G Doubles a reading and its float, though its stack comment says it leaves two floats.
-1 WARNINGS !
: STASH ( n -- n ) ( R: -- )  DUP >R DROP R> ;
: SQUARED  DUP ( the reading ) * ;
\G Squares a reading, with a note after some of its code.
HELP SCALE
HELP OFFSET
HELP SPREAD
HELP STASH
HELP SQUARED
\ Output: SCALE ( n1 -- n2 ) ( F: r1 -- r2 )
\ Output:
\ Output: Doubles a reading and its float.
\ Output:
\ Output: Its stack comment agrees with its code.
\ Output: OFFSET ( F: r1 -- r2 ) ( n -- )
\ Output:
\ Output: Drops a count and adds one to a reading.
\ Output:
\ Output: Its stack comment agrees with its code.
\ Output: SPREAD ( n1 -- n2 ) ( F: r1 -- r2 r3 )
\ Output:
\ Output: Doubles a reading and its float, though its stack comment says it leaves two floats.
\ Output:
\ Output: Its stack comment says it leaves 2 items on the floating-point stack, but its code leaves 1.
\ Output: : STASH ( n -- n ) ( R: -- )  DUP >R DROP R> ;
\ Output: Its stack comment agrees with its code, but its R: group couldn't be checked.
\ Output: SQUARED
\ Output:
\ Output: Squares a reading, with a note after some of its code.
\ Output:
\ Output: It has no stack comment.
