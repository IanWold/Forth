\ A callback that C keeps after its interpreter ends throws -305 from another interpreter's call, and ends the program from a thread of its own
\ Command line: ians-forth --test ../callback-kept.fth callback-ended.fth
S" ../clibrary.fth" INCLUDED
CT-KEPT ' CT-CALL-VOID CATCH . DROP CR
-305 ERROR$ TYPE CR
CT-KEPT CT-CALL-ON-THREAD
.( INCORRECT RESULT: still running) CR
\ Output: Hello
\ Output: -305
\ Output: A C function called a callback that CT-VOID-CALLBACK made for HELLO in an interpreter that has ended.
\ Error: A C function called a callback that CT-VOID-CALLBACK made for HELLO in an interpreter that has ended.
\ Exit code: 1
