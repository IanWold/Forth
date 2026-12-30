\ FREE-CALLBACK throws -9 for an address that isn't a callback, or for one that MARKER gave back
S" ../clibrary.fth" INCLUDED
VARIABLE SAVED
: HELLO ( -- )  ." Hello" CR ;
12345 ' FREE-CALLBACK CATCH . DROP CR
-9 ERROR$ TYPE CR
MARKER FORGET-CALLBACK
' HELLO CT-VOID-CALLBACK SAVED !
FORGET-CALLBACK
SAVED @ ' FREE-CALLBACK CATCH . DROP CR
-9 ERROR$ TYPE CR
\ Output: -9
\ Output: Requires a callback from C-CALLBACK, not 12345.
\ Output: -9
\ Output: Requires a callback from C-CALLBACK, but this one was given back already.
