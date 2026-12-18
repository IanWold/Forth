VOCABULARY ROOTS  ALSO ROOTS DEFINITIONS

PACKAGE ROOTS-C

C-LIBRARY roots
C-FUNCTION RAW-SQRT sqrt r -- r
C-FUNCTION RAW-CBRT cbrt r -- r
END-C-LIBRARY

PUBLIC

: SQUARE-ROOT ( F: r1 -- r2 )  FDUP F0< IF  -46 THROW  THEN  RAW-SQRT ;
\G Leaves the square root of r1.
\G It throws exception -46 if r1 is negative.
\G
\G     16e SQUARE-ROOT F.  \ 4.
\G
\G See also: CUBE-ROOT

: CUBE-ROOT ( F: r1 -- r2 )  RAW-CBRT ;
\G Leaves the cube root of r1, which can be negative.
\G
\G     -8e CUBE-ROOT F.  \ -2.
\G
\G See also: SQUARE-ROOT

END-PACKAGE
PREVIOUS DEFINITIONS
