VARIABLE PRINTED

: PHOTOS ( -- status )  S" ians-forth" S" photos.fth" 2 RUN  2DUP PRINTED $!  DROP FREE THROW  $? ;
: ADD-MADE ( count sum -- count2 sum2 )  1 GROUP S>N? DROP +  SWAP 1+ SWAP ;
: MADE ( -- count sum )  0 0  PRINTED $@ S" (?m)^Made thumbnail (\d+)[ \t]*$" ['] ADD-MADE EACH-MATCH ;
: SUMMED-UP? ( -- flag )  PRINTED $@ S" (?m)^19 made, 1 failed\.[ \t]*\n?\z" MATCH? ;

TESTING the thumbnails
T{ PHOTOS -> 0 }T
T{ MADE -> 19 197 }T
T{ SUMMED-UP? -> TRUE }T

PRINTED $FREE
