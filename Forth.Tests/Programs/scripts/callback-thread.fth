\ A callback on a thread that isn't in a call from Forth ends the program
S" ../clibrary.fth" INCLUDED
: HELLO ( -- )  ." Hello" CR ;
' HELLO CT-VOID-CALLBACK CT-CALL-ON-THREAD
.( INCORRECT RESULT: still running) CR
\ Error: A C function called a callback that CT-VOID-CALLBACK made for HELLO on a thread that isn't in a call from Ian's Forth to C, so it can't run.
\ Exit code: 1
