TASK UPLOADER  UPLOADER CONSTRUCT
: TIDY ( x -- )  DROP ." Removed the partial upload" CR ;
: UPLOAD ( -- )  0 ['] TIDY EXECUTE-LATER DROP  BEGIN 10 MS AGAIN ;
' UPLOAD UPLOADER START-TASK  PAUSE
.( About to fail) CR
1 0 /
\ Output: About to fail
\ Output: Removed the partial upload
\ Error: tasks-error.fth:6:5: error: /: Division by zero. [-10]
\ Exit code: 1
