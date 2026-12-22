TASK BAKER  BAKER CONSTRUCT
TASK COURIER  COURIER CONSTRUCT
2 CHANNEL VALUE LOAVES
: BAKE ( -- )  4 1 DO 20 MS I LOAVES SEND LOOP  LOAVES CLOSE-CHANNEL ;
: DELIVER ( -- )  BEGIN LOAVES RECEIVE WHILE ." Delivered loaf " . CR REPEAT DROP ." All delivered" CR ;
' BAKE BAKER START-TASK
' DELIVER COURIER START-TASK
.( The file ends here) CR
\ Output: The file ends here
\ Output: Delivered loaf 1
\ Output: Delivered loaf 2
\ Output: Delivered loaf 3
\ Output: All delivered
