\ Command line: ians-forth --check check-notes.fth
\ Error: check-notes.fth:8:1: warning: HALF says ( n -- n ) but leaves 2 items. [stack-comment]
\ Error: check-notes.fth:11:4: note: KILOMETRE: Unable to recognize word. [-13]
INCLUDE ../tester.fth

: UNIT ( n "name" -- )  CREATE ,  DOES> ( -- n )  @ ;
1000 UNIT KILOMETRE
: HALF ( n -- n )  2 / 1 ;

TESTING words that the program's own defining words make
T{ KILOMETRE -> 1000 }T
