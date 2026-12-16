\ A callback for a word that MARKER removed ends the program
S" ../clibrary.fth" INCLUDED
VARIABLE SAVED
MARKER FORGET-HELLO
: HELLO ( -- )  ." Hello" CR ;
' HELLO CT-VOID-CALLBACK SAVED !
SAVED @ CT-CALL-VOID
FORGET-HELLO
SAVED @ CT-CALL-VOID
.( INCORRECT RESULT: still running) CR
\ Output: Hello
\ Error: A C function called a callback that CT-VOID-CALLBACK made for HELLO, which MARKER removed.
\ Exit code: 1
