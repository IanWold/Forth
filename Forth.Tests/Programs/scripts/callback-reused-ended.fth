\ A callback that C keeps after its interpreter ends keeps its slot once every slot of its kind is in use, so it throws -305 rather than running a later program's callback
\ Command line: ians-forth --test ../callback-kept.fth callback-reused-ended.fth
S" ../clibrary.fth" INCLUDED
: OTHER ( -- )  ." Other" CR ;
: SPARES ( n -- )  0 DO  S" :NONAME ( -- )  ; CT-VOID-CALLBACK DROP" EVALUATE  LOOP ;
CT-KEPT ' CT-CALL-VOID CATCH . DROP CR
15 SPARES
' OTHER ' CT-VOID-CALLBACK CATCH . DROP CR
CT-KEPT ' CT-CALL-VOID CATCH . DROP CR
\ Output: Hello
\ Output: -305
\ Output: -296
\ Output: -305
\ Output: No tests ran.
