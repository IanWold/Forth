: .2DIGITS ( n -- )  0 <# # # #> TYPE ;

: HMS ( seconds -- hours minutes seconds )  60 /MOD 60 /MOD  SWAP ROT ;

: .TIME ( seconds -- )
    HMS  ROT 0 .R  ':' EMIT  SWAP .2DIGITS  ':' EMIT  .2DIGITS ;
