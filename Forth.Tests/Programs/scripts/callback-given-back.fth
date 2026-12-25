\ A callback that MARKER gave back for a word that's still defined ends the program
S" ../clibrary.fth" INCLUDED
VARIABLE SAVED
: HELLO ( -- )  ." Hello" CR ;
MARKER FORGET-CALLBACK
' HELLO CT-VOID-CALLBACK SAVED !
SAVED @ CT-CALL-VOID
FORGET-CALLBACK
SAVED @ CT-CALL-VOID
.( INCORRECT RESULT: still running) CR
\ Output: Hello
\ Error: A C function called a callback that CT-VOID-CALLBACK made for HELLO, which MARKER removed.
\ Exit code: 1
