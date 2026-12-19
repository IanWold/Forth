\ Error: broken-unclosed-comment.fth:12: (: Unclosed comment.
\ Exit code: 1
TESTING a comment that's never closed, which runs to the end of the file

: MEAN ( n1 n2 -- n3 )  + 2/ ;
T{ 4 8 MEAN -> 6 }T

( Readings come in every hour, and SPREAD
  finds how far apart two of them are.
: SPREAD  - ABS ;
T{ 3 9 SPREAD -> 6 }T
: LARGEST  MAX MAX ;
