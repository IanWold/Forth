\ Sizes: 25000 50000 100000 200000
\ Forths: ians-forth gforth-fast pforth
\ pForth dictionary: 8000000 HEADERS-SIZE !  20000000 CODE-SIZE !
\ Gforth dictionary: 64M

CREATE LINE 100 CHARS ALLOT
VARIABLE #LINE
0 VALUE GENERATED

: +LINE ( addr u -- )  TUCK  LINE #LINE @ CHARS +  SWAP CHARS MOVE  #LINE +! ;
: +CHAR ( char -- )  LINE #LINE @ CHARS + C!  1 #LINE +! ;
: +NUMBER ( n -- )  0 <# #S #> +LINE ;
: DEFINITION ( n -- )
    S" : W" +LINE  DUP +NUMBER  S"  ( n -- n ) DUP " +LINE  +NUMBER  S"  + SWAP DROP 1+ ;" +LINE ;
: CHECK ( n -- )
    S" : CHECKED ( -- )  0 W" +LINE  DUP +NUMBER  BL +CHAR  1+ +NUMBER
    S"  <> ABORT" +LINE  [CHAR] " +CHAR  S"  Wrong answer" +LINE  [CHAR] " +CHAR
    S"  ;  CHECKED" +LINE ;
: WRITE ( -- )  LINE #LINE @ GENERATED WRITE-LINE THROW  0 #LINE ! ;
: SETUP ( n -- )
    S" definitions.fth" W/O CREATE-FILE THROW TO GENERATED
    DUP 1+ 1 DO  I DEFINITION WRITE  LOOP  CHECK WRITE
    GENERATED CLOSE-FILE THROW ;
: BENCHMARK ( n -- )  DROP S" definitions.fth" INCLUDED ;
