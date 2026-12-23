\ Command line: ians-forth --check check-notes.fth
\ Error: check-notes.fth:5:1: warning: INCLUDE: Not read, since ../tester.fth is outside the folder of check-notes.fth. [outside-folder]
\ Error: check-notes.fth:9:1: warning: HALF says ( n -- n ) but leaves 2 items. [stack-comment]
\ Error: check-notes.fth:12:4: note: KILOMETRE: Unable to recognize word. [-13]
INCLUDE ../tester.fth

: UNIT ( n "name" -- )  CREATE ,  DOES> ( -- n )  @ ;
1000 UNIT KILOMETRE
: HALF ( n -- n )  2 / 1 ;

TESTING words that the program's own defining words make
T{ KILOMETRE -> 1000 }T
