\ FREE-CALLBACK frees a callback's slot once each time it was made has its own, and the freed slot goes to another callback once the unused ones are taken
S" ../clibrary.fth" INCLUDED
VARIABLE SAVED
: HELLO ( -- )  ." Hello" CR ;
: OTHER ( -- )  ." Other" CR ;
: SPARES ( n -- )  0 DO  S" :NONAME ( -- )  ; CT-VOID-CALLBACK DROP" EVALUATE  LOOP ;
' HELLO CT-VOID-CALLBACK SAVED !
' HELLO CT-VOID-CALLBACK SAVED @ = . CR
SAVED @ FREE-CALLBACK
SAVED @ CT-CALL-VOID
SAVED @ FREE-CALLBACK
SAVED @ ' CT-CALL-VOID CATCH . DROP CR
-305 ERROR$ TYPE CR
SAVED @ ' FREE-CALLBACK CATCH . DROP CR
-9 ERROR$ TYPE CR
15 SPARES
' OTHER CT-VOID-CALLBACK SAVED @ = . CR
SAVED @ CT-CALL-VOID
\ Output: -1
\ Output: Hello
\ Output: -305
\ Output: A C function called a callback that CT-VOID-CALLBACK made for HELLO after FREE-CALLBACK freed it.
\ Output: -9
\ Output: Requires a callback from C-CALLBACK, but this one was freed already.
\ Output: -1
\ Output: Other
