CREATE FIRST  1 FLOATS ALLOT  3E FIRST F!
MARKER FORGET-ALL
FIRST 1 FMEDIAN F.
: MIDDLE ( -- ) ( F: -- r )  FIRST 1 FMEDIAN ;
FORGET-ALL
FIRST 1 FMEDIAN F.
: FORGETTING ( n -- )  0 ?DO  S" MARKER UNDO FIRST 1 FMEDIAN FDROP 5 , UNDO" EVALUATE  LOOP ;
HERE 1000 FORGETTING HERE - .
FIRST 1 FMEDIAN F. CR
\ A marker takes away the program's own FMEDIAN, and leaves the built-in one.
0 WARNINGS !  MARKER UNDO  : FMEDIAN ( addr u -- ) ( F: -- r )  2DROP 0E ;  -1 WARNINGS !
FIRST 1 FMEDIAN F.  UNDO  FIRST 1 FMEDIAN F. CR
\ Everything that the program reserved can go back, and nothing before it.
FIRST HERE - ALLOT  FIRST HERE - .
-1 ' ALLOT CATCH NIP .
5 , -1 ALLOT  FIRST HERE - .
-1000000 ' ALLOT CATCH NIP . CR
PAD 1 FMEDIAN F. PAD 0 ' FMEDIAN CATCH ERROR$ TYPE 2DROP CR
\ Output: 3. 3. 0 3.
\ Output: 0. 3.
\ Output: 0 -24 0 -24
\ Output: 0. Requires at least 1 number.
