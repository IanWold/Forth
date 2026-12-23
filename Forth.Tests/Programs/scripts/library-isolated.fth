\ Built-in words written in Forth don't see the program's words, BASE, PRECISION or search order.
0 WARNINGS !
: SOME ( addr u -- addr u )  ." mine" ;
: ?REGION ( addr u -- addr u )  ." mine" ;
: FSORT ( addr u -- )  2DROP ." mine" ;
: BETWEEN ( a-addr1 a-addr2 -- ) ( F: r1 -- r2 )  2DROP ." mine" ;
: 0 ( -- n )  7 ;
CREATE SAMPLE  4 FLOATS ALLOT
4E SAMPLE F!  1E SAMPLE FLOAT+ F!  3E SAMPLE 2 FLOATS + F!  2E SAMPLE 3 FLOATS + F!
7 8 9 5.5E SAMPLE 4 FMEDIAN SAMPLE 4 FMEAN F. F. F. . . . CR
3 SET-PRECISION
ONLY FORTH ALSO TURTLE
SAMPLE 4 -12.3456E ' FPERCENTILE CATCH ERROR$ TYPE 2DROP FDROP CR
SAMPLE 4 100.5E ' FPERCENTILE CATCH ERROR$ TYPE 2DROP FDROP CR
SAMPLE 4 25E HEX FPERCENTILE DECIMAL F. CR
\ Output: 2.5 2.5 5.5 9 8 7
\ Output: Requires a percentage from 0 to 100, not -12.3456.
\ Output: Requires a percentage from 0 to 100, not 100.5.
\ Output: 1.75
