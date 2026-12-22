: AVERAGE ( sum count -- n )  BREAK: / ;
: TALLY ( n -- n )  0 SWAP 0 ?DO BREAK: I + LOOP ;
75 3 AVERAGE . 4 TALLY . CR
\ Input: c
\ Output: 25 6
