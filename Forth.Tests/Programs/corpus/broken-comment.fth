\ Error: broken-comment.fth:13:8: error: MAX: Requires 2 values on the stack. [-4]
\ Error:   at SPREAD (broken-comment.fth:12:9)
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
\ Format: broken-comment.fth:9:1: note: Left as written through line 11, since it's a ( comment over several lines. [format]
