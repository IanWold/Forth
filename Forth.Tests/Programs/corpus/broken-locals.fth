\ Error: broken-locals.fth:9:22: error: MIDPOINT: Unable to recognize word. [-13]
\ Exit code: 1
TESTING locals closed with } instead of :}, which hides the next definition

: SPREAD ( low high -- n )  {: low high -- n }  high low - ;
: MIDPOINT ( low high -- n )  {: low high :}  low high + 2/ ;
T{ 2 8 SPREAD -> 5 }T
: WIDEST ( low high -- n n )
    2DUP SPREAD -ROT MIDPOINT ;
.( INCORRECT RESULT: ran after MIDPOINT went missing) CR

\ Check: broken-locals.fth:9:22: error: MIDPOINT: Unable to recognize word. [-13]
\ Format: broken-locals.fth:5:1: note: Left as written through line 6, since its {: locals go over several lines. [format]
