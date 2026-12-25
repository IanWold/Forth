\ Error: broken-unclosed-comment.fth:8:1: error: (: Unclosed comment. [-39]
\ Exit code: 1
TESTING a comment that's never closed, which runs to the end of the file and is an error where it opened

: MEAN ( n1 n2 -- n3 )  + 2/ ;
T{ 4 8 MEAN -> 6 }T

( Readings come in every hour, and SPREAD
  finds how far apart two of them are.
: SPREAD  - ABS ;
T{ 3 9 SPREAD -> 6 }T
: LARGEST  MAX MAX ;

\ Check: broken-unclosed-comment.fth:8:1: error: (: Unclosed comment. [-39]
\ Format: broken-unclosed-comment.fth:8:1: note: Left as written through line 15, since it's a ( comment over several lines. [format]
