\ Error: broken-comment.fth:12: SPREAD: MAX: Requires 2 values on the stack.
\ Exit code: 1
TESTING a stack comment that's missing its parenthesis, so it runs into the next one

: MEAN ( n1 n2 -- n3 )  + 2/ ;
T{ 4 8 MEAN -> 6 }T

: SPREAD ( n1 n2 -- n3
    - ABS ;
: LARGEST ( n1 n2 n3 -- n4 )
    MAX MAX ;
T{ 3 9 SPREAD -> 6 }T
.( INCORRECT RESULT: ran after SPREAD went wrong) CR
