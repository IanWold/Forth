: .2DIGITS ( n -- )  0 <# # # #> TYPE ;

: .TIME ( seconds -- )
    HMS  ROT 0 .R  ':' EMIT  SWAP .2DIGITS  ':' EMIT  .2DIGITS ;
