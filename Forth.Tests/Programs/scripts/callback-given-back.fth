\ A callback that MARKER gave back for a word that's still defined throws -305 when the C function returns, and ends the program from a thread of its own
S" ../clibrary.fth" INCLUDED
VARIABLE SAVED
: HELLO ( -- )  ." Hello" CR ;
MARKER FORGET-CALLBACK
' HELLO CT-VOID-CALLBACK SAVED !
SAVED @ CT-CALL-VOID
FORGET-CALLBACK
SAVED @ ' CT-CALL-VOID CATCH . DROP CR
-305 ERROR$ TYPE CR
SAVED @ CT-CALL-ON-THREAD
.( INCORRECT RESULT: still running) CR
\ Output: Hello
\ Output: -305
\ Output: A C function called a callback that CT-VOID-CALLBACK made for HELLO, which MARKER gave back.
\ Error: A C function called a callback that CT-VOID-CALLBACK made for HELLO, which MARKER gave back.
\ Exit code: 1
