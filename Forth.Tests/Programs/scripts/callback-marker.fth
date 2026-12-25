\ A callback whose word MARKER forgot throws -305 when the C function returns, even once the name is defined again
S" ../clibrary.fth" INCLUDED
VARIABLE SAVED
0 VALUE HELLO-XT
MARKER FORGET-HELLO
: HELLO ( -- )  ." Hello" CR ;
' HELLO TO HELLO-XT
HELLO-XT CT-VOID-CALLBACK SAVED !
SAVED @ CT-CALL-VOID
FORGET-HELLO
: HELLO ( -- )  ." Hello again" CR ;
1 2 SAVED @ ' CT-CALL-VOID CATCH NIP . . . CR
-305 ERROR$ TYPE CR
HELLO-XT ' CT-VOID-CALLBACK CATCH NIP . CR
SAVED @ CT-CALL-VOID
.( INCORRECT RESULT: still running) CR
\ Output: Hello
\ Output: -305 2 1
\ Output: HELLO was forgotten by FORGET-HELLO.
\ Output: -305
\ Error: callback-marker.fth:15:9: error: CT-CALL-VOID: HELLO was forgotten by FORGET-HELLO. [-305]
\ Exit code: 1
