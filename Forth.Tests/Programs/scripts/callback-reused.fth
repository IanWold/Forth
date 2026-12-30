\ A callback whose word MARKER forgot keeps its slot once every slot of its kind is in use, so a C function that kept it gets -305 rather than another callback
S" ../clibrary.fth" INCLUDED
VARIABLE SAVED
VARIABLE SPARE
: OTHER ( -- )  ." Other" CR ;
: SPARES ( n -- )  0 DO  S" :NONAME ( -- )  ; CT-VOID-CALLBACK SPARE !" EVALUATE  LOOP ;
MARKER FORGET-HELLO
: HELLO ( -- )  ." Hello" CR ;
' HELLO CT-VOID-CALLBACK SAVED !
SAVED @ CT-CALL-VOID
FORGET-HELLO
SAVED @ ' CT-CALL-VOID CATCH . DROP CR
15 SPARES
' OTHER ' CT-VOID-CALLBACK CATCH . DROP CR
-296 ERROR$ TYPE CR
SAVED @ ' CT-CALL-VOID CATCH . DROP CR
SPARE @ FREE-CALLBACK
' OTHER CT-VOID-CALLBACK DUP SPARE @ = . SAVED @ = . CR
SAVED @ ' CT-CALL-VOID CATCH . DROP CR
\ Output: Hello
\ Output: -305
\ Output: -296
\ Output: No callbacks left for CT-VOID-CALLBACK.
\ Output: -305
\ Output: -1 0
\ Output: -305
